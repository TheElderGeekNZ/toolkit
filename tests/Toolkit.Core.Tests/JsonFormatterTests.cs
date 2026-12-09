using System.Text.Json.Nodes;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class JsonFormatterTests
{
    [Fact]
    public void Format_then_minify_preserves_order_and_values()
    {
        const string source = """{"b":1,"a":[true,null]}""";

        var formatted = FormatterService.Format(source, DocumentFormat.Json, 2);
        var minified = FormatterService.Minify(formatted.Value!, DocumentFormat.Json);

        Assert.True(formatted.Ok);
        Assert.True(minified.Ok);
        var original = JsonNode.Parse(source)!.AsObject();
        var roundTrip = JsonNode.Parse(minified.Value!)!.AsObject();
        Assert.Equal(new[] { "b", "a" }, original.Select(pair => pair.Key).ToArray());
        Assert.Equal(new[] { "b", "a" }, roundTrip.Select(pair => pair.Key).ToArray());
        Assert.True(JsonNode.DeepEquals(original, roundTrip));
        Assert.Contains("\n", formatted.Value);
        Assert.DoesNotContain("\n", minified.Value);
    }

    [Fact]
    public void Empty_actions_use_their_status_strings()
    {
        Assert.Equal("Nothing to format.", FormatterService.Format("", DocumentFormat.Json, 2).Error);
        Assert.Equal("Nothing to format.", FormatterService.Minify("", DocumentFormat.Json).Error);
        Assert.Equal("Nothing to validate.", FormatterService.Validate("", DocumentFormat.Json).Error);
        Assert.Equal("Nothing to convert.", FormatterService.Convert("", DocumentFormat.Json, DocumentFormat.Json, 2).Error);
    }

    [Fact]
    public void Invalid_json_fails_with_a_one_based_line()
    {
        var result = FormatterService.Validate("{", DocumentFormat.Json);

        Assert.False(result.Ok);
        Assert.Equal(1, result.Line);
    }

    [Fact]
    public void Convert_to_the_same_format_pretty_prints()
    {
        var result = FormatterService.Convert("""{"b":1}""", DocumentFormat.Json, DocumentFormat.Json, 4);

        Assert.True(result.Ok);
        Assert.Contains("\n", result.Value);
    }

    [Fact]
    public void Root_whole_number_is_written_without_a_decimal_point()
    {
        var result = FormatterService.Format("1.0", DocumentFormat.Json, 2);

        Assert.True(result.Ok);
        Assert.Equal("1", result.Value);
        Assert.DoesNotContain(".", result.Value);
    }

    [Fact]
    public void Nested_whole_number_is_written_as_an_integer()
    {
        var result = FormatterService.Format("""{"n":1.0}""", DocumentFormat.Json, 2);

        Assert.True(result.Ok);
        Assert.Contains("1", result.Value);
        Assert.DoesNotContain(".", result.Value);
    }

    [Fact]
    public void Number_at_two_to_the_63_is_not_cast_to_int64_min()
    {
        var result = FormatterService.Format("9223372036854775808", DocumentFormat.Json, 2);

        Assert.True(result.Ok);
        Assert.DoesNotContain("-9223372036854775808", result.Value);
    }
}
