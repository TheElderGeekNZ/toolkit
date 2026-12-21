using System.IO;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Duplicates;

public sealed record DuplicateRow(string Label, string? Path, bool IsFile);

public sealed class DuplicateFinderViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly WindowsDuplicateScan _scan;
    private IReadOnlyList<string> _folders;
    private string? _selectedFolder;
    private IReadOnlyList<DuplicateRow> _rows = [];
    private DuplicateRow? _selectedRow;
    private string? _selectedPath;
    private IReadOnlyList<DuplicateGroup> _groups = [];
    private int _scanning;
    private int _resultsVersion;

    public DuplicateFinderViewModel(SettingsDocument settings, ISettingsStore store, WindowsDuplicateScan scan)
    {
        _store = store;
        _scan = scan;
        _folders = settings.DuplicateFolders.ToList();
        ScanCommand = new RelayCommand(Scan, OnError);
    }

    public IReadOnlyList<string> Folders { get => _folders; private set => Set(ref _folders, value); }
    public string? SelectedFolder { get => _selectedFolder; set => Set(ref _selectedFolder, value); }
    public IReadOnlyList<DuplicateRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ICommand ScanCommand { get; }

    public DuplicateRow? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (!Set(ref _selectedRow, value))
                return;
            _selectedPath = value is { IsFile: true } ? value.Path : null;
        }
    }

    public void AddFolder(string folder)
    {
        if (folder.All(ch => ch == ' '))
        {
            Status = "Add a folder.";
            return;
        }

        if (Folders.Any(existing => string.Equals(existing, folder, StringComparison.OrdinalIgnoreCase)))
        {
            Status = "That folder is already in the list.";
            return;
        }

        Folders = Folders.Append(folder).ToList();
        if (!SaveFolders())
            return;
        Status = "";
    }

    public void RemoveFolder()
    {
        if (SelectedFolder is null)
        {
            Status = "Select a folder.";
            return;
        }

        var selected = SelectedFolder;
        Folders = Folders.Where(folder => !string.Equals(folder, selected, StringComparison.Ordinal)).ToList();
        SelectedFolder = null;
        SaveFolders();
    }

    public string? PrepareDelete()
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return null;
        }

        return "Delete this file?";
    }

    public void Delete()
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return;
        }

        try
        {
            _scan.Delete(_selectedPath);
            RemovePaths([_selectedPath]);
            Status = "Deleted.";
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    public string? PrepareMerge()
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return null;
        }

        var group = FindGroup(_selectedPath);
        if (group is null || group.Files.Count < 2)
        {
            Status = "Nothing else to merge.";
            return null;
        }

        return "Merge this group?";
    }

    public void Merge()
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return;
        }

        var group = FindGroup(_selectedPath);
        if (group is null || group.Files.Count < 2)
        {
            Status = "Nothing else to merge.";
            return;
        }

        var deleted = new List<string>();
        try
        {
            foreach (var file in group.Files)
            {
                if (string.Equals(file.Path, _selectedPath, StringComparison.Ordinal))
                    continue;
                _scan.Delete(file.Path);
                deleted.Add(file.Path);
            }

            RemovePaths(deleted);
            Status = "Merged.";
        }
        catch (Exception ex)
        {
            RemovePaths(deleted);
            Status = ex.Message;
        }
    }

    public string? PrepareCopy() => PrepareFile("Copy this file?");

    public string? PrepareMove() => PrepareFile("Move this file?");

    public void CopyTo(string destinationFolder)
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return;
        }

        try
        {
            _scan.Copy(_selectedPath, destinationFolder);
            Status = "Copied.";
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    public void MoveTo(string destinationFolder)
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return;
        }

        var source = _selectedPath;
        try
        {
            _scan.Move(source, destinationFolder);
            var destination = Path.Combine(destinationFolder, Path.GetFileName(source));
            ReplacePath(source, destination);
            Status = "Moved.";
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    private string? PrepareFile(string question)
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return null;
        }

        return question;
    }

    private void Scan()
    {
        if (Folders.Count == 0)
        {
            Status = "Add a folder.";
            return;
        }

        if (Interlocked.CompareExchange(ref _scanning, 1, 0) != 0)
            return;

        Status = "Scanning.";
        var folders = Folders.ToList();
        var version = _resultsVersion;
        Task.Run(() =>
        {
            try
            {
                var result = _scan.Scan(folders);
                Post(() => FinishScan(result, version));
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    Status = ex.Message;
                    Interlocked.Exchange(ref _scanning, 0);
                });
            }
        });
    }

    private void FinishScan(DuplicateScanResult result, int version)
    {
        try
        {
            if (version != _resultsVersion)
                return;

            _groups = DuplicateFinder.Group(result.Files);
            Rows = RowsFor(_groups);
            SelectedRow = null;
            _selectedPath = null;
            Status = ScanStatus(_groups.Count, result.Skipped, result.FolderUnreadable);
        }
        finally
        {
            Interlocked.Exchange(ref _scanning, 0);
        }
    }

    private static string ScanStatus(int groups, int skipped, bool folderUnreadable)
    {
        var parts = new List<string>();
        if (folderUnreadable)
            parts.Add("That folder could not be read.");
        parts.Add(groups == 0 ? "No duplicates." : $"Found {groups} groups.");
        if (skipped > 0)
            parts.Add($"Skipped {skipped}.");
        return string.Join(" ", parts);
    }

    private void RemovePaths(IReadOnlyList<string> paths)
    {
        var remaining = _groups
            .SelectMany(group => group.Files)
            .Where(file => !paths.Contains(file.Path))
            .ToList();
        _groups = DuplicateFinder.Group(remaining);
        Rows = RowsFor(_groups);
        SelectedRow = null;
        _selectedPath = null;
        _resultsVersion++;
    }

    private void ReplacePath(string source, string destination)
    {
        var files = _groups
            .SelectMany(group => group.Files)
            .Select(file => string.Equals(file.Path, source, StringComparison.Ordinal)
                ? file with { Path = destination }
                : file)
            .ToList();
        _groups = DuplicateFinder.Group(files);
        Rows = RowsFor(_groups);
        SelectedRow = Rows.FirstOrDefault(row => row.IsFile && string.Equals(row.Path, destination, StringComparison.Ordinal));
        _selectedPath = SelectedRow?.Path;
        _resultsVersion++;
    }

    private DuplicateGroup? FindGroup(string path) =>
        _groups.FirstOrDefault(group => group.Files.Any(file => string.Equals(file.Path, path, StringComparison.Ordinal)));

    private static IReadOnlyList<DuplicateRow> RowsFor(IReadOnlyList<DuplicateGroup> groups)
    {
        var rows = new List<DuplicateRow>();
        foreach (var group in groups)
        {
            rows.Add(new DuplicateRow($"{group.Files.Count} files, {group.Files[0].Size} bytes", null, false));
            foreach (var file in group.Files)
                rows.Add(new DuplicateRow($"{file.Path}  {file.Size}", file.Path, true));
        }

        return rows;
    }

    private bool SaveFolders()
    {
        _store.Current.DuplicateFolders = Folders.ToList();
        if (_store.Save())
            return true;

        Status = "Settings could not be saved.";
        return false;
    }

    private static void Post(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
