using System.Globalization;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Clipboard;

public sealed class ClipboardViewModel : ViewModelBase
{
    private readonly ClipboardCatalog _catalog;
    private readonly ISettingsStore _store;
    private readonly IClipboardSource _source;
    private IReadOnlyList<ClipboardRow> _rows = [];
    private ClipboardRow? _selectedRow;
    private string _search = "";
    private bool _keepCopyStatus;
    private string? _copiedText;

    public ClipboardViewModel(ClipboardCatalog catalog, ISettingsStore store, IClipboardSource source)
    {
        _catalog = catalog;
        _store = store;
        _source = source;
        CopyCommand = new RelayCommand(Copy, OnError);
        PinCommand = new RelayCommand(Pin, OnError);
        DeleteCommand = new RelayCommand(Delete, OnError);
        ClearUnpinnedCommand = new RelayCommand(ClearUnpinned, OnError);
        ShowRows();
        Status = ItemCountStatus();
    }

    public string Search
    {
        get => _search;
        set
        {
            if (!Set(ref _search, value ?? ""))
                return;
            ShowRows();
            Status = ItemCountStatus();
        }
    }

    public IReadOnlyList<ClipboardRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ClipboardRow? SelectedRow { get => _selectedRow; set => Set(ref _selectedRow, value); }
    public ICommand CopyCommand { get; }
    public ICommand PinCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand ClearUnpinnedCommand { get; }

    public void RefreshFromCatalog(bool readOk)
    {
        if (!readOk)
        {
            ClearCopyStatus();
            Status = "The clipboard could not be read.";
            return;
        }

        var echo = _keepCopyStatus && IsCopyEcho();
        ClearCopyStatus();

        var previous = Rows.Select(row => (row.Text, row.Pinned, row.Display)).ToList();
        ShowRows(keepSelection: true);
        var current = Rows.Select(row => (row.Text, row.Pinned, row.Display)).ToList();
        if (echo)
            return;

        if (!previous.SequenceEqual(current))
            Status = ItemCountStatus();
    }

    private void Copy()
    {
        var selected = SelectedRow;
        if (selected is null)
        {
            Status = "Select an item.";
            return;
        }

        var written = _source.WriteText(selected.Text);
        if (!written.Ok)
        {
            Status = "The clipboard could not be written.";
            return;
        }

        Status = "Copied.";
        _keepCopyStatus = true;
        _copiedText = selected.Text;
    }

    private bool IsCopyEcho()
    {
        if (_copiedText is null)
            return false;

        var copied = _catalog.Items.FirstOrDefault(item => item.Text == _copiedText);
        if (copied is null)
            return false;

        return _catalog.Items.All(item => item.CopiedAt <= copied.CopiedAt);
    }

    private void ClearCopyStatus()
    {
        _keepCopyStatus = false;
        _copiedText = null;
    }

    private void Pin()
    {
        var selected = SelectedRow;
        if (selected is null)
        {
            Status = "Select an item.";
            return;
        }

        var result = _catalog.TogglePin(selected.Text);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        var pinned = _catalog.Items.Any(item => item.Text == selected.Text && item.Pinned);
        ShowRows(keepSelection: true);
        Status = pinned ? "Pinned." : "Unpinned.";
        SavePins();
    }

    private void Delete()
    {
        var selected = SelectedRow;
        if (selected is null)
        {
            Status = "Select an item.";
            return;
        }

        var wasPinned = selected.Pinned;
        var result = _catalog.Delete(selected.Text);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        ShowRows();
        Status = "Deleted.";
        if (wasPinned)
            SavePins();
    }

    private void ClearUnpinned()
    {
        _catalog.ClearUnpinned();
        ShowRows();
        Status = "Cleared unpinned.";
    }

    private void ShowRows(bool keepSelection = false)
    {
        var selectedText = keepSelection ? SelectedRow?.Text : null;
        var visible = _catalog.Search(Search);
        Rows = visible.Select(ToRow).ToList();
        SelectedRow = selectedText is null
            ? null
            : Rows.FirstOrDefault(row => row.Text == selectedText);
    }

    private void SavePins()
    {
        _store.Current.PinnedClipboardItems = _catalog.PinnedItems().ToList();
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private string ItemCountStatus() =>
        $"{Rows.Count.ToString(CultureInfo.InvariantCulture)} items.";

    private static ClipboardRow ToRow(ClipboardItem item)
    {
        var preview = Preview(item.Text);
        var display = item.Pinned ? $"Pinned  {preview}" : preview;
        return new ClipboardRow(item.Text, item.Pinned, display);
    }

    private static string Preview(string text)
    {
        var line = text;
        var newline = text.IndexOf('\n');
        if (newline >= 0)
            line = text[..newline];
        if (line.EndsWith('\r'))
            line = line[..^1];
        if (line.Length > 80)
            line = line[..80];
        return line;
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

public sealed record ClipboardRow(string Text, bool Pinned, string Display)
{
    public override string ToString() => Display;
}
