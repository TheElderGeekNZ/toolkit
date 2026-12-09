using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace Toolkit.Core;

internal static class XmlFormatter
{
    public static CoreResult<string> Format(string source, int indentSize) =>
        WriteParsed(source, indentSize, indent: true);

    public static CoreResult<string> Minify(string source) =>
        WriteParsed(source, indentSize: 2, indent: false);

    public static CoreResult<bool> Validate(string source)
    {
        var parsed = Parse(source);
        return parsed.Ok
            ? CoreResult<bool>.Success(true)
            : CoreResult<bool>.Fail(parsed.Error!, parsed.Line, parsed.Column);
    }

    public static CoreResult<XDocument> Parse(string source)
    {
        try
        {
            return CoreResult<XDocument>.Success(XDocument.Parse(source, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo));
        }
        catch (XmlException ex)
        {
            return CoreResult<XDocument>.Fail(ex.Message, ex.LineNumber, ex.LinePosition);
        }
    }

    public static CoreResult<string> FromJsonNode(JsonNode? node, int indentSize)
    {
        try
        {
            var root = new XElement("root");
            Fill(root, node);
            return CoreResult<string>.Success(Write(new XDocument(root), indentSize, indent: true));
        }
        catch (XmlException ex)
        {
            return CoreResult<string>.Fail(ex.Message);
        }
    }

    public static JsonNode? ToJsonNode(XDocument document) => ToJson(document.Root!);

    private static CoreResult<string> WriteParsed(string source, int indentSize, bool indent)
    {
        // Drop insignificant whitespace so Indent, not the previous layout, controls the output.
        CoreResult<XDocument> parsed;
        try
        {
            parsed = CoreResult<XDocument>.Success(XDocument.Parse(source, LoadOptions.SetLineInfo));
        }
        catch (XmlException ex)
        {
            return CoreResult<string>.Fail(ex.Message, ex.LineNumber, ex.LinePosition);
        }

        return CoreResult<string>.Success(Write(parsed.Value!, indentSize, indent));
    }

    private static string Write(XDocument document, int indentSize, bool indent)
    {
        var settings = new XmlWriterSettings
        {
            Indent = indent,
            IndentChars = new string(' ', indentSize),
            OmitXmlDeclaration = document.Declaration is null,
            NewLineChars = "\n",
            NewLineHandling = NewLineHandling.Replace
        };
        using var writer = new Utf8StringWriter();
        using (var xml = XmlWriter.Create(writer, settings))
            document.Save(xml);
        return writer.ToString();
    }

    private sealed class Utf8StringWriter : StringWriter
    {
        public override Encoding Encoding => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    }

    private static void Fill(XElement element, JsonNode? node)
    {
        switch (node)
        {
            case null:
                element.Value = "null";
                return;
            case JsonValue:
                element.Value = ScalarText(node);
                return;
            case JsonArray array:
                foreach (var item in array)
                {
                    var child = new XElement("item");
                    Fill(child, item);
                    element.Add(child);
                }
                return;
            case JsonObject obj:
                foreach (var prop in obj)
                {
                    if (prop.Key == "#text")
                    {
                        element.Add(new XText(prop.Value is null ? "null" : ScalarText(prop.Value)));
                        continue;
                    }
                    if (prop.Key.StartsWith('@'))
                    {
                        var attributeName = prop.Key[1..];
                        XmlConvert.VerifyName(attributeName);
                        element.SetAttributeValue(attributeName, prop.Value is null ? "null" : ScalarText(prop.Value));
                        continue;
                    }
                    try
                    {
                        XmlConvert.VerifyName(prop.Key);
                    }
                    catch (XmlException)
                    {
                        throw new XmlException($"Invalid XML name '{prop.Key}'.");
                    }
                    var child = new XElement(prop.Key);
                    Fill(child, prop.Value);
                    element.Add(child);
                }
                return;
        }
    }

    private static JsonNode? ToJson(XElement element)
    {
        var hasText = element.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value));
        var text = string.Concat(element.Nodes().OfType<XText>().Select(node => node.Value)).Trim();
        var children = element.Elements().ToList();
        var attributes = element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration).ToList();

        if (attributes.Count == 0 && children.Count == 0)
            return Coerce(element.IsEmpty && !hasText ? "" : text);

        if (attributes.Count == 0 && !hasText && children.Count > 0 && children.All(child => child.Name.LocalName == "item"))
        {
            var array = new JsonArray();
            foreach (var child in children)
                array.Add(ToJson(child));
            return array;
        }

        var obj = new JsonObject();
        foreach (var attribute in attributes)
            obj["@" + attribute.Name.LocalName] = attribute.Value;
        if (hasText)
            obj["#text"] = text;
        foreach (var group in children.GroupBy(child => child.Name.LocalName))
        {
            var list = group.ToList();
            if (list.Count == 1)
                obj[group.Key] = ToJson(list[0]);
            else
            {
                var array = new JsonArray();
                foreach (var child in list)
                    array.Add(ToJson(child));
                obj[group.Key] = array;
            }
        }
        return obj;
    }

    private static JsonNode? Coerce(string text)
    {
        if (text == "true") return JsonValue.Create(true);
        if (text == "false") return JsonValue.Create(false);
        if (text == "null") return null;
        if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer) && text.All(ch => ch == '-' || char.IsDigit(ch)))
            return JsonValue.Create(integer);
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && text.Any(ch => ch is '.' or 'e' or 'E'))
            return JsonValue.Create(number);
        return JsonValue.Create(text);
    }

    private static string ScalarText(JsonNode node)
    {
        if (node is not JsonValue value)
            return node.ToJsonString();
        if (value.TryGetValue<bool>(out var boolean))
            return boolean ? "true" : "false";
        if (value.TryGetValue<long>(out var integer))
            return integer.ToString(CultureInfo.InvariantCulture);
        if (value.TryGetValue<double>(out var number))
            return number.ToString(CultureInfo.InvariantCulture);
        if (value.TryGetValue<string>(out var text))
            return text ?? "null";
        return node.ToJsonString();
    }
}
