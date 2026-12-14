namespace Toolkit.Core;

public sealed class SnippetCatalog
{
    private readonly List<Snippet> _snippets;

    public SnippetCatalog(IReadOnlyList<Snippet> snippets)
    {
        _snippets = snippets.Select(Copy).ToList();
    }

    public IReadOnlyList<Snippet> Snippets => _snippets;

    public string? Find(string typed)
    {
        foreach (var snippet in _snippets)
        {
            if (string.Equals(snippet.Shortcut, typed, StringComparison.Ordinal))
                return snippet.Expansion;
        }

        return null;
    }

    public CoreResult<IReadOnlyList<Snippet>> Add(string shortcut, string expansion)
    {
        if (IsBlank(shortcut))
            return CoreResult<IReadOnlyList<Snippet>>.Fail("Enter a shortcut.");
        if (_snippets.Any(snippet => string.Equals(snippet.Shortcut, shortcut, StringComparison.Ordinal)))
            return CoreResult<IReadOnlyList<Snippet>>.Fail($"The shortcut '{shortcut}' already exists.");

        var next = _snippets.Select(Copy).ToList();
        next.Add(new Snippet { Shortcut = shortcut, Expansion = expansion });
        return CoreResult<IReadOnlyList<Snippet>>.Success(next);
    }

    public CoreResult<IReadOnlyList<Snippet>> Replace(string originalShortcut, string shortcut, string expansion)
    {
        if (IsBlank(shortcut))
            return CoreResult<IReadOnlyList<Snippet>>.Fail("Enter a shortcut.");

        var index = IndexOf(originalShortcut);
        if (index < 0)
            return CoreResult<IReadOnlyList<Snippet>>.Fail("That snippet is gone.");

        for (var i = 0; i < _snippets.Count; i++)
        {
            if (i != index && string.Equals(_snippets[i].Shortcut, shortcut, StringComparison.Ordinal))
                return CoreResult<IReadOnlyList<Snippet>>.Fail($"The shortcut '{shortcut}' already exists.");
        }

        var next = _snippets.Select(Copy).ToList();
        next[index] = new Snippet { Shortcut = shortcut, Expansion = expansion };
        return CoreResult<IReadOnlyList<Snippet>>.Success(next);
    }

    public CoreResult<IReadOnlyList<Snippet>> Remove(string originalShortcut)
    {
        var index = IndexOf(originalShortcut);
        if (index < 0)
            return CoreResult<IReadOnlyList<Snippet>>.Fail("That snippet is gone.");

        var next = _snippets.Select(Copy).ToList();
        next.RemoveAt(index);
        return CoreResult<IReadOnlyList<Snippet>>.Success(next);
    }

    private int IndexOf(string shortcut)
    {
        for (var i = 0; i < _snippets.Count; i++)
        {
            if (string.Equals(_snippets[i].Shortcut, shortcut, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private static bool IsBlank(string shortcut) => shortcut.All(ch => ch == ' ');

    private static Snippet Copy(Snippet snippet) =>
        new() { Shortcut = snippet.Shortcut, Expansion = snippet.Expansion };
}