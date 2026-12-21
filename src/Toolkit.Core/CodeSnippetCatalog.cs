namespace Toolkit.Core;

public sealed class CodeSnippetCatalog
{
    private readonly List<CodeSnippet> _snippets;

    public CodeSnippetCatalog(IReadOnlyList<CodeSnippet>? snippets)
    {
        _snippets = [];
        if (snippets is null)
            return;

        foreach (var snippet in snippets)
        {
            if (snippet is null)
                continue;

            var title = snippet.Title ?? "";
            if (IsBlank(title))
                continue;
            if (_snippets.Any(existing => string.Equals(existing.Title, title, StringComparison.Ordinal)))
                continue;

            _snippets.Add(new CodeSnippet
            {
                Title = title,
                Language = snippet.Language ?? "",
                Body = snippet.Body ?? ""
            });
        }
    }

    public IReadOnlyList<CodeSnippet> Snippets => _snippets;

    public CodeSnippet? Find(string title)
    {
        var index = IndexOf(title);
        return index < 0 ? null : Copy(_snippets[index]);
    }

    public IReadOnlyList<CodeSnippet> Search(string search)
    {
        if (search.Length == 0)
            return _snippets.Select(Copy).ToList();

        return _snippets
            .Where(snippet =>
                snippet.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                snippet.Language.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                snippet.Body.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(Copy)
            .ToList();
    }

    public CoreResult<IReadOnlyList<CodeSnippet>> Add(string title, string language, string body)
    {
        if (IsBlank(title))
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail("Enter a title.");
        if (_snippets.Any(snippet => string.Equals(snippet.Title, title, StringComparison.Ordinal)))
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail($"The title '{title}' already exists.");

        var next = _snippets.Select(Copy).ToList();
        next.Add(new CodeSnippet { Title = title, Language = language, Body = body });
        return CoreResult<IReadOnlyList<CodeSnippet>>.Success(next);
    }

    public CoreResult<IReadOnlyList<CodeSnippet>> Replace(string originalTitle, string title, string language, string body)
    {
        if (IsBlank(title))
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail("Enter a title.");

        var index = IndexOf(originalTitle);
        if (index < 0)
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail("That snippet is gone.");

        for (var i = 0; i < _snippets.Count; i++)
        {
            if (i != index && string.Equals(_snippets[i].Title, title, StringComparison.Ordinal))
                return CoreResult<IReadOnlyList<CodeSnippet>>.Fail($"The title '{title}' already exists.");
        }

        var next = _snippets.Select(Copy).ToList();
        next[index] = new CodeSnippet { Title = title, Language = language, Body = body };
        return CoreResult<IReadOnlyList<CodeSnippet>>.Success(next);
    }

    public CoreResult<IReadOnlyList<CodeSnippet>> Remove(string originalTitle)
    {
        var index = IndexOf(originalTitle);
        if (index < 0)
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail("That snippet is gone.");

        var next = _snippets.Select(Copy).ToList();
        next.RemoveAt(index);
        return CoreResult<IReadOnlyList<CodeSnippet>>.Success(next);
    }

    private int IndexOf(string title)
    {
        for (var i = 0; i < _snippets.Count; i++)
        {
            if (string.Equals(_snippets[i].Title, title, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private static bool IsBlank(string title) => title.All(ch => ch == ' ');

    private static CodeSnippet Copy(CodeSnippet snippet) =>
        new() { Title = snippet.Title, Language = snippet.Language, Body = snippet.Body };
}
