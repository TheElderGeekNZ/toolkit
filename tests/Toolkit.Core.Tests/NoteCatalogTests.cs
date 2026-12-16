using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class NoteCatalogTests
{
    [Fact]
    public void Find_returns_the_exact_body()
    {
        var catalog = Catalog(("Work", "hello"), ("work", "other"));

        Assert.Equal("hello", catalog.Find("Work"));
        Assert.Equal("hello\nthere", Catalog(("Work", "hello\nthere")).Find("Work"));
        Assert.Equal("other", catalog.Find("work"));
        Assert.Null(catalog.Find("Work "));
        Assert.Null(catalog.Find(""));
        Assert.Equal(" ", Catalog(("sp", " ")).Find("sp"));
    }

    [Fact]
    public void Add_appends_and_rejects_a_blank_or_duplicate()
    {
        var catalog = Catalog(("Work", "hello"));

        var blank = catalog.Add("", "x");
        var spaces = catalog.Add("   ", "x");
        var tab = catalog.Add("\t", "tab");
        var duplicate = catalog.Add("Work", "again");
        var added = catalog.Add("b", "2");

        Assert.Equal("Enter a title.", blank.Error);
        Assert.Equal("Enter a title.", spaces.Error);
        Assert.True(tab.Ok);
        Assert.Equal("tab", new NoteCatalog(tab.Value!).Find("\t"));
        Assert.Equal("The title 'Work' already exists.", duplicate.Error);
        Assert.Equal(["Work"], catalog.Notes.Select(note => note.Title));
        Assert.Equal("hello", catalog.Notes[0].Body);
        Assert.True(added.Ok);
        Assert.Equal(["Work", "b"], added.Value!.Select(note => note.Title));
    }

    [Fact]
    public void Both_cases_can_be_stored_and_a_quote_is_not_escaped()
    {
        var catalog = new NoteCatalog([]);
        var upper = catalog.Add("Work", "one");
        var both = new NoteCatalog(upper.Value!).Add("work", "two");
        var quoted = new NoteCatalog(both.Value!).Add("it's", "three");
        var again = new NoteCatalog(quoted.Value!).Add("it's", "four");

        Assert.True(both.Ok);
        Assert.Equal(["Work", "work"], both.Value!.Select(note => note.Title));
        Assert.Equal("The title 'it's' already exists.", again.Error);
    }

    [Fact]
    public void Find_uses_the_earlier_duplicate()
    {
        var catalog = Catalog(("Work", "first"), ("Work", "second"));

        Assert.Equal("first", catalog.Find("Work"));
        var added = catalog.Add("Work", "third");
        Assert.Equal("The title 'Work' already exists.", added.Error);
        Assert.Equal(2, catalog.Notes.Count);
    }

    [Fact]
    public void Replace_keeps_the_place_and_rejects_a_bad_title()
    {
        var catalog = Catalog(("a", "1"), ("b", "2"));

        var blank = catalog.Replace("a", "   ", "9");
        var taken = catalog.Replace("a", "b", "9");
        var missing = catalog.Replace("gone", "c", "9");
        var renamed = catalog.Replace("a", "c", "3");
        var same = catalog.Replace("a", "a", "9");

        Assert.Equal("Enter a title.", blank.Error);
        Assert.Equal("The title 'b' already exists.", taken.Error);
        Assert.Equal("That note is gone.", missing.Error);
        Assert.Equal(["a", "b"], catalog.Notes.Select(note => note.Title));
        Assert.Equal("1", catalog.Notes[0].Body);
        Assert.True(renamed.Ok);
        Assert.Equal(["c", "b"], renamed.Value!.Select(note => note.Title));
        Assert.Equal("3", renamed.Value![0].Body);
        Assert.Equal("2", renamed.Value![1].Body);
        Assert.True(same.Ok);
        Assert.Equal(["a", "b"], same.Value!.Select(note => note.Title));
        Assert.Equal("9", same.Value![0].Body);
    }

    [Fact]
    public void Remove_drops_one_note_and_keeps_order()
    {
        var catalog = Catalog(("a", "1"), ("b", "2"));

        var missing = catalog.Remove("gone");
        var removed = catalog.Remove("a");

        Assert.Equal("That note is gone.", missing.Error);
        Assert.Equal(["a", "b"], catalog.Notes.Select(note => note.Title));
        Assert.True(removed.Ok);
        Assert.Equal(["b"], removed.Value!.Select(note => note.Title));
        Assert.Equal("2", removed.Value![0].Body);
    }

    [Fact]
    public void Empty_body_can_be_stored()
    {
        var added = new NoteCatalog([]).Add("Work", "");

        Assert.True(added.Ok);
        Assert.Equal("", new NoteCatalog(added.Value!).Find("Work"));
    }

    private static NoteCatalog Catalog(params (string Title, string Body)[] items) =>
        new(items.Select(item => new Note { Title = item.Title, Body = item.Body }).ToList());
}