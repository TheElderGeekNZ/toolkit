using System.Text.Json;
using System.Text.Json.Nodes;

namespace Toolkit.Core;

internal static class JsonFormatter
{
    public static CoreResult<string> Format(string source, int indentSize) =>
        Write(source, indentSize, indented: true);

    public static CoreResult<string> Minify(string source) =>
        Write(source, indentSize: 2, indented: false);

    public static CoreResult<bool> Validate(string source)
    {
        var parsed = Parse(source);
        return parsed.Ok
            ? CoreResult<bool>.Success(true)
            : CoreResult<bool>.Fail(parsed.Error!, parsed.Line, parsed.Column);
    }

    public static CoreResult<JsonNode?> Parse(string source)
    {
        try
        {
            return CoreResult<JsonNode?>.Success(JsonNode.Parse(source));
        }
        catch (JsonException ex)
        {
            int? line = ex.LineNumber is long lineNumber ? (int)lineNumber + 1 : null;
            int? column = ex.BytePositionInLine is long columnNumber ? (int)columnNumber + 1 : null;
            return CoreResult<JsonNode?>.Fail(ex.Message, line, column);
        }
    }

    public static string WriteNode(JsonNode? node, int indentSize, bool indented)
    {
        if (node is null)
            return "null";
        node = Normalize(node);
        var options = new JsonSerializerOptions { WriteIndented = indented };
        if (indented)
            options.IndentSize = indentSize;
        return node.ToJsonString(options);
    }

    private static CoreResult<string> Write(string source, int indentSize, bool indented)
    {
        var parsed = Parse(source);
        if (!parsed.Ok)
            return CoreResult<string>.Fail(parsed.Error!, parsed.Line, parsed.Column);
        return CoreResult<string>.Success(WriteNode(parsed.Value, indentSize, indented));
    }

    public static JsonNode Normalize(JsonNode node)
    {
        if (node is JsonValue value && TryWholeNumber(value, out var integer))
            return JsonValue.Create(integer);

        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(pair => pair.Key).ToList())
            {
                var child = obj[key];
                if (child is null)
                    continue;
                var normalized = Normalize(child);
                if (!ReferenceEquals(normalized, child))
                    obj[key] = normalized;
            }
        }
        else if (node is JsonArray array)
        {
            for (var i = 0; i < array.Count; i++)
            {
                var child = array[i];
                if (child is null)
                    continue;
                var normalized = Normalize(child);
                if (!ReferenceEquals(normalized, child))
                    array[i] = normalized;
            }
        }

        return node;
    }

    private static bool TryWholeNumber(JsonValue value, out long integer)
    {
        integer = 0;
        if (value.TryGetValue<long>(out _))
            return false;
        if (!value.TryGetValue<double>(out var number) || !double.IsFinite(number))
            return false;

        var truncated = Math.Truncate(number);
        if (number != truncated)
            return false;

        // (double)long.MaxValue is 2^63, which is not a long. Reject that bound
        // before casting so an out-of-range double is left unchanged.
        const double longRangeExclusiveMax = 9223372036854775808d;
        if (truncated < (double)long.MinValue || truncated >= longRangeExclusiveMax)
            return false;

        integer = (long)truncated;
        return (double)integer == truncated;
    }
}
