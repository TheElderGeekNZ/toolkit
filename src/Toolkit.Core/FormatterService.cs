namespace Toolkit.Core;

public enum DocumentFormat
{
    Json,
    Xml,
    Yaml
}

public static class FormatterService
{
    public static CoreResult<string> Format(string source, DocumentFormat format, int indentSize)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<string>.Fail("Nothing to format.");
        return format switch
        {
            DocumentFormat.Json => JsonFormatter.Format(source, indentSize),
            DocumentFormat.Xml => XmlFormatter.Format(source, indentSize),
            DocumentFormat.Yaml => YamlFormatter.Format(source, indentSize),
            _ => CoreResult<string>.Fail("Unknown format.")
        };
    }

    public static CoreResult<string> Minify(string source, DocumentFormat format)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<string>.Fail("Nothing to format.");
        return format switch
        {
            DocumentFormat.Json => JsonFormatter.Minify(source),
            DocumentFormat.Xml => XmlFormatter.Minify(source),
            DocumentFormat.Yaml => YamlFormatter.Minify(source),
            _ => CoreResult<string>.Fail("Unknown format.")
        };
    }

    public static CoreResult<bool> Validate(string source, DocumentFormat format)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<bool>.Fail("Nothing to validate.");
        return format switch
        {
            DocumentFormat.Json => JsonFormatter.Validate(source),
            DocumentFormat.Xml => XmlFormatter.Validate(source),
            DocumentFormat.Yaml => YamlFormatter.Validate(source),
            _ => CoreResult<bool>.Fail("Unknown format.")
        };
    }

    public static CoreResult<string> Convert(string source, DocumentFormat from, DocumentFormat to, int indentSize)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<string>.Fail("Nothing to convert.");
        if (from == to)
            return Format(source, from, indentSize);

        var node = from switch
        {
            DocumentFormat.Json => JsonFormatter.Parse(source),
            DocumentFormat.Yaml => YamlFormatter.Parse(source),
            DocumentFormat.Xml => ParseXml(source),
            _ => CoreResult<System.Text.Json.Nodes.JsonNode?>.Fail("Unknown format.")
        };
        if (!node.Ok)
            return CoreResult<string>.Fail(node.Error!, node.Line, node.Column);

        return to switch
        {
            DocumentFormat.Json => CoreResult<string>.Success(JsonFormatter.WriteNode(node.Value, indentSize, indented: true)),
            DocumentFormat.Yaml => CoreResult<string>.Success(YamlFormatter.Write(node.Value, indentSize, flow: false)),
            DocumentFormat.Xml => XmlFormatter.FromJsonNode(node.Value, indentSize),
            _ => CoreResult<string>.Fail("Unknown format.")
        };
    }

    private static CoreResult<System.Text.Json.Nodes.JsonNode?> ParseXml(string source)
    {
        var document = XmlFormatter.Parse(source);
        if (!document.Ok)
            return CoreResult<System.Text.Json.Nodes.JsonNode?>.Fail(document.Error!, document.Line, document.Column);
        return CoreResult<System.Text.Json.Nodes.JsonNode?>.Success(XmlFormatter.ToJsonNode(document.Value!));
    }
}
