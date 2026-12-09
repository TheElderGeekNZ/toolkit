using System.Text.Json.Nodes;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.EventEmitters;

namespace Toolkit.Core;

internal static class YamlFormatter
{
    private static readonly HashSet<string> AllowedTags = new(StringComparer.Ordinal)
    {
        "!",
        "?",
        "tag:yaml.org,2002:str",
        "tag:yaml.org,2002:int",
        "tag:yaml.org,2002:float",
        "tag:yaml.org,2002:bool",
        "tag:yaml.org,2002:null",
        "tag:yaml.org,2002:map",
        "tag:yaml.org,2002:seq"
    };

    public static CoreResult<string> Format(string source, int indentSize) =>
        WriteParsed(source, indentSize, flow: false);

    public static CoreResult<string> Minify(string source) =>
        WriteParsed(source, indentSize: 2, flow: true);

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
            if (HasBareColonKey(source))
                return CoreResult<JsonNode?>.Fail("Invalid YAML.");

            var stream = new YamlStream();
            stream.Load(new StringReader(source));
            if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is null)
                return CoreResult<JsonNode?>.Fail("Unsupported YAML construct.");
            return ToJson(stream.Documents[0].RootNode);
        }
        catch (YamlException ex)
        {
            return CoreResult<JsonNode?>.Fail(ex.Message, (int)ex.Start.Line, (int)ex.Start.Column);
        }
    }

    public static string Write(JsonNode? node, int indentSize, bool flow)
    {
        var builder = new SerializerBuilder().DisableAliases();
        if (flow)
            builder.WithEventEmitter(inner => new FlowStyleEmitter(inner));
        var serializer = Serializer.FromValueSerializer(
            builder.BuildValueSerializer(),
            EmitterSettings.Default.WithBestIndent(indentSize).WithIndentedSequences().WithNewLine("\n"));
        var yaml = serializer.Serialize(ToPlain(node));
        return flow ? yaml.Replace("\r", "").Replace("\n", "").Trim() : yaml.Trim() + "\n";
    }

    private static bool HasBareColonKey(string source)
    {
        var scanner = new Scanner(new StringReader(source), skipComments: true);
        var previousWasKey = false;
        while (scanner.MoveNext())
        {
            var current = scanner.Current;
            if (previousWasKey && current is YamlDotNet.Core.Tokens.Value)
                return true;
            previousWasKey = current is YamlDotNet.Core.Tokens.Key;
        }

        return false;
    }

    private static CoreResult<string> WriteParsed(string source, int indentSize, bool flow)
    {
        var parsed = Parse(source);
        if (!parsed.Ok)
            return CoreResult<string>.Fail(parsed.Error!, parsed.Line, parsed.Column);
        return CoreResult<string>.Success(Write(parsed.Value, indentSize, flow));
    }

    private static CoreResult<JsonNode?> ToJson(YamlNode node)
    {
        // Tag is TagName in YamlDotNet 18. ToString() is the tag text; Value throws on non-specific tags.
        var tag = node.Tag.ToString();
        if (!string.IsNullOrEmpty(tag) && !AllowedTags.Contains(tag))
            return CoreResult<JsonNode?>.Fail("Unsupported YAML construct.");

        switch (node)
        {
            case YamlScalarNode scalar:
                if (scalar.Style is ScalarStyle.SingleQuoted or ScalarStyle.DoubleQuoted)
                    return CoreResult<JsonNode?>.Success(JsonValue.Create(scalar.Value ?? ""));
                return CoreResult<JsonNode?>.Success(Coerce(scalar.Value ?? ""));
            case YamlSequenceNode sequence:
                var array = new JsonArray();
                foreach (var child in sequence)
                {
                    var converted = ToJson(child);
                    if (!converted.Ok)
                        return converted;
                    array.Add(converted.Value);
                }
                return CoreResult<JsonNode?>.Success(array);
            case YamlMappingNode mapping:
                var obj = new JsonObject();
                foreach (var pair in mapping)
                {
                    if (pair.Key is not YamlScalarNode key)
                        return CoreResult<JsonNode?>.Fail("Unsupported YAML construct.");
                    var converted = ToJson(pair.Value);
                    if (!converted.Ok)
                        return converted;
                    obj[key.Value ?? ""] = converted.Value;
                }
                return CoreResult<JsonNode?>.Success(obj);
            default:
                return CoreResult<JsonNode?>.Fail("Unsupported YAML construct.");
        }
    }

    private static JsonNode? Coerce(string text)
    {
        if (text == "true") return JsonValue.Create(true);
        if (text == "false") return JsonValue.Create(false);
        if (text == "null" || text == "~" || text == "") return null;
        if (long.TryParse(text, out var integer)) return JsonValue.Create(integer);
        if (double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number))
            return JsonValue.Create(number);
        return JsonValue.Create(text);
    }

    private static object? ToPlain(JsonNode? node)
    {
        switch (node)
        {
            case null:
                return null;
            case JsonObject obj:
                var map = new Dictionary<string, object?>();
                foreach (var pair in obj)
                    map[pair.Key] = ToPlain(pair.Value);
                return map;
            case JsonArray array:
                return array.Select(ToPlain).ToList();
            case JsonValue value when value.TryGetValue<bool>(out var boolean):
                return boolean;
            case JsonValue value when value.TryGetValue<long>(out var integer):
                return integer;
            case JsonValue value when value.TryGetValue<double>(out var number):
                return number;
            case JsonValue value when value.TryGetValue<string>(out var text):
                return text;
            default:
                return node.ToJsonString();
        }
    }

    private sealed class FlowStyleEmitter : ChainedEventEmitter
    {
        public FlowStyleEmitter(IEventEmitter next) : base(next) { }

        public override void Emit(MappingStartEventInfo eventInfo, IEmitter emitter)
        {
            eventInfo.Style = MappingStyle.Flow;
            base.Emit(eventInfo, emitter);
        }

        public override void Emit(SequenceStartEventInfo eventInfo, IEmitter emitter)
        {
            eventInfo.Style = SequenceStyle.Flow;
            base.Emit(eventInfo, emitter);
        }
    }
}
