using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class DuplicateFinderTests
{
    private static DuplicateFile File(string path, string name, long size, string hash) =>
        new(path, name, size, hash);

    [Fact]
    public void Non_empty_files_group_by_size_and_hash()
    {
        var groups = DuplicateFinder.Group(
        [
            File(@"C:\b\same.txt", "same.txt", 4, "aa"),
            File(@"C:\a\other.txt", "other.txt", 4, "aa"),
            File(@"C:\a\diff.txt", "diff.txt", 4, "bb"),
            File(@"C:\a\size.txt", "size.txt", 5, "aa"),
            File(@"C:\a\alone.txt", "alone.txt", 9, "cc")
        ]);

        Assert.Single(groups);
        Assert.Equal([@"C:\a\other.txt", @"C:\b\same.txt"], groups[0].Files.Select(file => file.Path));
        Assert.Equal("other.txt", groups[0].Files[0].Name);
    }

    [Fact]
    public void Empty_files_group_only_when_the_names_match()
    {
        var groups = DuplicateFinder.Group(
        [
            File(@"C:\b\notes.txt", "notes.txt", 0, ""),
            File(@"C:\a\Notes.TXT", "Notes.TXT", 0, "ignored"),
            File(@"C:\a\other.txt", "other.txt", 0, ""),
            File(@"C:\a\notes.txt", "notes.txt", 3, "aa")
        ]);

        Assert.Single(groups);
        Assert.Equal([@"C:\a\Notes.TXT", @"C:\b\notes.txt"], groups[0].Files.Select(file => file.Path));
    }

    [Fact]
    public void Nulls_blanks_and_negative_sizes_are_dropped_and_groups_are_ordered()
    {
        var groups = DuplicateFinder.Group(
        [
            null!,
            File("   ", "blank", 8, "zz"),
            File(@"C:\small\b.txt", "b.txt", 2, "bb"),
            File(@"C:\small\a.txt", "a.txt", 2, "bb"),
            File(@"C:\big\b.txt", "b.txt", 9, "aa"),
            File(@"C:\big\a.txt", "a.txt", 9, "aa"),
            File(@"C:\neg.txt", "neg.txt", -1, "aa"),
            new DuplicateFile(null!, null!, 4, null!)
        ]);

        Assert.Empty(DuplicateFinder.Group(null));
        Assert.Equal(2, groups.Count);
        Assert.Equal(9, groups[0].Files[0].Size);
        Assert.Equal([@"C:\big\a.txt", @"C:\big\b.txt"], groups[0].Files.Select(file => file.Path));
        Assert.Equal(2, groups[1].Files[0].Size);
        Assert.Equal([@"C:\small\a.txt", @"C:\small\b.txt"], groups[1].Files.Select(file => file.Path));
    }

    [Fact]
    public void The_same_path_is_kept_once()
    {
        var alone = DuplicateFinder.Group(
        [
            File(@"C:\a\same.txt", "same.txt", 4, "aa"),
            File(@"C:\a\SAME.txt", "SAME.txt", 4, "aa")
        ]);
        Assert.Empty(alone);

        var groups = DuplicateFinder.Group(
        [
            File(@"C:\a\same.txt", "same.txt", 4, "aa"),
            File(@"C:\a\SAME.txt", "SAME.txt", 4, "aa"),
            File(@"C:\b\same.txt", "same.txt", 4, "aa")
        ]);

        Assert.Single(groups);
        Assert.Equal([@"C:\a\same.txt", @"C:\b\same.txt"], groups[0].Files.Select(file => file.Path));
    }
}
