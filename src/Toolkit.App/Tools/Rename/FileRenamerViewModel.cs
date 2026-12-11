using System.IO;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Rename;

public sealed class FileRenamerViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly WindowsFolderRename _folders;
    private readonly List<RenameRow> _preview = [];
    private string _folder;
    private string _prefix;
    private string _suffix;
    private string _number;
    private IReadOnlyList<RenameRow> _rows = [];
    private bool _hasPreview;
    private bool _hold;

    public FileRenamerViewModel(SettingsDocument settings, ISettingsStore store, WindowsFolderRename folders)
    {
        _store = store;
        _folders = folders;
        _folder = settings.LastRenameFolder;
        _prefix = settings.LastRenamePrefix;
        _suffix = settings.LastRenameSuffix;
        _number = settings.LastRenameNumber;
        PreviewCommand = new RelayCommand(Preview, OnError);
    }

    public string Folder { get => _folder; set => Edit(ref _folder, value); }

    public void ChooseFolder(string folder)
    {
        Set(ref _folder, folder, nameof(Folder));
        ClearPreview();
    }
    public string Prefix { get => _prefix; set => Edit(ref _prefix, value); }
    public string Suffix { get => _suffix; set => Edit(ref _suffix, value); }
    public string Number { get => _number; set => Edit(ref _number, value); }
    public IReadOnlyList<RenameRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ICommand PreviewCommand { get; }

    public string? PrepareRename()
    {
        if (!_hasPreview)
        {
            Status = "Preview the new names first.";
            return null;
        }

        if (_preview.Count == 0)
        {
            Status = "No files.";
            return null;
        }

        var changing = _preview.Count(row => !string.Equals(row.Current, row.Proposed, StringComparison.Ordinal));
        if (changing == 0)
        {
            Status = "The names are unchanged.";
            return null;
        }

        return changing == 1 ? "Rename 1 file?" : $"Rename {changing} files?";
    }

    public void Rename()
    {
        if (!_hasPreview)
        {
            Status = "Preview the new names first.";
            return;
        }

        if (!TryList(Folder, out var files, out var occupied))
            return;
        var expected = _preview.Select(row => row.Current).OrderBy(name => name, StringComparer.Ordinal);
        var actual = files.OrderBy(name => name, StringComparer.Ordinal);
        var blocked = _preview.Any(row =>
            occupied.Any(name => string.Equals(name, row.Proposed, StringComparison.OrdinalIgnoreCase)));
        if (!expected.SequenceEqual(actual, StringComparer.Ordinal) || blocked)
        {
            Status = "The folder changed. Preview it again.";
            return;
        }

        try
        {
            _folders.Apply(Folder, _preview);
        }
        catch (Exception ex)
        {
            Status = ex.Message;
            ClearPreview();
            return;
        }

        var changed = _preview.Count(row => !string.Equals(row.Current, row.Proposed, StringComparison.Ordinal));
        ClearPreview();
        Status = changed == 1 ? "Renamed 1 file." : $"Renamed {changed} files.";
    }

    private void Preview()
    {
        var folder = Folder.Trim();
        if (folder.Length == 0)
        {
            Status = "Choose a folder.";
            return;
        }

        if (!TryList(folder, out var files, out var occupied))
            return;
        var plan = FileRenamePlan.Preview(files, Prefix, Suffix, Number, occupied);
        if (!plan.Ok)
        {
            Status = plan.Error!;
            return;
        }

        _hold = true;
        Folder = folder;
        _hold = false;
        _preview.Clear();
        _preview.AddRange(plan.Value!);
        _hasPreview = true;
        Rows = plan.Value!.ToList();
        _store.Current.LastRenameFolder = folder;
        _store.Current.LastRenamePrefix = Prefix;
        _store.Current.LastRenameSuffix = Suffix;
        _store.Current.LastRenameNumber = Number;
        Status = Rows.Count switch
        {
            0 => "No files.",
            1 => "1 file.",
            _ => $"{Rows.Count} files."
        };
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private bool TryList(string folder, out IReadOnlyList<string> files, out IReadOnlyList<string> occupied)
    {
        files = [];
        occupied = [];
        try
        {
            files = _folders.ListFiles(folder);
            occupied = _folders.ListOccupied(folder);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Status = "The folder could not be read.";
            return false;
        }
    }

    private void Edit(ref string field, string value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (!Set(ref field, value, name) || _hold)
            return;
        ClearPreview();
    }

    private void ClearPreview()
    {
        _hasPreview = false;
        _preview.Clear();
        Rows = [];
    }

    private void OnError(Exception ex) => Status = ex.Message;
}