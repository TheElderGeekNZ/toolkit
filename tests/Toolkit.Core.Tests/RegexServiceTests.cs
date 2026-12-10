using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class RegexServiceTests
{
    [Fact]
    public void Word_pattern_returns_two_matches_and_group_1()
    {
        var result = RegexService.Test(@"(\w+)", "ab cd", false, false, false);

        Assert.True(result.Ok);
        Assert.Equal(2, result.Value!.Matches.Count);
        Assert.Equal(0, result.Value.Matches[0].Index);
        Assert.Equal(2, result.Value.Matches[0].Length);
        Assert.Equal("ab", result.Value.Matches[0].Value);
        Assert.Equal("1", result.Value.Matches[0].Groups[0].Name);
        Assert.Equal("ab", result.Value.Matches[0].Groups[0].Value);
        Assert.Equal(3, result.Value.Matches[1].Index);
        Assert.Equal(2, result.Value.Matches[1].Length);
        Assert.Equal("cd", result.Value.Matches[1].Value);
        Assert.Equal("cd", result.Value.Matches[1].Groups[0].Value);
    }

    [Fact]
    public void Named_group_keeps_its_name()
    {
        var result = RegexService.Test(@"(?<word>\w+)", "ab", false, false, false);

        Assert.True(result.Ok);
        var group = Assert.Single(result.Value!.Matches[0].Groups);
        Assert.Equal("word", group.Name);
        Assert.Equal("ab", group.Value);
        Assert.Equal(0, group.Index);
        Assert.Equal(2, group.Length);
    }

    [Fact]
    public void Ignore_case_matches_different_case()
    {
        var off = RegexService.Test("ab", "AB", false, false, false);
        var on = RegexService.Test("ab", "AB", true, false, false);

        Assert.True(off.Ok);
        Assert.Empty(off.Value!.Matches);
        Assert.True(on.Ok);
        Assert.Equal("AB", on.Value!.Matches[0].Value);
    }

    [Fact]
    public void Multiline_matches_after_a_newline()
    {
        var text = "a\nb";
        var off = RegexService.Test("^b", text, false, false, false);
        var on = RegexService.Test("^b", text, false, true, false);

        Assert.True(off.Ok);
        Assert.Empty(off.Value!.Matches);
        Assert.True(on.Ok);
        Assert.Equal(2, on.Value!.Matches[0].Index);
        Assert.Equal(1, on.Value.Matches[0].Length);
    }

    [Fact]
    public void Singleline_lets_dot_match_a_newline()
    {
        var text = "a\nb";
        var off = RegexService.Test("a.b", text, false, false, false);
        var on = RegexService.Test("a.b", text, false, false, true);

        Assert.True(off.Ok);
        Assert.Empty(off.Value!.Matches);
        Assert.True(on.Ok);
        Assert.Single(on.Value!.Matches);
    }

    [Fact]
    public void Zero_length_match_is_listed()
    {
        var result = RegexService.Test("(?=a)", "a", false, false, false);

        Assert.True(result.Ok);
        Assert.Equal(0, result.Value!.Matches[0].Index);
        Assert.Equal(0, result.Value.Matches[0].Length);
        Assert.Equal("", result.Value.Matches[0].Value);
    }

    [Fact]
    public void Unmatched_pattern_succeeds_with_no_matches()
    {
        var result = RegexService.Test("z", "ab", false, false, false);

        Assert.True(result.Ok);
        Assert.Empty(result.Value!.Matches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_pattern_asks_for_a_pattern(string pattern)
    {
        var result = RegexService.Test(pattern, "ab", false, false, false);

        Assert.False(result.Ok);
        Assert.Equal("Enter a pattern.", result.Error);
    }

    [Fact]
    public void Unclosed_group_uses_the_parser_message()
    {
        var result = RegexService.Test("(", "ab", false, false, false);

        Assert.False(result.Ok);
        Assert.Equal("Invalid pattern '(' at offset 1. Not enough )'s.", result.Error);
    }

    [Fact]
    public void Catastrophic_pattern_times_out()
    {
        var result = RegexService.Test("(a+)+$", new string('a', 28) + "!", false, false, false);

        Assert.False(result.Ok);
        Assert.Equal("Regex match timed out.", result.Error);
    }
}
