using Toolkit.Core;

namespace Toolkit.Core.Tests;

public sealed class FolderUsageTests
{
    [Fact]
    public void File_length_becomes_a_file_row()
    {
        var listing = MemoryListing.With("root", new FolderChild("a.txt", false, false, 5));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.True(result.Ok);
        Assert.Equal(0, result.Value!.Skipped);
        Assert.Single(result.Value!.Rows);
        Assert.Equal(new UsageRow("a.txt", "File", 5), result.Value!.Rows[0]);
        Assert.Equal(["root"], listing.Asked);
    }

    [Fact]
    public void Folder_total_includes_a_nested_file()
    {
        var pics = Path.Combine("root", "pics");
        var listing = MemoryListing.With(
            ("root", [new FolderChild("pics", true, false, 0)]),
            (pics, [new FolderChild("a.txt", false, false, 3)]));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.True(result.Ok);
        Assert.Equal(0, result.Value!.Skipped);
        Assert.Single(result.Value!.Rows);
        Assert.Equal(new UsageRow("pics", "Folder", 3), result.Value!.Rows[0]);
        Assert.Equal(["root", pics], listing.Asked);
    }

    [Fact]
    public void Link_is_not_opened()
    {
        var listing = MemoryListing.With("root", new FolderChild("alias", false, true, 4));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.True(result.Ok);
        Assert.Equal(new UsageRow("alias", "Link", 4), result.Value!.Rows[0]);
        Assert.Equal(["root"], listing.Asked);
    }

    [Fact]
    public void Directory_link_is_link_and_not_opened()
    {
        var listing = MemoryListing.With("root", new FolderChild("linked", true, true, 0));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.True(result.Ok);
        Assert.Equal(new UsageRow("linked", "Link", 0), result.Value!.Rows[0]);
        Assert.Equal(["root"], listing.Asked);
    }

    [Fact]
    public void Unreadable_child_folder_is_skipped()
    {
        var secret = Path.Combine("root", "secret");
        var listing = MemoryListing.With(
            ("root", [
                new FolderChild("secret", true, false, 0),
                new FolderChild("a.txt", false, false, 2)
            ]),
            (secret, null));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.True(result.Ok);
        Assert.Equal(1, result.Value!.Skipped);
        Assert.Equal(
            [new UsageRow("a.txt", "File", 2), new UsageRow("secret", "Folder", 0)],
            result.Value!.Rows);
    }

    [Fact]
    public void Unreadable_nested_folder_increases_skip_and_keeps_readable_part()
    {
        var docs = Path.Combine("root", "docs");
        var locked = Path.Combine(docs, "locked");
        var listing = MemoryListing.With(
            ("root", [new FolderChild("docs", true, false, 0)]),
            (docs, [
                new FolderChild("ok.txt", false, false, 7),
                new FolderChild("locked", true, false, 0)
            ]),
            (locked, null));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.True(result.Ok);
        Assert.Equal(1, result.Value!.Skipped);
        Assert.Equal(new UsageRow("docs", "Folder", 7), result.Value!.Rows[0]);
    }

    [Fact]
    public void Unreadable_chosen_folder_fails()
    {
        var listing = MemoryListing.With(("root", null));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.False(result.Ok);
        Assert.Equal("That folder could not be read.", result.Error);
        Assert.Equal(["root"], listing.Asked);
    }

    [Fact]
    public void Blank_path_fails_without_listing()
    {
        var listing = MemoryListing.With();

        Assert.Equal("Choose a folder.", FolderUsage.Summarize(listing, "").Error);
        Assert.Equal("Choose a folder.", FolderUsage.Summarize(listing, "   ").Error);
        Assert.Empty(listing.Asked);
    }

    [Fact]
    public void Tab_path_is_not_blank()
    {
        var listing = MemoryListing.With("\t", Array.Empty<FolderChild>());

        var result = FolderUsage.Summarize(listing, "\t");

        Assert.True(result.Ok);
        Assert.Equal(["\t"], listing.Asked);
    }

    [Fact]
    public void Equal_sizes_sort_by_name_ignoring_case()
    {
        var listing = MemoryListing.With(
            "root",
            new FolderChild("b", false, false, 1),
            new FolderChild("a", false, false, 1));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.Equal(["a", "b"], result.Value!.Rows.Select(row => row.Name));
    }

    [Fact]
    public void Equal_ignore_case_names_sort_ordinal()
    {
        var listing = MemoryListing.With(
            "root",
            new FolderChild("a", false, false, 1),
            new FolderChild("A", false, false, 1));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.Equal(["A", "a"], result.Value!.Rows.Select(row => row.Name));
    }

    [Fact]
    public void Empty_folder_succeeds()
    {
        var listing = MemoryListing.With("root", Array.Empty<FolderChild>());

        var result = FolderUsage.Summarize(listing, "root");

        Assert.True(result.Ok);
        Assert.Empty(result.Value!.Rows);
        Assert.Equal(0, result.Value!.Skipped);
    }

    [Fact]
    public void Nested_lengths_that_overflow_fail()
    {
        var big = Path.Combine("root", "big");
        var listing = MemoryListing.With(
            ("root", [new FolderChild("big", true, false, 0)]),
            (big, [
                new FolderChild("one.bin", false, false, long.MaxValue),
                new FolderChild("two.bin", false, false, 1)
            ]));

        var result = FolderUsage.Summarize(listing, "root");

        Assert.False(result.Ok);
        Assert.Equal("That folder is too large.", result.Error);
    }

    private sealed class MemoryListing : IFolderListing
    {
        private readonly Dictionary<string, CoreResult<IReadOnlyList<FolderChild>>> _entries;
        private readonly List<string> _asked = [];

        private MemoryListing(Dictionary<string, CoreResult<IReadOnlyList<FolderChild>>> entries) =>
            _entries = entries;

        public IReadOnlyList<string> Asked => _asked;

        public static MemoryListing With(params (string Directory, IReadOnlyList<FolderChild>? Children)[] entries)
        {
            var map = new Dictionary<string, CoreResult<IReadOnlyList<FolderChild>>>(StringComparer.Ordinal);
            foreach (var (directory, children) in entries)
            {
                map[directory] = children is null
                    ? CoreResult<IReadOnlyList<FolderChild>>.Fail("denied")
                    : CoreResult<IReadOnlyList<FolderChild>>.Success(children);
            }

            return new MemoryListing(map);
        }

        public static MemoryListing With(string directory, params FolderChild[] children) =>
            With((directory, (IReadOnlyList<FolderChild>)children));

        public static MemoryListing With() => new(new Dictionary<string, CoreResult<IReadOnlyList<FolderChild>>>(StringComparer.Ordinal));

        public CoreResult<IReadOnlyList<FolderChild>> List(string directory)
        {
            _asked.Add(directory);
            if (_entries.TryGetValue(directory, out var result))
                return result;
            return CoreResult<IReadOnlyList<FolderChild>>.Fail("missing");
        }
    }
}
