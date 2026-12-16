namespace Toolkit.Core;

public sealed class NoteCatalog
{
    private readonly List<Note> _notes;

    public NoteCatalog(IReadOnlyList<Note> notes)
    {
        _notes = notes.Select(Copy).ToList();
    }

    public IReadOnlyList<Note> Notes => _notes;

    public string? Find(string title)
    {
        foreach (var note in _notes)
        {
            if (string.Equals(note.Title, title, StringComparison.Ordinal))
                return note.Body;
        }

        return null;
    }

    public CoreResult<IReadOnlyList<Note>> Add(string title, string body)
    {
        if (IsBlank(title))
            return CoreResult<IReadOnlyList<Note>>.Fail("Enter a title.");
        if (_notes.Any(note => string.Equals(note.Title, title, StringComparison.Ordinal)))
            return CoreResult<IReadOnlyList<Note>>.Fail($"The title '{title}' already exists.");

        var next = _notes.Select(Copy).ToList();
        next.Add(new Note { Title = title, Body = body });
        return CoreResult<IReadOnlyList<Note>>.Success(next);
    }

    public CoreResult<IReadOnlyList<Note>> Replace(string originalTitle, string title, string body)
    {
        if (IsBlank(title))
            return CoreResult<IReadOnlyList<Note>>.Fail("Enter a title.");

        var index = IndexOf(originalTitle);
        if (index < 0)
            return CoreResult<IReadOnlyList<Note>>.Fail("That note is gone.");

        for (var i = 0; i < _notes.Count; i++)
        {
            if (i != index && string.Equals(_notes[i].Title, title, StringComparison.Ordinal))
                return CoreResult<IReadOnlyList<Note>>.Fail($"The title '{title}' already exists.");
        }

        var next = _notes.Select(Copy).ToList();
        next[index] = new Note { Title = title, Body = body };
        return CoreResult<IReadOnlyList<Note>>.Success(next);
    }

    public CoreResult<IReadOnlyList<Note>> Remove(string originalTitle)
    {
        var index = IndexOf(originalTitle);
        if (index < 0)
            return CoreResult<IReadOnlyList<Note>>.Fail("That note is gone.");

        var next = _notes.Select(Copy).ToList();
        next.RemoveAt(index);
        return CoreResult<IReadOnlyList<Note>>.Success(next);
    }

    private int IndexOf(string title)
    {
        for (var i = 0; i < _notes.Count; i++)
        {
            if (string.Equals(_notes[i].Title, title, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private static bool IsBlank(string title) => title.All(ch => ch == ' ');

    private static Note Copy(Note note) => new() { Title = note.Title, Body = note.Body };
}