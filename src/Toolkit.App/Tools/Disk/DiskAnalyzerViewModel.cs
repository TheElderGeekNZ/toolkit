using System.Globalization;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Disk;

public sealed class DiskAnalyzerViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IFolderListing _listing;
    private string _folder;
    private IReadOnlyList<DiskUsageRow> _rows = [];

    public DiskAnalyzerViewModel(SettingsDocument settings, ISettingsStore store, IFolderListing listing)
    {
        _store = store;
        _listing = listing;
        _folder = settings.LastDiskFolder;
        ScanCommand = new RelayCommand(Scan, OnError);
    }

    public string Folder
    {
        get => _folder;
        set
        {
            if (!Set(ref _folder, value))
                return;
            ClearRows();
        }
    }

    public IReadOnlyList<DiskUsageRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ICommand ScanCommand { get; }

    public void ChooseFolder(string folder)
    {
        Set(ref _folder, folder, nameof(Folder));
        ClearRows();
    }

    private void Scan()
    {
        var result = FolderUsage.Summarize(_listing, Folder);
        if (!result.Ok)
        {
            ClearRows();
            Status = result.Error!;
            return;
        }

        Rows = result.Value!.Rows
            .Select(row => new DiskUsageRow(
                row.Name,
                row.Kind,
                row.Size.ToString(CultureInfo.InvariantCulture)))
            .ToList();
        Status = result.Value!.Skipped switch
        {
            0 => "Skipped 0 folders.",
            1 => "Skipped 1 folder.",
            var count => $"Skipped {count} folders."
        };
        _store.Current.LastDiskFolder = Folder;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void ClearRows()
    {
        Rows = [];
        Status = "";
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

public sealed record DiskUsageRow(string Name, string Kind, string Size);
