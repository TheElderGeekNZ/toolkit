using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.CodeSnippets;

public sealed class CodeSnippetsViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private CodeSnippetCatalog _catalog;
    private string _search = "";
    private string _title = "";
    private string _language = "";
    private string _body = "";
    private string? _original;
    private string? _selected;
    private IReadOnlyList<string> _titles;

    public CodeSnippetsViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _catalog = new CodeSnippetCatalog(settings.CodeSnippets);
        _titles = TitlesFor("");
        AddCommand = new RelayCommand(Add, OnError);
        SaveCommand = new RelayCommand(SaveSnippet, OnError);
        CopyCommand = new RelayCommand(Copy, OnError);
    }

    public string Search
    {
        get => _search;
        set
        {
            if (!Set(ref _search, value))
                return;
            RefreshTitles();
        }
    }

    public string Title { get => _title; set => Set(ref _title, value); }
    public string Language { get => _language; set => Set(ref _language, value); }
    public string Body { get => _body; set => Set(ref _body, value); }
    public IReadOnlyList<string> Titles { get => _titles; private set => Set(ref _titles, value); }
    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CopyCommand { get; }

    public string? SelectedTitle
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value))
                return;
            if (value is null)
                return;
            var snippet = _catalog.Find(value);
            if (snippet is null)
                return;
            _original = value;
            Title = snippet.Title;
            Language = snippet.Language;
            Body = snippet.Body;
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
        if (_original is null)
        {
            Status = "Select a snippet.";
            return;
        }

        var snippet = _catalog.Find(_original);
        if (snippet is null)
        {
            Status = "That snippet is gone.";
            return;
        }

        System.Windows.Clipboard.SetText(snippet.Body);
        Status = "Copied.";
    }

    private void Add()
    {
        var result = _catalog.Add(Title, Language, Body);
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

        var result = _catalog.Replace(_original, Title, Language, Body);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Saved.");
    }

    private void Apply(IReadOnlyList<CodeSnippet> snippets, string status)
    {
        _catalog = new CodeSnippetCatalog(snippets);
        _store.Current.CodeSnippets = snippets.ToList();
        RefreshTitles();
        SelectedTitle = null;
        _original = null;
        Title = "";
        Language = "";
        Body = "";
        Status = status;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void RefreshTitles()
    {
        Titles = TitlesFor(Search);
        if (_selected is not null && !Titles.Contains(_selected))
            SelectedTitle = null;
    }

    private IReadOnlyList<string> TitlesFor(string search) =>
        _catalog.Search(search).Select(snippet => snippet.Title).ToList();

    private void OnError(Exception ex) => Status = ex.Message;
}
