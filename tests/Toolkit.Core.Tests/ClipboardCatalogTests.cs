using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ClipboardCatalogTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.UnixEpoch;

    private static ClipboardCatalog Catalog() => new(null);

    [Fact]
    public void Add_lists_newest_first()
    {
        var catalog = Catalog();
        catalog.Add("alpha", T0);
        catalog.Add("beta", T0.AddSeconds(1));

        Assert.Equal(["beta", "alpha"], catalog.Search("").Select(item => item.Text));
    }

    [Fact]
    public void Add_moves_duplicate_to_front()
    {
        var catalog = Catalog();
        catalog.Add("alpha", T0);
        catalog.Add("beta", T0.AddSeconds(1));
        catalog.Add("alpha", T0.AddSeconds(2));

        Assert.Equal(["alpha", "beta"], catalog.Search("").Select(item => item.Text));
        Assert.Equal(2, catalog.Items.Count);
    }

    [Fact]
    public void Add_skips_empty_and_oversize()
    {
        var catalog = Catalog();
        catalog.Add("", T0);
        catalog.Add(new string('a', 32 * 1024 + 1), T0);
        catalog.Add(new string('b', 32 * 1024), T0);

        Assert.Single(catalog.Items);
        Assert.Equal(32 * 1024, catalog.Items[0].Text.Length);
    }

    [Fact]
    public void Add_caps_unpinned_at_fifty()
    {
        var catalog = Catalog();
        for (var i = 0; i < 51; i++)
            catalog.Add("item-" + i, T0.AddSeconds(i));

        Assert.Equal(50, catalog.Items.Count);
        Assert.DoesNotContain(catalog.Items, item => item.Text == "item-0");
        Assert.Contains(catalog.Items, item => item.Text == "item-50");
    }

    [Fact]
    public void Pin_survives_unpinned_cap()
    {
        var catalog = Catalog();
        catalog.Add("keep", T0);
        Assert.True(catalog.TogglePin("keep").Ok);
        for (var i = 0; i < 51; i++)
            catalog.Add("item-" + i, T0.AddSeconds(i + 1));

        Assert.Contains(catalog.Items, item => item.Text == "keep" && item.Pinned);
        Assert.Equal(51, catalog.Items.Count);
    }

    [Fact]
    public void Search_matches_contains_ignore_case()
    {
        var catalog = Catalog();
        catalog.Add("Toolkit", T0);
        catalog.Add("MyToolkitHost", T0.AddSeconds(1));
        catalog.Add("notepad", T0.AddSeconds(2));

        Assert.Equal(["MyToolkitHost", "Toolkit"], catalog.Search("tool").Select(item => item.Text));
        Assert.Equal(3, catalog.Search("").Count);
    }

    [Fact]
    public void Pin_lists_before_unpinned_and_unpin_returns()
    {
        var catalog = Catalog();
        catalog.Add("alpha", T0);
        catalog.Add("beta", T0.AddSeconds(1));
        Assert.True(catalog.TogglePin("alpha").Ok);

        Assert.Equal(["alpha", "beta"], catalog.Search("").Select(item => item.Text));
        Assert.True(catalog.Items.Single(item => item.Text == "alpha").Pinned);

        Assert.True(catalog.TogglePin("alpha").Ok);
        Assert.False(catalog.Items.Single(item => item.Text == "alpha").Pinned);
        Assert.Equal(["beta", "alpha"], catalog.Search("").Select(item => item.Text));
        Assert.False(catalog.TogglePin("missing").Ok);
        Assert.Equal("Select an item.", catalog.TogglePin("missing").Error);
    }

    [Fact]
    public void Unpin_drops_oldest_when_unpinned_exceeds_fifty()
    {
        var catalog = Catalog();
        catalog.Add("oldest", T0);
        Assert.True(catalog.TogglePin("oldest").Ok);
        for (var i = 0; i < 50; i++)
            catalog.Add("item-" + i, T0.AddSeconds(i + 1));
        Assert.True(catalog.TogglePin("oldest").Ok);

        Assert.Equal(50, catalog.Items.Count(item => !item.Pinned));
        Assert.DoesNotContain(catalog.Items, item => item.Text == "oldest");
        Assert.Contains(catalog.Items, item => item.Text == "item-0");
    }

    [Fact]
    public void Delete_and_clear_unpinned()
    {
        var catalog = Catalog();
        catalog.Add("alpha", T0);
        catalog.Add("beta", T0.AddSeconds(1));
        Assert.True(catalog.TogglePin("alpha").Ok);
        Assert.True(catalog.Delete("beta").Ok);
        catalog.Add("gamma", T0.AddSeconds(2));
        catalog.ClearUnpinned();

        Assert.Equal(["alpha"], catalog.Search("").Select(item => item.Text));
        Assert.False(catalog.Delete("missing").Ok);
        Assert.Equal("Select an item.", catalog.Delete("missing").Error);
    }

    [Fact]
    public void Constructor_restores_only_given_pins()
    {
        var catalog = new ClipboardCatalog(
        [
            new ClipboardItem { Text = "pin", Pinned = false, CopiedAt = T0 },
            new ClipboardItem { Text = "", Pinned = true, CopiedAt = T0 },
            new ClipboardItem { Text = "pin", Pinned = true, CopiedAt = T0.AddSeconds(1) }
        ]);

        Assert.Single(catalog.Items);
        Assert.Equal("pin", catalog.Items[0].Text);
        Assert.True(catalog.Items[0].Pinned);
    }
}
