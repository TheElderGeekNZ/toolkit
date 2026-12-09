# Toolkit first slice

Date: 2026-12-09
Status: Approved

## Purpose

A personal Windows toolkit for one power user. This slice delivers a portable WPF shell and three daily tools: hash and encoding, JSON/XML/YAML formatting, and an IPv4 subnet calculator. The other backlog items stay out of this slice.

## Decisions

- UI: WPF on .NET 10. The research summary selected WPF. The Excel baseline note that says WinUI 3 is the earlier assumption.
- Shape: `Toolkit.App` (shell and views), `Toolkit.Core` (no WPF references), `Toolkit.Core.Tests` (xUnit).
- Navigation: a sidebar lists the tools. One tool view is visible at a time.
- Third-party UI library: AvalonEdit (`ICSharpCode.AvalonEdit`) in the formatter only.
- YAML library: YamlDotNet, referenced by `Toolkit.Core`.
- JSON: `System.Text.Json`. XML: `System.Xml.Linq`.
- Packaging: one self-contained `win-x64` single-file executable named `Toolkit.exe`.
- Settings file: `toolkit-settings.json` in the directory of `Environment.ProcessPath`.
- Core reports expected failures as `CoreResult` values.
- Each tool has a view and a view model. View models implement `INotifyPropertyChanged` and expose `ICommand` actions. There is no MVVM toolkit package.

## Scope

In this slice:

- Sidebar shell with three modules.
- F013 Hash & Encoding.
- F011 JSON / XML / YAML Formatter.
- F017 IP Subnet Calculator (IPv4 only).

## Solution layout

```
Toolkit.sln
src/Toolkit.App/                 WPF shell, views, view models
src/Toolkit.Core/                Hash, encoding, formatter, subnet, settings model
tests/Toolkit.Core.Tests/        xUnit
```

`Toolkit.App` targets `net10.0-windows` and references `Toolkit.Core`.
`Toolkit.Core` targets `net10.0`.
`Toolkit.Core.Tests` targets `net10.0` and references `Toolkit.Core`.
Nullable reference types and implicit usings are on.
`Toolkit.App` sets `<AssemblyName>Toolkit</AssemblyName>` and version `0.1.0`.

Publish:

```
dotnet publish src/Toolkit.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## Shell

`App` startup creates a `SettingsStore`, loads settings, and builds a fixed module list. Registration is an explicit list in code. There is no reflection scan.

```csharp
public interface IToolModule
{
    string Id { get; }
    string Title { get; }
    FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store);
}

public interface ISettingsStore
{
    SettingsDocument Current { get; }
    bool Save();
}
```

Both interfaces live in `Toolkit.App`. `SettingsStore` implements `ISettingsStore`.

Module order and ids:

| Order | Title | Id |
| --- | --- | --- |
| 1 | Hash & Encoding | `hash-encoding` |
| 2 | Formatter | `formatter` |
| 3 | Subnet Calculator | `subnet` |

`MainWindow` is a sidebar of about 220 pixels and a content region. Minimum window size is 880 by 560. The window uses the default WPF theme. Selecting a sidebar item replaces the content region and saves `lastToolId`.

On startup the shell opens `lastToolId`. An unknown id, or a missing settings file, opens `hash-encoding`.

If `CreateView` throws, the content region shows the exception message and the other sidebar items stay selectable.

Each tool view has a one-line status area at the bottom. The next action replaces that line. Copy uses `Clipboard.SetText`. Success shows `Copied.` Failure shows `Could not copy.`

## Settings

`Toolkit.Core` owns the settings model and JSON serialization. `Toolkit.App` owns the path and the file.

Path: `Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, "toolkit-settings.json")`.
Single-file publish extracts the app to a temp folder, so the store uses `Environment.ProcessPath` and does not use `AppContext.BaseDirectory`.

```json
{
  "lastToolId": "hash-encoding",
  "indentSize": 2,
  "lastCidr": "",
  "history": []
}
```

`indentSize` is `2` or `4`. Any other stored value loads as `2`.
`lastCidr` is the last subnet text the user calculated. It is restored into the input and is calculated only when the user runs Calculate.
`history` holds at most 20 items, newest first.

History item:

```json
{
  "at": "2026-12-09T03:45:00Z",
  "operation": "hash-text",
  "inputPreview": "abc",
  "inputTruncated": false,
  "outputs": {
    "MD5": "900150983cd24fb0d6963f7d28e17f72",
    "SHA-1": "a9993e364706816aba3e25717850c26c9cd0d89d",
    "SHA-256": "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
    "SHA-384": "cb00753f45a35e8bb5a03d699ac65007272c32ab0eded1631a8b605a43ff5bed8086072ba1e7cc2358baeca134c825a7",
    "SHA-512": "ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f"
  },
  "outputTruncated": false
}
```

`operation` is one of `hash-text`, `hash-file`, `base64-encode`, `base64-decode`, `url-encode`, `url-decode`, `hex-encode`, `hex-decode`.
Hash operations store all five digest keys. Encode and decode operations store one key, `result`.
GUID generation is omitted from history.
Text `inputPreview` is at most 80 characters. `inputTruncated` is true when the source text is longer.
File history stores the path in `inputPreview`, up to 1024 characters, and stores no file bytes.
Each output value is stored in full when it is at most 2000 characters. A longer value is stored as its first 2000 characters and `outputTruncated` is true.
A failed action does not append history.

`at` is UTC, round-tripped as ISO-8601.

Load and save behavior:

- Missing file: in-memory defaults, no status error.
- JSON that does not deserialize: copy the original bytes to `toolkit-settings.json.bak` (replace an existing bak), load defaults, and show `Settings file was unreadable and was reset.` If the bak copy fails, still load defaults and show that same status.
- `Save` writes the whole file and returns `true` when the write succeeds. A `false` return shows `Settings could not be saved.` on the active tool and the session keeps the in-memory settings. The corrupt-file reset message is shown on the tool that opens at startup.
- Save runs after a successful history append, an indent change, a successful subnet calculation, a tool switch, and window close.

`SettingsDocument.FromJson` returns `CoreResult<SettingsDocument>`. The `.bak` copy and the status line stay in the app.

## Shared result type

```csharp
public sealed record CoreResult<T>(T? Value, string? Error, int? Line = null, int? Column = null)
{
    public bool Ok => Error is null;
    public static CoreResult<T> Success(T value) => new(value, null);
    public static CoreResult<T> Fail(string error, int? line = null, int? column = null) => new(default, error, line, column);
}
```

`Ok` is true only when `Error` is null. A successful formatter validation uses `Success(true)`.
`Line` and `Column` are 1-based when a parser reports a position. The status line appends ` (line {line}, column {column})` in that case.

## Hash & Encoding

The view has a Text / File mode, a text box or a path plus Browse, five digest rows, an encoding section, a GUID row, and a history list. Each digest, encoding result, and the GUID has a Copy button.

Text hashes use UTF-8 with no BOM. All five algorithms run together:

- MD5
- SHA-1
- SHA-256
- SHA-384
- SHA-512

Digests are lowercase hex. File hashing reads the file once through a stream and updates an `IncrementalHash` for each algorithm. The file is not loaded as a string. A read error discards every digest from that attempt.

Encoding operations:

- Base64 encode and decode use UTF-8 with `Convert.ToBase64String` and `Convert.FromBase64String`, with no inserted line breaks. Decode rejects whitespace.
- URL encode and decode use `Uri.EscapeDataString` and `Uri.UnescapeDataString`.
- Hex encode writes the lowercase hex of the UTF-8 bytes. Hex decode accepts an even count of hex digits, with no spaces and no `0x` prefix, then decodes those bytes as UTF-8.

GUID uses `Guid.NewGuid()` formatted with `"D"` in lowercase. The view shows the latest GUID and a Copy button.

Empty-input status strings:

- Text hash: `Enter text to hash.`
- File hash with no path: `Choose a file to hash.`
- Encode: `Enter text to encode.`
- Decode: `Enter text to decode.`

Other status strings:

- Hash success: `Hashed with 5 algorithms.`
- Encode or decode success: `Done.`
- GUID success: `GUID generated.`
- Unreadable file: `Could not read {path}: {message}`
- Bad Base64: `Base64 input is not valid.`
- Base64 that is valid Base64 and invalid UTF-8: `Base64 input is not valid UTF-8.`
- Bad URL escape: `URL input is not valid.`
- Bad hex: `Hex input must be an even number of hex digits.`
- Hex that is valid hex and invalid UTF-8: `Hex input is not valid UTF-8.`

Cancelling the file dialog leaves the view unchanged.

Core surface:

```csharp
public static class HashService
{
    public static CoreResult<IReadOnlyDictionary<string, string>> HashText(string text);
    public static CoreResult<IReadOnlyDictionary<string, string>> HashFile(string path);
}

public static class EncodingService
{
    public static CoreResult<string> Base64Encode(string text);
    public static CoreResult<string> Base64Decode(string text);
    public static CoreResult<string> UrlEncode(string text);
    public static CoreResult<string> UrlDecode(string text);
    public static CoreResult<string> HexEncode(string text);
    public static CoreResult<string> HexDecode(string text);
}

public static class GuidService
{
    public static string NewGuid();
}
```

Digest dictionary keys are `MD5`, `SHA-1`, `SHA-256`, `SHA-384`, and `SHA-512`.

## Formatter

Two AvalonEdit panes: source on the left, result on the right. Controls: source format, target format, indent (2 or 4), Format, Minify, Validate, and Convert.

Formats are JSON, XML, and YAML.

- Format and Minify read the source format and write the result pane. The source pane stays unchanged.
- Validate reads the source format and updates the status line only. The result pane stays unchanged.
- Convert reads both formats. When they are the same, Convert pretty-prints like Format.
- Indent applies to Format and Convert. Minify ignores indent.
- The indent control loads and saves `indentSize`.

JSON accepts the default `System.Text.Json` subset: no comments and no trailing commas. Property order is preserved.

XML format re-serializes with indentation and keeps an XML declaration when the source has one. Minify saves with formatting disabled.

YAML format uses YamlDotNet block style and the selected indent. Minify uses flow style. Documents must be JSON-compatible: maps, sequences, and scalars (string, integer, float, bool, null). Any other YAML tag fails with `Unsupported YAML construct.`

Conversion uses a `JsonNode` tree as the hub.

JSON and YAML map objects, arrays, strings, numbers, bools, and null in both directions. Integers that fit in `Int64` stay integers. A number whose fractional part is zero, and that fits in `Int64`, is written as an integer.

JSON to XML wraps the root value in a `<root>` element:

- A root object becomes `<root>` with one child per property.
- A root array becomes `<root>` with one `<item>` per element.
- A root scalar becomes `<root>` with that scalar as text.
- An object property becomes a child element of that name. A property that is not a valid XML name fails, and the error includes the property name.
- A property whose name starts with `@` becomes an attribute. The attribute name is the property name without `@`. Attribute values are strings.
- A property named `#text` becomes the parent's text content.
- A JSON array property becomes a child element of the property name, with one `<item>` child per array element.
- Numbers and bools are written as text. `null` is written as the text `null`.

XML to a JSON value uses these element rules:

1. No attributes and no child elements: empty text becomes `""`. Other text is coerced: `true` and `false` become bools, `null` becomes JSON null, an optional minus sign and digits that fit in `Int64` become an integer, any other JSON number form becomes a double, and every remaining value stays a string.
2. No attributes, no text, at least one child, and every child named `item`: the value is a JSON array of those children, including when there is only one `item`.
3. Every other element is a JSON object. Each attribute `name` becomes `@name` with a string value. Non-whitespace text becomes `#text` as a string, with no coercion. One child of a given name becomes a property. Two or more children of the same name become a JSON array in document order.

The document element name is dropped: the document's JSON value is the result of applying those rules to the document element.

Accepted conversion losses:

- A JSON string that is exactly `true`, `false`, `null`, or a number comes back as a bool, null, or number when it travels through a text-only XML element.
- A JSON object whose only content is one or more `item` properties comes back as an array. Example: `{"item":"a"}` comes back as `["a"]`.

This document is the conversion fixture. JSON to XML to JSON returns the same JSON:

```json
{
  "person": { "@id": "1", "#text": "Ada" },
  "tags": ["a", "b"]
}
```

```xml
<root>
  <person id="1">Ada</person>
  <tags>
    <item>a</item>
    <item>b</item>
  </tags>
</root>
```

Status strings:

- Empty format or minify: `Nothing to format.`
- Empty validate: `Nothing to validate.`
- Empty convert: `Nothing to convert.`
- Format success: `Formatted.`
- Minify success: `Minified.`
- Validate success: `Valid.`
- Convert success: `Converted.`

A parse or convert failure leaves the result pane unchanged. The status line is the error text, plus the 1-based position suffix when `Line` and `Column` are set.

Core surface:

```csharp
public enum DocumentFormat { Json, Xml, Yaml }

public static class FormatterService
{
    public static CoreResult<string> Format(string source, DocumentFormat format, int indentSize);
    public static CoreResult<string> Minify(string source, DocumentFormat format);
    public static CoreResult<bool> Validate(string source, DocumentFormat format);
    public static CoreResult<string> Convert(string source, DocumentFormat from, DocumentFormat to, int indentSize);
}
```

## Subnet Calculator

IPv4 only. The view has a CIDR box, a mask box, a Calculate button, a target-prefix box, a Split button, and a read-only result panel.

- If the CIDR box contains a slash, Calculate ignores the mask box and calls `CalculateCidr`.
- If the CIDR box is an address with no slash, Calculate requires the mask box and calls `CalculateMask`.
- Enter in either input box runs Calculate.
- The result panel shows prefix, subnet mask, wildcard mask, network, broadcast, first host, last host, usable host count, address binary, and mask binary.
- Split fills a list of child networks. Each row shows network, prefix, first host, last host, and usable count.

`SubnetInfo` fields: `Address`, `PrefixLength`, `SubnetMask`, `WildcardMask`, `NetworkAddress`, `BroadcastAddress`, `FirstHost`, `LastHost`, `UsableHostCount` (`long`), `AddressBinary`, `MaskBinary`.

Binary form is four groups of eight bits separated by dots, for example `11000000.10101000.00000001.00001010`.
Wildcard mask is each subnet-mask octet subtracted from 255.

Usable hosts:

- Prefix 0 through 30: `2^(32 - prefix) - 2`.
- Prefix 31: `2`. Network is the lower address and broadcast is the upper address. First host is the lower address and last host is the upper address (RFC 3021).
- Prefix 32: `1`. Network, broadcast, first host, and last host are the address itself.

`192.168.1.10/24` produces network `192.168.1.0`, broadcast `192.168.1.255`, first host `192.168.1.1`, last host `192.168.1.254`, usable `254`, mask `255.255.255.0`, wildcard `0.0.0.255`. Address `192.168.1.10` with mask `255.255.255.0` produces that same result.

Split:

- The target prefix is an integer from `PrefixLength + 1` through 32.
- A target less than or equal to the current prefix fails with `Choose a prefix more specific than /{current}.` The current result stays visible.
- The child count is `2^(target - current)`. A count above 4096 fails with `Split would produce {count} networks. Choose a closer prefix.` The current result stays visible.
- Otherwise the list contains every child in ascending order. `SubnetSummary` has network address, prefix, first host, last host, and usable count.
- `10.0.0.0/8` split to `/10` returns `10.0.0.0/10`, `10.64.0.0/10`, `10.128.0.0/10`, and `10.192.0.0/10`.

A successful calculation saves `lastCidr`. A mask calculation saves the typed address plus the prefix, for example `192.168.1.10/24`.

Status strings:

- Empty input: `Enter an IPv4 address and prefix or mask.`
- Bad address: `Enter a valid IPv4 address.`
- Prefix outside 0–32: `Prefix must be from 0 to 32.`
- Non-contiguous mask: `Mask must be a contiguous IPv4 mask.`
- Calculate success: `Calculated.`
- Split success: `Split into {count} networks.`

Core surface:

```csharp
public static class SubnetService
{
    public static CoreResult<SubnetInfo> CalculateCidr(string cidr);
    public static CoreResult<SubnetInfo> CalculateMask(string address, string dottedMask);
    public static CoreResult<IReadOnlyList<SubnetSummary>> Split(SubnetInfo network, int targetPrefix);
}
```

## Data flow

1. Startup loads settings and creates the module for `lastToolId`.
2. The view calls Core only when the user runs an action: Hash, an encoding button, New GUID, Format, Minify, Validate, Convert, Calculate, Enter on a subnet input, or Split.
3. The view model calls Core, then updates results and the status line.
4. On success, hash and encoding actions append history and the app saves settings. GUID generation does not append history.
5. A successful subnet calculation saves `lastCidr`.
6. An indent change saves `indentSize`.
7. A tool switch saves `lastToolId`.
8. Window close saves the current settings.

## Error handling

Expected problems stay on that tool's status line. The previous result stays visible. Expected problems open no modal and leave the process running. An unexpected exception at a command boundary is caught, shown as the exception message on the status line, and leaves the previous result visible.

## Testing

`dotnet test` runs `Toolkit.Core.Tests`. This slice has no UI automation.

Hash and encoding:

- SHA-256 of UTF-8 `abc` is `ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad`.
- SHA-256 of zero bytes is `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`. `HashFile` on an empty file includes that value under `SHA-256`. `HashText("")` fails with `Enter text to hash.`
- A temp file containing the bytes of `abc` produces the same five digests as `HashText("abc")`.
- Base64, URL, and hex round-trip an ASCII string that includes a space and a slash.
- `Base64Decode` of `****` returns a failed result.
- `HexDecode` of `abc` returns a failed result.

Subnet:

- `192.168.1.10/24` matches the field values listed under Subnet Calculator.
- Address `192.168.1.10` with mask `255.255.255.0` matches that CIDR result.
- `192.168.1.10/31` has usable count 2, first host `192.168.1.10`, and last host `192.168.1.11`.
- `192.168.1.10/32` has usable count 1, and network, broadcast, first host, and last host are all `192.168.1.10`.
- `10.0.0.0/8` split to prefix 10 returns the four networks listed under Subnet Calculator.
- Mask `255.255.255.1` fails.
- Prefix `33` fails.
- Split of a `/24` to prefix `24` or `16` fails, and the error text asks for a more specific prefix.

Formatter:

- Format then minify of `{"b":1,"a":[true,null]}` preserves property order `b`, then `a`, and the same JSON values.
- JSON to YAML to JSON preserves that document.
- The person/tags fixture under Formatter converts JSON to XML to JSON unchanged.
- `{` is invalid JSON and returns a failure.
- `:` is invalid YAML and returns a failure.
- The YAML document `widget: !!python/object:example.Widget {}` fails with `Unsupported YAML construct.`

Settings:

- A `SettingsDocument` with a tool id, indent 4, a CIDR, and one history item survives `ToJson` then `FromJson`.
- `FromJson("{")` returns a failure.

Manual check after `dotnet publish`:

- First launch, with no settings file beside the exe, shows Hash & Encoding and the three sidebar items.
- Switch to Subnet Calculator, close, launch again, and the subnet tool is selected.
- Calculate a CIDR, close, launch again, and the CIDR input is restored.
- `toolkit-settings.json` is in the publish folder beside `Toolkit.exe`.

## Out of scope

- The other 21 backlog features. The timestamp converter from the research summary is also out of this slice.
- IPv6, a free-form VLSM planner, and address-class labels.
- Installer, MSIX, auto-update, and telemetry.
- Per-algorithm hash toggles. All five digests always run.
- Syntax highlighting outside the formatter.
- UI automation and a custom visual theme.
- Window bounds in the settings file.

## Done when

- `dotnet test` passes.
- The published `Toolkit.exe` starts offline on a machine without a separate .NET install and passes the manual check.
- Each tool matches the status strings and field rules in this spec.
