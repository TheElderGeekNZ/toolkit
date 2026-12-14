using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class SnippetCatalogTests
{
    [Fact]
    public void Find_returns_the_exact_expansion()
    {
        var catalog = Catalog(("sig", "hello"), ("Sig", "other"));

        Assert.Equal("hello", catalog.Find("sig"));
        Assert.Equal("hello\nthere", Catalog(("sig", "hello\nthere")).Find("sig"));
        Assert.Equal("other", catalog.Find("Sig"));
        Assert.Null(catalog.Find("nope"));
        Assert.Null(catalog.Find("sig "));
        Assert.Null(catalog.Find(""));
        Assert.Equal(" ", Catalog(("sp", " ")).Find("sp"));
    }

    [Fact]
    public void Add_appends_and_rejects_a_blank_or_duplicate()
    {
        var catalog = Catalog(("sig", "hello"));

        var blank = catalog.Add("", "x");
        var spaces = catalog.Add("   ", "x");
        var tab = catalog.Add("\t", "tab");
        var duplicate = catalog.Add("sig", "again");
        var added = catalog.Add("b", "2");

        Assert.Equal("Enter a shortcut.", blank.Error);
        Assert.Equal("Enter a shortcut.", spaces.Error);
        Assert.True(tab.Ok);
        Assert.Equal("tab", new SnippetCatalog(tab.Value!).Find("\t"));
        Assert.Equal("The shortcut 'sig' already exists.", duplicate.Error);
        Assert.Equal(["sig"], catalog.Snippets.Select(snippet => snippet.Shortcut));
        Assert.Equal("hello", catalog.Snippets[0].Expansion);
        Assert.True(added.Ok);
        Assert.Equal(["sig", "b"], added.Value!.Select(snippet => snippet.Shortcut));
    }

    [Fact]
    public void Both_cases_can_be_stored_and_a_quote_is_not_escaped()
    {
        var catalog = new SnippetCatalog([]);
        var lower = catalog.Add("sig", "one");
        var both = new SnippetCatalog(lower.Value!).Add("Sig", "two");
        var quoted = new SnippetCatalog(both.Value!).Add("it's", "three");
        var again = new SnippetCatalog(quoted.Value!).Add("it's", "four");

        Assert.True(both.Ok);
        Assert.Equal(["sig", "Sig"], both.Value!.Select(snippet => snippet.Shortcut));
        Assert.Equal("The shortcut 'it's' already exists.", again.Error);
    }

    [Fact]
    public void Find_uses_the_earlier_duplicate()
    {
        var catalog = Catalog(("sig", "first"), ("sig", "second"));

        Assert.Equal("first", catalog.Find("sig"));
        var added = catalog.Add("sig", "third");
        Assert.Equal("The shortcut 'sig' already exists.", added.Error);
        Assert.Equal(2, catalog.Snippets.Count);
    }

    [Fact]
    public void Replace_keeps_the_place_and_rejects_a_bad_shortcut()
    {
        var catalog = Catalog(("a", "1"), ("b", "2"));

        var blank = catalog.Replace("a", "   ", "9");
        var taken = catalog.Replace("a", "b", "9");
        var missing = catalog.Replace("gone", "c", "9");
        var renamed = catalog.Replace("a", "c", "3");
        var same = catalog.Replace("a", "a", "9");

        Assert.Equal("Enter a shortcut.", blank.Error);
        Assert.Equal("The shortcut 'b' already exists.", taken.Error);
        Assert.Equal("That snippet is gone.", missing.Error);
        Assert.Equal(["a", "b"], catalog.Snippets.Select(snippet => snippet.Shortcut));
        Assert.Equal("1", catalog.Snippets[0].Expansion);
        Assert.True(renamed.Ok);
        Assert.Equal(["c", "b"], renamed.Value!.Select(snippet => snippet.Shortcut));
        Assert.Equal("3", renamed.Value[0].Expansion);
        Assert.Equal("2", renamed.Value[1].Expansion);
        Assert.True(same.Ok);
        Assert.Equal(["a", "b"], same.Value!.Select(snippet => snippet.Shortcut));
        Assert.Equal("9", same.Value[0].Expansion);
    }

    [Fact]
    public void Remove_drops_one_snippet_and_keeps_order()
    {
        var catalog = Catalog(("a", "1"), ("b", "2"));

        var missing = catalog.Remove("gone");
        var removed = catalog.Remove("a");

        Assert.Equal("That snippet is gone.", missing.Error);
        Assert.Equal(["a", "b"], catalog.Snippets.Select(snippet => snippet.Shortcut));
        Assert.True(removed.Ok);
        Assert.Equal(["b"], removed.Value!.Select(snippet => snippet.Shortcut));
        Assert.Equal("2", removed.Value[0].Expansion);
    }

    [Fact]
    public void Empty_expansion_can_be_stored()
    {
        var added = new SnippetCatalog([]).Add("sig", "");

        Assert.True(added.Ok);
        Assert.Equal("", new SnippetCatalog(added.Value!).Find("sig"));
    }

    private static SnippetCatalog Catalog(params (string Shortcut, string Expansion)[] items) =>
        new(items.Select(item => new Snippet { Shortcut = item.Shortcut, Expansion = item.Expansion }).ToList());
}