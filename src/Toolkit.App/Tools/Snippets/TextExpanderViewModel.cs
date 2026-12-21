using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Snippets;

public sealed class TextExpanderViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private SnippetCatalog _catalog;
    private string _lookup = "";
    private string _shown = "";
    private string _editorShortcut = "";
    private string _editorExpansion = "";
    private string? _original;
    private string? _selected;
    private IReadOnlyList<string> _shortcuts;

    public TextExpanderViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _catalog = new SnippetCatalog(settings.Snippets ?? []);
        _shortcuts = _catalog.Snippets.Select(snippet => snippet.Shortcut).ToList();
        CopyCommand = new RelayCommand(Copy, OnError);
        AddCommand = new RelayCommand(Add, OnError);
        SaveCommand = new RelayCommand(SaveSnippet, OnError);
    }

    public string Lookup
    {
        get => _lookup;
        set
        {
            if (!Set(ref _lookup, value))
                return;
            Shown = _catalog.Find(value) ?? "";
        }
    }

    public string Shown { get => _shown; private set => Set(ref _shown, value); }
    public string EditorShortcut { get => _editorShortcut; set => Set(ref _editorShortcut, value); }
    public string EditorExpansion { get => _editorExpansion; set => Set(ref _editorExpansion, value); }
    public IReadOnlyList<string> Shortcuts { get => _shortcuts; private set => Set(ref _shortcuts, value); }
    public ICommand CopyCommand { get; }
    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }

    public string? SelectedShortcut
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value))
                return;
            if (value is null)
                return;
            var expansion = _catalog.Find(value);
            if (expansion is null)
                return;
            _original = value;
            EditorShortcut = value;
            EditorExpansion = expansion;
        }
    }

    public string? PrepareDelete()
    {
        if (_original is null)
        {
            Status = "Select a snippet.";
            return null;
        }

        return "Delete this snippet?";
    }

    public void Delete()
    {
        if (_original is null)
        {
            Status = "Select a snippet.";
            return;
        }

        var result = _catalog.Remove(_original);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Deleted.");
    }

    private void Copy()
    {
        var expansion = _catalog.Find(Lookup);
        if (expansion is null)
        {
            Status = "No matching snippet.";
            return;
        }

        if (expansion.Length == 0)
        {
            Status = "The expansion is empty.";
            return;
        }

        System.Windows.Clipboard.SetText(expansion);
        Status = "Copied.";
    }

    private void Add()
    {
        var result = _catalog.Add(EditorShortcut, EditorExpansion);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Added.");
    }

    private void SaveSnippet()
    {
        if (_original is null)
        {
            Status = "Select a snippet.";
            return;
        }

        var result = _catalog.Replace(_original, EditorShortcut, EditorExpansion);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Saved.");
    }

    private void Apply(IReadOnlyList<Snippet> snippets, string status)
    {
        _catalog = new SnippetCatalog(snippets);
        _store.Current.Snippets = snippets.ToList();
        Shortcuts = _catalog.Snippets.Select(snippet => snippet.Shortcut).ToList();
        SelectedShortcut = null;
        _original = null;
        EditorShortcut = "";
        EditorExpansion = "";
        Status = status;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void OnError(Exception ex) => Status = ex.Message;
}