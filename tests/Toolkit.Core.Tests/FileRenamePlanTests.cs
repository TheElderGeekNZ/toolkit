using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class FileRenamePlanTests
{
    [Fact]
    public void Prefix_and_padded_number_keep_the_extension()
    {
        var result = FileRenamePlan.Preview(["holiday.jpg"], "trip-", "", "01", []);

        Assert.True(result.Ok);
        var row = Assert.Single(result.Value!);
        Assert.Equal("holiday.jpg", row.Current);
        Assert.Equal("trip-01-holiday.jpg", row.Proposed);
    }

    [Fact]
    public void Names_sort_ignore_case_and_numbers_increase()
    {
        var result = FileRenamePlan.Preview(["b.txt", "a.txt"], "", "", "01", []);

        Assert.Equal(["01-a.txt", "02-b.txt"], result.Value!.Select(row => row.Proposed));
    }

    [Fact]
    public void Blank_number_adds_no_number()
    {
        Assert.Equal("pre-a.txt", FileRenamePlan.Preview(["a.txt"], "pre-", "", "", []).Value!.Single().Proposed);
        Assert.Equal("pre-a.txt", FileRenamePlan.Preview(["a.txt"], "pre-", "", "   ", []).Value!.Single().Proposed);
    }

    [Fact]
    public void Number_grows_past_its_width()
    {
        var result = FileRenamePlan.Preview(["a.txt", "b.txt"], "", "", "99", []);

        Assert.Equal(["99-a.txt", "100-b.txt"], result.Value!.Select(row => row.Proposed));
    }

    [Fact]
    public void Number_past_int_max_is_rejected()
    {
        var result = FileRenamePlan.Preview(["a.txt", "b.txt"], "", "", "2147483647", []);

        Assert.Equal("Enter a starting number.", result.Error);
    }

    [Fact]
    public void Dotfile_has_no_extension_and_last_dot_is_the_extension()
    {
        Assert.Equal("x-.gitignore", FileRenamePlan.Preview([".gitignore"], "x-", "", "", []).Value!.Single().Proposed);
        Assert.Equal("pre-archive.tar.gz", FileRenamePlan.Preview(["archive.tar.gz"], "pre-", "", "", []).Value!.Single().Proposed);
    }

    [Fact]
    public void Same_name_ignoring_case_collides_on_the_earlier_row()
    {
        var result = FileRenamePlan.Preview(["a.txt", "A.txt"], "pre-", "", "", []);

        Assert.Equal("Two files would have the name 'pre-A.txt'.", result.Error);
    }

    [Fact]
    public void Non_digit_number_is_rejected()
    {
        Assert.Equal("Enter a starting number.", FileRenamePlan.Preview(["a.txt"], "", "", "1a", []).Error);
    }

    [Fact]
    public void Invalid_characters_and_reserved_names_are_rejected()
    {
        Assert.Equal("The name '?a.txt' is not valid.", FileRenamePlan.Preview(["a.txt"], "?", "", "", []).Error);
        Assert.Equal("The name 'holiday.' is not valid.", FileRenamePlan.Preview(["holiday"], "", ".", "", []).Error);
        Assert.Equal("The name 'CON.txt' is not valid.", FileRenamePlan.Preview(["CON.txt"], "", "", "", []).Error);
        Assert.Equal("The name '\na.txt' is not valid.", FileRenamePlan.Preview(["a.txt"], "\n", "", "", []).Error);
        Assert.Equal("file.CON", FileRenamePlan.Preview(["file.CON"], "", "", "", []).Value!.Single().Proposed);
    }

    [Fact]
    public void Occupied_name_blocks_a_different_proposed_name()
    {
        var blocked = FileRenamePlan.Preview(["a.txt"], "pre-", "", "", ["PRE-A.TXT"]);
        var itself = FileRenamePlan.Preview(["a.txt"], "", "", "", ["a.txt"]);

        Assert.Equal("The name 'pre-a.txt' already exists.", blocked.Error);
        Assert.Equal("a.txt", itself.Value!.Single().Proposed);
    }
}