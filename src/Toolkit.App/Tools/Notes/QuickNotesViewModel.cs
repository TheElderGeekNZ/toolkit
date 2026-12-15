using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Notes;

public sealed class QuickNotesViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private NoteCatalog _catalog;
    private string _title = "";
    private string _body = "";
    private string? _original;
    private string? _selected;
    private IReadOnlyList<string> _titles;

    public QuickNotesViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _catalog = new NoteCatalog(settings.Notes ?? []);
        _titles = _catalog.Notes.Select(note => note.Title).ToList();
        AddCommand = new RelayCommand(Add, OnError);
        SaveCommand = new RelayCommand(SaveNote, OnError);
    }

    public string Title { get => _title; set => Set(ref _title, value); }
    public string Body { get => _body; set => Set(ref _body, value); }
    public IReadOnlyList<string> Titles { get => _titles; private set => Set(ref _titles, value); }
    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }

    public string? SelectedTitle
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value))
                return;
            if (value is null)
                return;
            var body = _catalog.Find(value);
            if (body is null)
                return;
            _original = value;
            Title = value;
            Body = body;
        }
    }

    public string? PrepareDelete()
    {
        if (_original is null)
        {
            Status = "Select a note.";
            return null;
        }

        return "Delete this note?";
    }

    public void Delete()
    {
        if (_original is null)
        {
            Status = "Select a note.";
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

    private void Add()
    {
        var result = _catalog.Add(Title, Body);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Added.");
    }

    private void SaveNote()
    {
        if (_original is null)
        {
            Status = "Select a note.";
            return;
        }

        var result = _catalog.Replace(_original, Title, Body);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Saved.");
    }

    private void Apply(IReadOnlyList<Note> notes, string status)
    {
        _catalog = new NoteCatalog(notes);
        _store.Current.Notes = notes.ToList();
        Titles = _catalog.Notes.Select(note => note.Title).ToList();
        SelectedTitle = null;
        _original = null;
        Title = "";
        Body = "";
        Status = status;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void OnError(Exception ex) => Status = ex.Message;
}