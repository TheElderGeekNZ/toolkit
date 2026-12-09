using System.Text.Json.Nodes;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class XmlFormatterTests
{
    private const string Fixture = """
        {
          "person": { "@id": "1", "#text": "Ada" },
          "tags": ["a", "b"]
        }
        """;

    [Fact]
    public void Json_to_xml_to_json_keeps_the_fixture()
    {
        var xml = FormatterService.Convert(Fixture, DocumentFormat.Json, DocumentFormat.Xml, 2);
        var json = FormatterService.Convert(xml.Value!, DocumentFormat.Xml, DocumentFormat.Json, 2);

        Assert.True(xml.Ok);
        Assert.Contains("<person id=\"1\">Ada</person>", xml.Value);
        Assert.Contains("<item>a</item>", xml.Value);
        Assert.True(json.Ok);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Fixture), JsonNode.Parse(json.Value!)));
    }

    [Fact]
    public void Invalid_xml_name_includes_the_property_name()
    {
        var result = FormatterService.Convert("""{"a b":1}""", DocumentFormat.Json, DocumentFormat.Xml, 2);

        Assert.False(result.Ok);
        Assert.Contains("a b", result.Error);
    }

    [Fact]
    public void Xml_format_keeps_a_declaration_and_minify_removes_indentation()
    {
        const string source = """<?xml version="1.0" encoding="utf-8"?><root><name>Ada</name></root>""";

        var formatted = FormatterService.Format(source, DocumentFormat.Xml, 2);
        var minified = FormatterService.Minify(formatted.Value!, DocumentFormat.Xml);

        Assert.StartsWith("<?xml", formatted.Value);
        Assert.Contains("encoding=\"utf-8\"", formatted.Value);
        Assert.DoesNotContain("utf-16", formatted.Value);
        Assert.Contains("\n", formatted.Value);
        Assert.StartsWith("<?xml", minified.Value);
        Assert.Contains("encoding=\"utf-8\"", minified.Value);
        Assert.DoesNotContain("utf-16", minified.Value);
        Assert.DoesNotContain("\n  ", minified.Value);
    }
}
