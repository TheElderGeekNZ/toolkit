using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class CodeSnippetCatalogTests
{
    private static CodeSnippetCatalog Catalog(params (string Title, string Language, string Body)[] snippets) =>
        new(snippets.Select(snippet => new CodeSnippet
        {
            Title = snippet.Title,
            Language = snippet.Language,
            Body = snippet.Body
        }).ToList());

    [Fact]
    public void Find_returns_the_exact_snippet()
    {
        var catalog = Catalog(("Work", "C#", "hello"), ("work", "SQL", "other"));

        var found = catalog.Find("Work");
        Assert.NotNull(found);
        Assert.Equal("Work", found.Title);
        Assert.Equal("C#", found.Language);
        Assert.Equal("hello", found.Body);
        Assert.Equal("hello\nthere", Catalog(("Work", "C#", "hello\nthere")).Find("Work")!.Body);
        Assert.Equal("other", catalog.Find("work")!.Body);
        Assert.Null(catalog.Find("Work "));
        Assert.Null(catalog.Find(""));
        Assert.Equal(" ", Catalog(("sp", " ", " ")).Find("sp")!.Language);
    }

    [Fact]
    public void Add_appends_and_rejects_a_blank_or_duplicate()
    {
        var catalog = Catalog(("Work", "C#", "hello"));

        var blank = catalog.Add("", "C#", "x");
        var spaces = catalog.Add("   ", "C#", "x");
        var tab = catalog.Add("\t", "", "");
        var duplicate = catalog.Add("Work", "C#", "again");
        var quote = catalog.Add("it's", "", "");
        var quoteAgain = new CodeSnippetCatalog(quote.Value!).Add("it's", "", "");
        var added = catalog.Add("b", " ", "");

        Assert.Equal("Enter a title.", blank.Error);
        Assert.Equal("Enter a title.", spaces.Error);
        Assert.True(tab.Ok);
        Assert.Equal("", new CodeSnippetCatalog(tab.Value!).Find("\t")!.Body);
        Assert.Equal("The title 'Work' already exists.", duplicate.Error);
        Assert.Equal(["Work"], catalog.Snippets.Select(snippet => snippet.Title));
        Assert.Equal("hello", catalog.Snippets[0].Body);
        Assert.True(quote.Ok);
        Assert.Equal("The title 'it's' already exists.", quoteAgain.Error);
        Assert.True(added.Ok);
        Assert.Equal(["Work", "b"], added.Value!.Select(snippet => snippet.Title));
        Assert.Equal(" ", added.Value![1].Language);
        Assert.Equal("", added.Value![1].Body);
    }

    [Fact]
    public void Replace_keeps_place_and_remove_drops_one()
    {
        var catalog = Catalog(("a", "", "1"), ("b", "", "2"));

        var blank = catalog.Replace("a", "   ", "", "");
        var missing = catalog.Replace("gone", "c", "", "");
        var clash = catalog.Replace("a", "b", "", "");
        var replaced = catalog.Replace("a", "c", "C#", "3");
        var same = new CodeSnippetCatalog(replaced.Value!).Replace("c", "c", "C#", "3");
        var removed = new CodeSnippetCatalog(replaced.Value!).Remove("c");
        var removeMissing = catalog.Remove("gone");

        Assert.Equal("Enter a title.", blank.Error);
        Assert.Equal("That snippet is gone.", missing.Error);
        Assert.Equal("The title 'b' already exists.", clash.Error);
        Assert.Equal(["a", "b"], catalog.Snippets.Select(snippet => snippet.Title));
        Assert.True(replaced.Ok);
        Assert.Equal(["c", "b"], replaced.Value!.Select(snippet => snippet.Title));
        Assert.Equal("3", replaced.Value![0].Body);
        Assert.True(same.Ok);
        Assert.True(removed.Ok);
        Assert.Equal(["b"], removed.Value!.Select(snippet => snippet.Title));
        Assert.Equal("That snippet is gone.", removeMissing.Error);
    }

    [Fact]
    public void Constructor_and_search_follow_the_saved_rules()
    {
        var loaded = new CodeSnippetCatalog(
        [
            new CodeSnippet { Title = "Work", Language = "C#", Body = "first" },
            new CodeSnippet { Title = "Work", Language = "SQL", Body = "second" },
            new CodeSnippet { Title = "   ", Language = "x", Body = "blank" },
            null!,
            new CodeSnippet { Title = null!, Language = null!, Body = null! }
        ]);
        var catalog = Catalog(
            ("Toolkit", "text", "alpha"),
            ("Host", "MyToolkitHost", "beta"),
            ("Notes", "plain", "notepad Toolkit"),
            ("Other", "plain", "gamma"));

        Assert.Equal(["Work"], loaded.Snippets.Select(snippet => snippet.Title));
        Assert.Equal("first", loaded.Find("Work")!.Body);
        Assert.Empty(new CodeSnippetCatalog(null).Snippets);
        Assert.Equal(["Toolkit", "Host", "Notes"], catalog.Search("tool").Select(snippet => snippet.Title));
        Assert.Equal(["Toolkit", "Host", "Notes", "Other"], catalog.Search("").Select(snippet => snippet.Title));
        Assert.Equal(["Notes"], catalog.Search(" tool").Select(snippet => snippet.Title));
    }
}
