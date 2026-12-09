using System.Text.Json.Nodes;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class YamlFormatterTests
{
    [Fact]
    public void Json_to_yaml_to_json_preserves_the_document()
    {
        const string source = """{"b":1,"a":[true,null]}""";

        var yaml = FormatterService.Convert(source, DocumentFormat.Json, DocumentFormat.Yaml, 2);
        var json = FormatterService.Convert(yaml.Value!, DocumentFormat.Yaml, DocumentFormat.Json, 2);

        Assert.True(yaml.Ok);
        Assert.True(json.Ok);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(source), JsonNode.Parse(json.Value!)));
    }

    [Fact]
    public void Colon_is_invalid_yaml()
    {
        var result = FormatterService.Validate(":", DocumentFormat.Yaml);

        Assert.False(result.Ok);
    }

    [Fact]
    public void Empty_key_with_value_is_valid_yaml()
    {
        var result = FormatterService.Validate(": hello", DocumentFormat.Yaml);

        Assert.True(result.Ok);
    }

    [Fact]
    public void Sequence_item_empty_key_is_valid_yaml()
    {
        var result = FormatterService.Validate("- :", DocumentFormat.Yaml);

        Assert.True(result.Ok);
    }

    [Fact]
    public void Custom_tag_is_rejected()
    {
        var result = FormatterService.Validate(
            "widget: !!python/object:example.Widget {}",
            DocumentFormat.Yaml);

        Assert.Equal("Unsupported YAML construct.", result.Error);
    }

    [Fact]
    public void Yaml_minify_has_no_newline()
    {
        var result = FormatterService.Minify("b: 1\n", DocumentFormat.Yaml);

        Assert.True(result.Ok);
        Assert.DoesNotContain("\n", result.Value);
    }

    [Fact]
    public void Yaml_integer_scalar_becomes_a_json_integer()
    {
        var json = ConvertScalar("1000");

        Assert.Equal(1000L, JsonNode.Parse(json)!.GetValue<long>());
    }

    [Fact]
    public void Yaml_negative_integer_scalar_becomes_a_json_integer()
    {
        var json = ConvertScalar("-42");

        Assert.Equal(-42L, JsonNode.Parse(json)!.GetValue<long>());
    }

    [Fact]
    public void Yaml_comma_grouped_scalar_stays_text()
    {
        var json = ConvertScalar("1,000");

        Assert.Equal("1,000", JsonNode.Parse(json)!.GetValue<string>());
    }

    [Fact]
    public void Yaml_dot_grouped_scalar_does_not_become_one_thousand()
    {
        var json = ConvertScalar("1.000");
        var node = JsonNode.Parse(json);

        var isOneThousand = node is JsonValue value
            && value.TryGetValue<long>(out var integer)
            && integer == 1000;
        Assert.False(isOneThousand);
    }

    private static string ConvertScalar(string scalar)
    {
        var json = FormatterService.Convert(scalar + "\n", DocumentFormat.Yaml, DocumentFormat.Json, 2);

        Assert.True(json.Ok);
        return json.Value!;
    }
}
