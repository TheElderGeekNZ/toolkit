# Toolkit First Slice Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a portable .NET 10 WPF toolkit with a sidebar shell, Hash & Encoding, a JSON/XML/YAML formatter, and an IPv4 subnet calculator.

**Architecture:** `Toolkit.Core` holds pure logic and returns `CoreResult` for expected failures. `Toolkit.App` is a WPF sidebar that hosts one tool view at a time and writes `toolkit-settings.json` beside the executable. xUnit covers Core only.

**Tech Stack:** .NET 10, WPF, xUnit, YamlDotNet, AvalonEdit 6.3.1.120.

The hash, formatter, and subnet tools share `CoreResult`, settings, and one shell, so they stay in this plan. Each task is still independently testable.

## Global Constraints

- UI is WPF on .NET 10. `Toolkit.App` targets `net10.0-windows`. `Toolkit.Core` and `Toolkit.Core.Tests` target `net10.0`.
- Assembly name is `Toolkit`. Version is `0.1.0`.
- Nullable reference types and implicit usings are on.
- The only third-party UI library is AvalonEdit (`ICSharpCode.AvalonEdit`), used by the formatter.
- YAML uses YamlDotNet in `Toolkit.Core`. JSON uses `System.Text.Json`. XML uses `System.Xml.Linq`.
- Publish one self-contained `win-x64` single-file executable:

```
dotnet publish src/Toolkit.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

- Settings path is `Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, "toolkit-settings.json")`. Do not use `AppContext.BaseDirectory`.
- Core reports expected failures as `CoreResult` values.
- View models implement `INotifyPropertyChanged` and expose `ICommand` actions. There is no MVVM toolkit package.
- Tool ids and titles, in order: `hash-encoding` / Hash & Encoding, `formatter` / Formatter, `subnet` / Subnet Calculator.
- Minimum window size is 880 by 560. Sidebar width is about 220. Default WPF theme.
- `Line` and `Column` on `CoreResult` are 1-based. The status line appends ` (line {line}, column {column})` when both are set.
- Text hashes and text encodings use UTF-8 with no BOM. Digests and hex output are lowercase.
- Digest keys are `MD5`, `SHA-1`, `SHA-256`, `SHA-384`, `SHA-512`. All five always run.
- History holds at most 20 items, newest first. GUID generation is omitted from history.
- IPv4 only. `/31` usable count is 2 (RFC 3021). `/32` usable count is 1.
- Out of scope: the other backlog tools, IPv6, installers, MSIX, auto-update, telemetry, per-algorithm toggles, UI automation, a custom theme, and window bounds in settings.

## File structure

- `Directory.Build.props` — nullable and implicit usings for every project.
- `.gitignore` — build outputs.
- `src/Toolkit.Core/CoreResult.cs` — shared success/failure record.
- `src/Toolkit.Core/SettingsDocument.cs` — settings model, JSON round trip, history truncation.
- `src/Toolkit.Core/HashService.cs` — text and streaming file digests.
- `src/Toolkit.Core/EncodingService.cs` — Base64, URL, and hex.
- `src/Toolkit.Core/GuidService.cs` — lowercase GUID v4.
- `src/Toolkit.Core/FormatterService.cs` — format, minify, validate, convert dispatch.
- `src/Toolkit.Core/JsonFormatter.cs` — JSON parse, normalize, write.
- `src/Toolkit.Core/YamlFormatter.cs` — YAML parse and YamlDotNet write.
- `src/Toolkit.Core/XmlFormatter.cs` — XML format and JSON hub conversion.
- `src/Toolkit.App/Shell/IToolModule.cs` — module contract.
- `src/Toolkit.App/Shell/ISettingsStore.cs` — save contract.
- `src/Toolkit.App/Shell/SettingsStore.cs` — file beside the exe, including `.bak`.
- `src/Toolkit.App/Shell/ViewModelBase.cs` — property change and status.
- `src/Toolkit.App/Shell/RelayCommand.cs` — command boundary that catches exceptions.
- `src/Toolkit.App/Shell/StatusText.cs` — success text or error plus position.
- `src/Toolkit.App/Tools/Hash/HashToolModule.cs` — registers Hash & Encoding.
- `src/Toolkit.App/Tools/Hash/HashViewModel.cs` — hash, encode, GUID, history.
- `src/Toolkit.App/Tools/Hash/HashView.xaml` — hash tool layout.
- `src/Toolkit.App/Tools/Hash/HashView.xaml.cs` — browse and copy.
- `src/Toolkit.App/Tools/Formatter/FormatterToolModule.cs` — registers Formatter.
- `src/Toolkit.App/Tools/Formatter/FormatterViewModel.cs` — formatter actions.
- `src/Toolkit.App/Tools/Formatter/FormatterView.xaml` — AvalonEdit panes.
- `src/Toolkit.App/Tools/Formatter/FormatterView.xaml.cs` — editor text transfer.
- `src/Toolkit.App/Tools/Formatter/JsonHighlighting.xshd` — JSON highlighting.
- `src/Toolkit.App/Tools/Subnet/SubnetToolModule.cs` — registers Subnet Calculator.
- `src/Toolkit.App/Tools/Subnet/SubnetViewModel.cs` — calculate and split.
- `src/Toolkit.App/Tools/Subnet/SubnetView.xaml` — subnet layout.
- `src/Toolkit.App/Tools/Subnet/SubnetView.xaml.cs` — code-behind.
- `src/Toolkit.App/MainWindow.xaml` — sidebar and content region.
- `src/Toolkit.App/MainWindow.xaml.cs` — module selection and save on close.
- `src/Toolkit.App/App.xaml.cs` — load settings and show the window.
- `tests/Toolkit.Core.Tests/*Tests.cs` — one test file per Core type.

---

### Task 1: Solution and CoreResult

**Files:**
- Create: `Directory.Build.props`
- Create: `.gitignore`
- Create: `src/Toolkit.Core/Toolkit.Core.csproj`
- Create: `src/Toolkit.Core/CoreResult.cs`
- Create: `tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj`
- Create: `tests/Toolkit.Core.Tests/CoreResultTests.cs`
- Test: `tests/Toolkit.Core.Tests/CoreResultTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `Toolkit.Core.CoreResult<T>` with `Value`, `Error`, `Line`, `Column`, `Ok`, `Success(T)`, and `Fail(string, int?, int?)`.

- [ ] **Step 1: Create the solution**

Run from `D:\Projects\Toolkit`:

```powershell
dotnet new sln -n Toolkit
dotnet new classlib -n Toolkit.Core -o src/Toolkit.Core -f net10.0
dotnet new xunit -n Toolkit.Core.Tests -o tests/Toolkit.Core.Tests -f net10.0
dotnet sln Toolkit.sln add src/Toolkit.Core/Toolkit.Core.csproj
dotnet sln Toolkit.sln add tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj
dotnet add tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj reference src/Toolkit.Core/Toolkit.Core.csproj
Remove-Item src/Toolkit.Core/Class1.cs
Remove-Item tests/Toolkit.Core.Tests/UnitTest1.cs -ErrorAction SilentlyContinue
```

Write `Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
```

Write `.gitignore`:

```gitignore
bin/
obj/
.vs/
*.user
```

- [ ] **Step 2: Write the failing test**

Write `tests/Toolkit.Core.Tests/CoreResultTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class CoreResultTests
{
    [Fact]
    public void Success_is_ok_and_has_no_error()
    {
        var result = CoreResult<string>.Success("abc");

        Assert.True(result.Ok);
        Assert.Equal("abc", result.Value);
        Assert.Null(result.Error);
        Assert.Null(result.Line);
        Assert.Null(result.Column);
    }

    [Fact]
    public void Fail_is_not_ok_and_keeps_position()
    {
        var result = CoreResult<string>.Fail("bad", 2, 4);

        Assert.False(result.Ok);
        Assert.Null(result.Value);
        Assert.Equal("bad", result.Error);
        Assert.Equal(2, result.Line);
        Assert.Equal(4, result.Column);
    }
}
```

- [ ] **Step 3: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter CoreResultTests -v q`

Expected: FAIL because `CoreResult` does not exist.

- [ ] **Step 4: Write CoreResult**

Write `src/Toolkit.Core/CoreResult.cs`:

```csharp
namespace Toolkit.Core;

public sealed record CoreResult<T>(T? Value, string? Error, int? Line = null, int? Column = null)
{
    public bool Ok => Error is null;

    public static CoreResult<T> Success(T value) => new(value, null);

    public static CoreResult<T> Fail(string error, int? line = null, int? column = null) =>
        new(default, error, line, column);
}
```

- [ ] **Step 5: Run the test to verify it passes**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter CoreResultTests -v q`

Expected: PASS, 2 tests.

- [ ] **Step 6: Commit**

```powershell
git init
git add Directory.Build.props .gitignore Toolkit.sln src/Toolkit.Core tests/Toolkit.Core.Tests docs/superpowers
git commit -m "feat: add solution scaffold and CoreResult"
```

---

### Task 2: Settings document

**Files:**
- Create: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Test: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`.
- Produces:
  - `SettingsDocument` with `LastToolId`, `IndentSize`, `LastCidr`, `History`, `ToJson()`, `FromJson(string)`, `AddTextHistory(string operation, string text, IReadOnlyDictionary<string, string> outputs)`, `AddFileHistory(string operation, string path, IReadOnlyDictionary<string, string> outputs)`.
  - `HistoryEntry` with `At`, `Operation`, `InputPreview`, `InputTruncated`, `Outputs`, `OutputTruncated`.

- [ ] **Step 1: Write the failing tests**

Write `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class SettingsDocumentTests
{
    [Fact]
    public void Round_trip_keeps_tool_indent_cidr_and_history()
    {
        var document = new SettingsDocument
        {
            LastToolId = "subnet",
            IndentSize = 4,
            LastCidr = "192.168.1.10/24"
        };
        document.AddTextHistory("hash-text", "abc", new Dictionary<string, string>
        {
            ["SHA-256"] = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"
        });

        var loaded = SettingsDocument.FromJson(document.ToJson());

        Assert.True(loaded.Ok);
        Assert.Equal("subnet", loaded.Value!.LastToolId);
        Assert.Equal(4, loaded.Value.IndentSize);
        Assert.Equal("192.168.1.10/24", loaded.Value.LastCidr);
        Assert.Equal("hash-text", loaded.Value.History[0].Operation);
        Assert.Equal("abc", loaded.Value.History[0].InputPreview);
        Assert.Equal(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            loaded.Value.History[0].Outputs["SHA-256"]);
        Assert.Equal(DateTimeOffset.UtcNow.Date, loaded.Value.History[0].At.UtcDateTime.Date);
    }

    [Fact]
    public void Broken_json_fails()
    {
        var loaded = SettingsDocument.FromJson("{");

        Assert.False(loaded.Ok);
    }

    [Fact]
    public void Indent_other_than_2_or_4_loads_as_2()
    {
        var loaded = SettingsDocument.FromJson("""{"indentSize":3}""");

        Assert.True(loaded.Ok);
        Assert.Equal(2, loaded.Value!.IndentSize);
        Assert.Equal("hash-encoding", loaded.Value.LastToolId);
        Assert.Equal("", loaded.Value.LastCidr);
        Assert.Empty(loaded.Value.History);
    }

    [Fact]
    public void Text_history_truncates_preview_and_outputs_and_caps_at_20()
    {
        var document = new SettingsDocument();
        var longText = new string('a', 90);
        var longOutput = new string('b', 2005);

        for (var i = 0; i < 21; i++)
        {
            document.AddTextHistory("base64-encode", longText, new Dictionary<string, string>
            {
                ["result"] = longOutput + i
            });
        }

        Assert.Equal(20, document.History.Count);
        Assert.Equal(80, document.History[0].InputPreview.Length);
        Assert.True(document.History[0].InputTruncated);
        Assert.Equal(2000, document.History[0].Outputs["result"].Length);
        Assert.True(document.History[0].OutputTruncated);
        Assert.EndsWith("20", document.History[0].Outputs["result"].Replace(new string('b', 2000), ""));
    }

    [Fact]
    public void File_history_stores_the_path_and_no_extra_text()
    {
        var document = new SettingsDocument();
        var path = "C:\\temp\\" + new string('p', 1100) + ".bin";

        document.AddFileHistory("hash-file", path, new Dictionary<string, string>
        {
            ["MD5"] = "abc"
        });

        Assert.Equal(1024, document.History[0].InputPreview.Length);
        Assert.True(document.History[0].InputTruncated);
        Assert.Equal("hash-file", document.History[0].Operation);
        Assert.Equal("abc", document.History[0].Outputs["MD5"]);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter SettingsDocumentTests -v q`

Expected: FAIL because `SettingsDocument` does not exist.

- [ ] **Step 3: Write SettingsDocument**

Write `src/Toolkit.Core/SettingsDocument.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Toolkit.Core;

public sealed class HistoryEntry
{
    public DateTimeOffset At { get; set; }
    public string Operation { get; set; } = "";
    public string InputPreview { get; set; } = "";
    public bool InputTruncated { get; set; }
    public Dictionary<string, string> Outputs { get; set; } = new();
    public bool OutputTruncated { get; set; }
}

public sealed class SettingsDocument
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public string LastToolId { get; set; } = "hash-encoding";
    public int IndentSize { get; set; } = 2;
    public string LastCidr { get; set; } = "";
    public List<HistoryEntry> History { get; set; } = new();

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static CoreResult<SettingsDocument> FromJson(string json)
    {
        try
        {
            var document = JsonSerializer.Deserialize<SettingsDocument>(json, Options);
            if (document is null)
                return CoreResult<SettingsDocument>.Fail("Settings JSON was empty.");

            if (string.IsNullOrWhiteSpace(document.LastToolId))
                document.LastToolId = "hash-encoding";
            document.IndentSize = document.IndentSize is 2 or 4 ? document.IndentSize : 2;
            document.LastCidr ??= "";
            document.History ??= new List<HistoryEntry>();
            foreach (var entry in document.History)
                entry.Outputs ??= new Dictionary<string, string>();
            return CoreResult<SettingsDocument>.Success(document);
        }
        catch (JsonException)
        {
            return CoreResult<SettingsDocument>.Fail("Settings JSON could not be read.");
        }
    }

    public void AddTextHistory(string operation, string text, IReadOnlyDictionary<string, string> outputs)
    {
        var preview = text.Length <= 80 ? text : text[..80];
        Add(operation, preview, text.Length > 80, outputs);
    }

    public void AddFileHistory(string operation, string path, IReadOnlyDictionary<string, string> outputs)
    {
        var preview = path.Length <= 1024 ? path : path[..1024];
        Add(operation, preview, path.Length > 1024, outputs);
    }

    private void Add(string operation, string preview, bool inputTruncated, IReadOnlyDictionary<string, string> outputs)
    {
        var stored = new Dictionary<string, string>();
        var outputTruncated = false;
        foreach (var pair in outputs)
        {
            if (pair.Value.Length <= 2000)
            {
                stored[pair.Key] = pair.Value;
            }
            else
            {
                stored[pair.Key] = pair.Value[..2000];
                outputTruncated = true;
            }
        }

        History.Insert(0, new HistoryEntry
        {
            At = DateTimeOffset.UtcNow,
            Operation = operation,
            InputPreview = preview,
            InputTruncated = inputTruncated,
            Outputs = stored,
            OutputTruncated = outputTruncated
        });
        while (History.Count > 20)
            History.RemoveAt(History.Count - 1);
    }
}
```

The file-history test's `Assert.EndsWith("20", ...)` is wrong for the 21st call because the newest item is iteration `i == 20` and the truncated value is the first 2000 `b` characters, which drops the suffix digit. Fix the test before running it so the newest item is identified by call order, not by a digit inside the truncated output.

Replace the cap assertion block with:

```csharp
        Assert.Equal(20, document.History.Count);
        Assert.Equal(80, document.History[0].InputPreview.Length);
        Assert.True(document.History[0].InputTruncated);
        Assert.Equal(2000, document.History[0].Outputs["result"].Length);
        Assert.True(document.History[0].OutputTruncated);
        Assert.Equal("base64-encode", document.History[0].Operation);
        Assert.Equal("base64-encode", document.History[19].Operation);
```

And change the loop body so each output is only `longOutput` (no suffix). The cap and truncation are what the test proves.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter SettingsDocumentTests -v q`

Expected: PASS, 5 tests.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: add settings document and history limits"
```

---

### Task 3: Hash service

**Files:**
- Create: `src/Toolkit.Core/HashService.cs`
- Create: `tests/Toolkit.Core.Tests/HashServiceTests.cs`
- Test: `tests/Toolkit.Core.Tests/HashServiceTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`.
- Produces: `HashService.HashText(string text)` and `HashService.HashFile(string path)`, both returning `CoreResult<IReadOnlyDictionary<string, string>>`.

- [ ] **Step 1: Write the failing tests**

Write `tests/Toolkit.Core.Tests/HashServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class HashServiceTests
{
    [Fact]
    public void HashText_of_abc_matches_known_digests()
    {
        var result = HashService.HashText("abc");

        Assert.True(result.Ok);
        Assert.Equal("900150983cd24fb0d6963f7d28e17f72", result.Value!["MD5"]);
        Assert.Equal("a9993e364706816aba3e25717850c26c9cd0d89d", result.Value["SHA-1"]);
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", result.Value["SHA-256"]);
        Assert.Equal("cb00753f45a35e8bb5a03d699ac65007272c32ab0eded1631a8b605a43ff5bed8086072ba1e7cc2358baeca134c825a7", result.Value["SHA-384"]);
        Assert.Equal("ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f", result.Value["SHA-512"]);
    }

    [Fact]
    public void HashText_empty_fails()
    {
        var result = HashService.HashText("");

        Assert.False(result.Ok);
        Assert.Equal("Enter text to hash.", result.Error);
    }

    [Fact]
    public void HashFile_of_abc_bytes_matches_HashText()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, "abc"u8.ToArray());
            var file = HashService.HashFile(path);
            var text = HashService.HashText("abc");

            Assert.True(file.Ok);
            Assert.Equal(text.Value, file.Value);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void HashFile_empty_file_has_empty_sha256()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, Array.Empty<byte>());
            var result = HashService.HashFile(path);

            Assert.True(result.Ok);
            Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", result.Value!["SHA-256"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void HashFile_missing_path_names_the_file()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var result = HashService.HashFile(missing);

        Assert.False(result.Ok);
        Assert.StartsWith($"Could not read {missing}:", result.Error);
    }

    [Fact]
    public void HashFile_blank_path_asks_for_a_file()
    {
        var result = HashService.HashFile("  ");

        Assert.Equal("Choose a file to hash.", result.Error);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter HashServiceTests -v q`

Expected: FAIL because `HashService` does not exist.

- [ ] **Step 3: Write HashService**

Write `src/Toolkit.Core/HashService.cs`:

```csharp
using System.Security.Cryptography;
using System.Text;

namespace Toolkit.Core;

public static class HashService
{
    private static readonly (string Name, HashAlgorithmName Algorithm)[] Algorithms =
    [
        ("MD5", HashAlgorithmName.MD5),
        ("SHA-1", HashAlgorithmName.SHA1),
        ("SHA-256", HashAlgorithmName.SHA256),
        ("SHA-384", HashAlgorithmName.SHA384),
        ("SHA-512", HashAlgorithmName.SHA512)
    ];

    public static CoreResult<IReadOnlyDictionary<string, string>> HashText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<IReadOnlyDictionary<string, string>>.Fail("Enter text to hash.");

        return CoreResult<IReadOnlyDictionary<string, string>>.Success(
            Digest(new MemoryStream(Encoding.UTF8.GetBytes(text)), pathForErrors: null));
    }

    public static CoreResult<IReadOnlyDictionary<string, string>> HashFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return CoreResult<IReadOnlyDictionary<string, string>>.Fail("Choose a file to hash.");

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return CoreResult<IReadOnlyDictionary<string, string>>.Success(Digest(stream, path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return CoreResult<IReadOnlyDictionary<string, string>>.Fail($"Could not read {path}: {ex.Message}");
        }
    }

    private static Dictionary<string, string> Digest(Stream stream, string? pathForErrors)
    {
        var hashers = Algorithms
            .Select(item => (item.Name, Hash: IncrementalHash.CreateHash(item.Algorithm)))
            .ToArray();
        try
        {
            var buffer = new byte[81920];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                foreach (var hasher in hashers)
                    hasher.Hash.AppendData(buffer.AsSpan(0, read));
            }

            return hashers.ToDictionary(
                hasher => hasher.Name,
                hasher => Convert.ToHexString(hasher.Hash.GetHashAndReset()).ToLowerInvariant());
        }
        catch (Exception ex) when (pathForErrors is not null && ex is IOException or UnauthorizedAccessException)
        {
            throw;
        }
        finally
        {
            foreach (var hasher in hashers)
                hasher.Hash.Dispose();
        }
    }
}
```

`HashText` currently calls `Digest`, which returns a dictionary and does not use `CoreResult` for a mid-read failure. A `MemoryStream` read does not fail. Leave that path as written. `HashFile` catches IO exceptions around the stream open and the read by moving the read loop inside the `try` of `HashFile`. Replace `HashFile` and `Digest` with this version so a failure after the stream opens still discards partial digests:

```csharp
    public static CoreResult<IReadOnlyDictionary<string, string>> HashFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return CoreResult<IReadOnlyDictionary<string, string>>.Fail("Choose a file to hash.");

        FileStream? stream = null;
        var hashers = Algorithms
            .Select(item => (item.Name, Hash: IncrementalHash.CreateHash(item.Algorithm)))
            .ToArray();
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var buffer = new byte[81920];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                foreach (var hasher in hashers)
                    hasher.Hash.AppendData(buffer.AsSpan(0, read));
            }

            var digests = hashers.ToDictionary(
                hasher => hasher.Name,
                hasher => Convert.ToHexString(hasher.Hash.GetHashAndReset()).ToLowerInvariant());
            return CoreResult<IReadOnlyDictionary<string, string>>.Success(digests);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return CoreResult<IReadOnlyDictionary<string, string>>.Fail($"Could not read {path}: {ex.Message}");
        }
        finally
        {
            stream?.Dispose();
            foreach (var hasher in hashers)
                hasher.Hash.Dispose();
        }
    }

    private static Dictionary<string, string> Digest(Stream stream)
    {
        var hashers = Algorithms
            .Select(item => (item.Name, Hash: IncrementalHash.CreateHash(item.Algorithm)))
            .ToArray();
        try
        {
            var buffer = new byte[81920];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                foreach (var hasher in hashers)
                    hasher.Hash.AppendData(buffer.AsSpan(0, read));
            }

            return hashers.ToDictionary(
                hasher => hasher.Name,
                hasher => Convert.ToHexString(hasher.Hash.GetHashAndReset()).ToLowerInvariant());
        }
        finally
        {
            foreach (var hasher in hashers)
                hasher.Hash.Dispose();
        }
    }
```

`HashText` calls `Digest(new MemoryStream(...))` and wraps the dictionary in `Success`. Do not keep the earlier `Digest(stream, pathForErrors)` signature.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter HashServiceTests -v q`

Expected: PASS, 6 tests.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/HashService.cs tests/Toolkit.Core.Tests/HashServiceTests.cs
git commit -m "feat: add text and file hashing"
```

---

### Task 4: Encoding and GUID

**Files:**
- Create: `src/Toolkit.Core/EncodingService.cs`
- Create: `src/Toolkit.Core/GuidService.cs`
- Create: `tests/Toolkit.Core.Tests/EncodingServiceTests.cs`
- Test: `tests/Toolkit.Core.Tests/EncodingServiceTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`.
- Produces: `EncodingService.Base64Encode`, `Base64Decode`, `UrlEncode`, `UrlDecode`, `HexEncode`, `HexDecode`, each `(string text) -> CoreResult<string>`. `GuidService.NewGuid() -> string`.

- [ ] **Step 1: Write the failing tests**

Write `tests/Toolkit.Core.Tests/EncodingServiceTests.cs`:

```csharp
using System.Text.RegularExpressions;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class EncodingServiceTests
{
    private const string Sample = "a b/c";

    [Fact]
    public void Base64_url_and_hex_round_trip()
    {
        Assert.Equal(Sample, EncodingService.Base64Decode(EncodingService.Base64Encode(Sample).Value!).Value);
        Assert.Equal(Sample, EncodingService.UrlDecode(EncodingService.UrlEncode(Sample).Value!).Value);
        Assert.Equal(Sample, EncodingService.HexDecode(EncodingService.HexEncode(Sample).Value!).Value);
    }

    [Fact]
    public void Empty_encode_and_decode_fail()
    {
        Assert.Equal("Enter text to encode.", EncodingService.Base64Encode("").Error);
        Assert.Equal("Enter text to decode.", EncodingService.Base64Decode("").Error);
        Assert.Equal("Enter text to encode.", EncodingService.UrlEncode("").Error);
        Assert.Equal("Enter text to decode.", EncodingService.HexDecode("").Error);
    }

    [Fact]
    public void Bad_base64_and_whitespace_fail()
    {
        Assert.Equal("Base64 input is not valid.", EncodingService.Base64Decode("****").Error);
        Assert.Equal("Base64 input is not valid.", EncodingService.Base64Decode("YQ== ").Error);
    }

    [Fact]
    public void Base64_invalid_utf8_fails()
    {
        Assert.Equal("Base64 input is not valid UTF-8.", EncodingService.Base64Decode("/w==").Error);
    }

    [Fact]
    public void Bad_url_escape_fails()
    {
        Assert.Equal("URL input is not valid.", EncodingService.UrlDecode("%").Error);
    }

    [Fact]
    public void Bad_hex_and_invalid_utf8_fail()
    {
        Assert.Equal("Hex input must be an even number of hex digits.", EncodingService.HexDecode("abc").Error);
        Assert.Equal("Hex input must be an even number of hex digits.", EncodingService.HexDecode("0x61").Error);
        Assert.Equal("Hex input is not valid UTF-8.", EncodingService.HexDecode("ff").Error);
    }

    [Fact]
    public void NewGuid_is_lowercase_version_4()
    {
        var first = GuidService.NewGuid();
        var second = GuidService.NewGuid();

        Assert.Matches(
            new Regex("^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$"),
            first);
        Assert.NotEqual(first, second);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter EncodingServiceTests -v q`

Expected: FAIL because `EncodingService` does not exist.

- [ ] **Step 3: Write EncodingService and GuidService**

Write `src/Toolkit.Core/EncodingService.cs`:

```csharp
using System.Text;

namespace Toolkit.Core;

public static class EncodingService
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static CoreResult<string> Base64Encode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to encode.");
        return CoreResult<string>.Success(Convert.ToBase64String(Utf8.GetBytes(text)));
    }

    public static CoreResult<string> Base64Decode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to decode.");
        if (text.Any(char.IsWhiteSpace))
            return CoreResult<string>.Fail("Base64 input is not valid.");
        try
        {
            var bytes = Convert.FromBase64String(text);
            return CoreResult<string>.Success(Utf8.GetString(bytes));
        }
        catch (FormatException)
        {
            return CoreResult<string>.Fail("Base64 input is not valid.");
        }
        catch (DecoderFallbackException)
        {
            return CoreResult<string>.Fail("Base64 input is not valid UTF-8.");
        }
    }

    public static CoreResult<string> UrlEncode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to encode.");
        return CoreResult<string>.Success(Uri.EscapeDataString(text));
    }

    public static CoreResult<string> UrlDecode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to decode.");
        try
        {
            return CoreResult<string>.Success(Uri.UnescapeDataString(text));
        }
        catch (UriFormatException)
        {
            return CoreResult<string>.Fail("URL input is not valid.");
        }
    }

    public static CoreResult<string> HexEncode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to encode.");
        return CoreResult<string>.Success(Convert.ToHexString(Utf8.GetBytes(text)).ToLowerInvariant());
    }

    public static CoreResult<string> HexDecode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to decode.");
        if (text.Length % 2 != 0 || text.Any(ch => !Uri.IsHexDigit(ch)))
            return CoreResult<string>.Fail("Hex input must be an even number of hex digits.");
        try
        {
            var bytes = Convert.FromHexString(text);
            return CoreResult<string>.Success(Utf8.GetString(bytes));
        }
        catch (DecoderFallbackException)
        {
            return CoreResult<string>.Fail("Hex input is not valid UTF-8.");
        }
    }
}
```

Write `src/Toolkit.Core/GuidService.cs`:

```csharp
namespace Toolkit.Core;

public static class GuidService
{
    public static string NewGuid() => Guid.NewGuid().ToString("D");
}
```

`Guid.ToString("D")` is already lowercase.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter EncodingServiceTests -v q`

Expected: PASS, 7 tests.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/EncodingService.cs src/Toolkit.Core/GuidService.cs tests/Toolkit.Core.Tests/EncodingServiceTests.cs
git commit -m "feat: add encoding tools and GUID generation"
```

---

### Task 5: Subnet service

**Files:**
- Create: `src/Toolkit.Core/SubnetService.cs`
- Create: `tests/Toolkit.Core.Tests/SubnetServiceTests.cs`
- Test: `tests/Toolkit.Core.Tests/SubnetServiceTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`.
- Produces:
  - `SubnetInfo` with `Address`, `PrefixLength`, `SubnetMask`, `WildcardMask`, `NetworkAddress`, `BroadcastAddress`, `FirstHost`, `LastHost`, `UsableHostCount`, `AddressBinary`, `MaskBinary`.
  - `SubnetSummary` with `NetworkAddress`, `PrefixLength`, `FirstHost`, `LastHost`, `UsableHostCount`.
  - `SubnetService.CalculateCidr(string cidr)`, `CalculateMask(string address, string dottedMask)`, `Split(SubnetInfo network, int targetPrefix)`.

- [ ] **Step 1: Write the failing tests**

Write `tests/Toolkit.Core.Tests/SubnetServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class SubnetServiceTests
{
    [Fact]
    public void Cidr_24_has_the_spec_fields()
    {
        var result = SubnetService.CalculateCidr("192.168.1.10/24");

        Assert.True(result.Ok);
        var info = result.Value!;
        Assert.Equal("192.168.1.10", info.Address);
        Assert.Equal(24, info.PrefixLength);
        Assert.Equal("255.255.255.0", info.SubnetMask);
        Assert.Equal("0.0.0.255", info.WildcardMask);
        Assert.Equal("192.168.1.0", info.NetworkAddress);
        Assert.Equal("192.168.1.255", info.BroadcastAddress);
        Assert.Equal("192.168.1.1", info.FirstHost);
        Assert.Equal("192.168.1.254", info.LastHost);
        Assert.Equal(254, info.UsableHostCount);
        Assert.Equal("11000000.10101000.00000001.00001010", info.AddressBinary);
        Assert.Equal("11111111.11111111.11111111.00000000", info.MaskBinary);
    }

    [Fact]
    public void Mask_input_matches_cidr_24()
    {
        var cidr = SubnetService.CalculateCidr("192.168.1.10/24").Value!;
        var mask = SubnetService.CalculateMask("192.168.1.10", "255.255.255.0").Value!;

        Assert.Equal(cidr, mask);
    }

    [Fact]
    public void Prefix_31_and_32_follow_the_host_rules()
    {
        var slash31 = SubnetService.CalculateCidr("192.168.1.10/31").Value!;
        Assert.Equal(2, slash31.UsableHostCount);
        Assert.Equal("192.168.1.10", slash31.FirstHost);
        Assert.Equal("192.168.1.11", slash31.LastHost);

        var slash32 = SubnetService.CalculateCidr("192.168.1.10/32").Value!;
        Assert.Equal(1, slash32.UsableHostCount);
        Assert.Equal("192.168.1.10", slash32.NetworkAddress);
        Assert.Equal("192.168.1.10", slash32.BroadcastAddress);
        Assert.Equal("192.168.1.10", slash32.FirstHost);
        Assert.Equal("192.168.1.10", slash32.LastHost);
    }

    [Fact]
    public void Split_10_8_into_10_returns_four_networks()
    {
        var network = SubnetService.CalculateCidr("10.0.0.0/8").Value!;
        var split = SubnetService.Split(network, 10);

        Assert.True(split.Ok);
        Assert.Equal(
            new[] { "10.0.0.0", "10.64.0.0", "10.128.0.0", "10.192.0.0" },
            split.Value!.Select(item => item.NetworkAddress).ToArray());
        Assert.All(split.Value!, item => Assert.Equal(10, item.PrefixLength));
    }

    [Theory]
    [InlineData("255.255.255.1")]
    public void Non_contiguous_mask_fails(string mask)
    {
        var result = SubnetService.CalculateMask("192.168.1.10", mask);

        Assert.Equal("Mask must be a contiguous IPv4 mask.", result.Error);
    }

    [Fact]
    public void Prefix_33_fails()
    {
        Assert.Equal("Prefix must be from 0 to 32.", SubnetService.CalculateCidr("192.168.1.10/33").Error);
    }

    [Fact]
    public void Split_to_same_or_wider_prefix_fails()
    {
        var network = SubnetService.CalculateCidr("192.168.1.0/24").Value!;

        Assert.Equal("Choose a prefix more specific than /24.", SubnetService.Split(network, 24).Error);
        Assert.Equal("Choose a prefix more specific than /24.", SubnetService.Split(network, 16).Error);
    }

    [Fact]
    public void Empty_cidr_asks_for_input()
    {
        Assert.Equal("Enter an IPv4 address and prefix or mask.", SubnetService.CalculateCidr("  ").Error);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter SubnetServiceTests -v q`

Expected: FAIL because `SubnetService` does not exist.

- [ ] **Step 3: Write SubnetService**

Write `src/Toolkit.Core/SubnetService.cs`:

```csharp
using System.Globalization;

namespace Toolkit.Core;

public sealed record SubnetInfo(
    string Address,
    int PrefixLength,
    string SubnetMask,
    string WildcardMask,
    string NetworkAddress,
    string BroadcastAddress,
    string FirstHost,
    string LastHost,
    long UsableHostCount,
    string AddressBinary,
    string MaskBinary);

public sealed record SubnetSummary(
    string NetworkAddress,
    int PrefixLength,
    string FirstHost,
    string LastHost,
    long UsableHostCount);

public static class SubnetService
{
    public static CoreResult<SubnetInfo> CalculateCidr(string cidr)
    {
        if (string.IsNullOrWhiteSpace(cidr))
            return CoreResult<SubnetInfo>.Fail("Enter an IPv4 address and prefix or mask.");

        var parts = cidr.Trim().Split('/');
        if (parts.Length != 2)
            return CoreResult<SubnetInfo>.Fail("Enter an IPv4 address and prefix or mask.");
        if (!TryParseAddress(parts[0], out var address))
            return CoreResult<SubnetInfo>.Fail("Enter a valid IPv4 address.");
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var prefix))
            return CoreResult<SubnetInfo>.Fail("Prefix must be from 0 to 32.");
        return Build(address, prefix);
    }

    public static CoreResult<SubnetInfo> CalculateMask(string addressText, string dottedMask)
    {
        if (string.IsNullOrWhiteSpace(addressText) || string.IsNullOrWhiteSpace(dottedMask))
            return CoreResult<SubnetInfo>.Fail("Enter an IPv4 address and prefix or mask.");
        if (!TryParseAddress(addressText.Trim(), out var address))
            return CoreResult<SubnetInfo>.Fail("Enter a valid IPv4 address.");
        if (!TryParseAddress(dottedMask.Trim(), out var mask) || !IsContiguous(mask))
            return CoreResult<SubnetInfo>.Fail("Mask must be a contiguous IPv4 mask.");

        var prefix = mask == 0 ? 0 : 32 - System.Numerics.BitOperations.TrailingZeroCount(mask);
        return Build(address, prefix);
    }

    public static CoreResult<IReadOnlyList<SubnetSummary>> Split(SubnetInfo network, int targetPrefix)
    {
        if (targetPrefix <= network.PrefixLength || targetPrefix > 32)
            return CoreResult<IReadOnlyList<SubnetSummary>>.Fail(
                $"Choose a prefix more specific than /{network.PrefixLength}.");

        var bits = targetPrefix - network.PrefixLength;
        var count = 1L << bits;
        if (count > 4096)
            return CoreResult<IReadOnlyList<SubnetSummary>>.Fail(
                $"Split would produce {count} networks. Choose a closer prefix.");

        if (!TryParseAddress(network.NetworkAddress, out var start))
            return CoreResult<IReadOnlyList<SubnetSummary>>.Fail("Enter a valid IPv4 address.");

        var step = 1u << (32 - targetPrefix);
        var rows = new List<SubnetSummary>();
        for (long i = 0; i < count; i++)
        {
            var child = Build(start + (uint)i * step, targetPrefix).Value!;
            rows.Add(new SubnetSummary(
                child.NetworkAddress,
                child.PrefixLength,
                child.FirstHost,
                child.LastHost,
                child.UsableHostCount));
        }

        return CoreResult<IReadOnlyList<SubnetSummary>>.Success(rows);
    }

    private static CoreResult<SubnetInfo> Build(uint address, int prefix)
    {
        if (prefix is < 0 or > 32)
            return CoreResult<SubnetInfo>.Fail("Prefix must be from 0 to 32.");

        var mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        var network = address & mask;
        var broadcast = network | ~mask;
        string first;
        string last;
        long usable;
        if (prefix == 32)
        {
            first = last = Format(address);
            usable = 1;
            network = address;
            broadcast = address;
        }
        else if (prefix == 31)
        {
            first = Format(network);
            last = Format(broadcast);
            usable = 2;
        }
        else
        {
            first = Format(network + 1);
            last = Format(broadcast - 1);
            usable = (1L << (32 - prefix)) - 2;
        }

        var wildcard = ~mask;
        return CoreResult<SubnetInfo>.Success(new SubnetInfo(
            Format(address),
            prefix,
            Format(mask),
            Format(wildcard),
            Format(network),
            Format(broadcast),
            first,
            last,
            usable,
            Binary(address),
            Binary(mask)));
    }

    private static bool TryParseAddress(string text, out uint address)
    {
        address = 0;
        var parts = text.Split('.');
        if (parts.Length != 4)
            return false;
        for (var i = 0; i < 4; i++)
        {
            if (!byte.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var octet))
                return false;
            address = (address << 8) | octet;
        }
        return true;
    }

    private static bool IsContiguous(uint mask)
    {
        var inverted = ~mask;
        return (inverted & (inverted + 1)) == 0;
    }

    private static string Format(uint address) =>
        string.Create(CultureInfo.InvariantCulture, $"{(address >> 24) & 255}.{(address >> 16) & 255}.{(address >> 8) & 255}.{address & 255}");

    private static string Binary(uint address)
    {
        var octets = new string[4];
        for (var i = 0; i < 4; i++)
            octets[i] = Convert.ToString((address >> (24 - 8 * i)) & 255, 2).PadLeft(8, '0');
        return string.Join('.', octets);
    }
}
```

`string.Create` with an interpolated string is valid in modern C# as `string.Create` is not required. Use ordinary interpolation instead of `string.Create`:

```csharp
private static string Format(uint address) =>
    $"{(address >> 24) & 255}.{(address >> 16) & 255}.{(address >> 8) & 255}.{address & 255}";
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter SubnetServiceTests -v q`

Expected: PASS, 8 tests.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/SubnetService.cs tests/Toolkit.Core.Tests/SubnetServiceTests.cs
git commit -m "feat: add IPv4 subnet calculation and split"
```

---

### Task 6: JSON formatter

**Files:**
- Create: `src/Toolkit.Core/FormatterService.cs`
- Create: `src/Toolkit.Core/JsonFormatter.cs`
- Create: `tests/Toolkit.Core.Tests/JsonFormatterTests.cs`
- Test: `tests/Toolkit.Core.Tests/JsonFormatterTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`.
- Produces: `DocumentFormat` (`Json`, `Xml`, `Yaml`) and `FormatterService.Format`, `Minify`, `Validate`, `Convert`. This task implements the JSON branch. XML and YAML branches return `Unknown format.` until later tasks replace them.

- [ ] **Step 1: Write the failing tests**

Write `tests/Toolkit.Core.Tests/JsonFormatterTests.cs`:

```csharp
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
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter JsonFormatterTests -v q`

Expected: FAIL because `FormatterService` does not exist.

- [ ] **Step 3: Write the JSON formatter**

Write `src/Toolkit.Core/JsonFormatter.cs`:

```csharp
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
        Normalize(node);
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

    public static void Normalize(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(pair => pair.Key).ToList())
            {
                var child = obj[key];
                if (child is null)
                    continue;
                if (child is JsonValue value && TryWholeNumber(value, out var integer))
                    obj[key] = JsonValue.Create(integer);
                else
                    Normalize(child);
            }
        }
        else if (node is JsonArray array)
        {
            for (var i = 0; i < array.Count; i++)
            {
                var child = array[i];
                if (child is null)
                    continue;
                if (child is JsonValue value && TryWholeNumber(value, out var integer))
                    array[i] = JsonValue.Create(integer);
                else
                    Normalize(child);
            }
        }
    }

    private static bool TryWholeNumber(JsonValue value, out long integer)
    {
        integer = 0;
        if (value.TryGetValue<long>(out _))
            return false;
        if (!value.TryGetValue<double>(out var number))
            return false;
        if (double.IsNaN(number) || double.IsInfinity(number) || number != Math.Truncate(number))
            return false;
        if (number < long.MinValue || number > long.MaxValue)
            return false;
        integer = (long)number;
        return true;
    }
}
```

Write `src/Toolkit.Core/FormatterService.cs`:

```csharp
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
        if (format != DocumentFormat.Json)
            return CoreResult<string>.Fail("Unknown format.");
        return JsonFormatter.Format(source, indentSize);
    }

    public static CoreResult<string> Minify(string source, DocumentFormat format)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<string>.Fail("Nothing to format.");
        if (format != DocumentFormat.Json)
            return CoreResult<string>.Fail("Unknown format.");
        return JsonFormatter.Minify(source);
    }

    public static CoreResult<bool> Validate(string source, DocumentFormat format)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<bool>.Fail("Nothing to validate.");
        if (format != DocumentFormat.Json)
            return CoreResult<bool>.Fail("Unknown format.");
        return JsonFormatter.Validate(source);
    }

    public static CoreResult<string> Convert(string source, DocumentFormat from, DocumentFormat to, int indentSize)
    {
        if (string.IsNullOrEmpty(source))
            return CoreResult<string>.Fail("Nothing to convert.");
        if (from != DocumentFormat.Json || to != DocumentFormat.Json)
            return CoreResult<string>.Fail("Unknown format.");
        return JsonFormatter.Format(source, indentSize);
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter JsonFormatterTests -v q`

Expected: PASS, 4 tests.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/FormatterService.cs src/Toolkit.Core/JsonFormatter.cs tests/Toolkit.Core.Tests/JsonFormatterTests.cs
git commit -m "feat: add JSON format, minify, and validate"
```

---

### Task 7: YAML formatter

**Files:**
- Create: `src/Toolkit.Core/YamlFormatter.cs`
- Modify: `src/Toolkit.Core/FormatterService.cs`
- Modify: `src/Toolkit.Core/Toolkit.Core.csproj`
- Create: `tests/Toolkit.Core.Tests/YamlFormatterTests.cs`
- Test: `tests/Toolkit.Core.Tests/YamlFormatterTests.cs`

**Interfaces:**
- Consumes: `FormatterService`, `JsonFormatter.Parse`, `JsonFormatter.WriteNode`, `DocumentFormat`.
- Produces: YAML branches of `Format`, `Minify`, `Validate`, and `Convert` for JSON ↔ YAML.

- [ ] **Step 1: Add YamlDotNet and write the failing tests**

Run: `dotnet add src/Toolkit.Core/Toolkit.Core.csproj package YamlDotNet`

Write `tests/Toolkit.Core.Tests/YamlFormatterTests.cs`:

```csharp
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
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(source), JsonNode.Parse(json.Value)));
    }

    [Fact]
    public void Colon_is_invalid_yaml()
    {
        var result = FormatterService.Validate(":", DocumentFormat.Yaml);

        Assert.False(result.Ok);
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
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter YamlFormatterTests -v q`

Expected: FAIL with `Unknown format.`

- [ ] **Step 3: Write YamlFormatter and update dispatch**

Write `src/Toolkit.Core/YamlFormatter.cs`:

```csharp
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
            var stream = new YamlStream();
            stream.Load(new StringReader(source));
            if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is null)
                return CoreResult<JsonNode?>.Fail("Unsupported YAML construct.");
            return ToJson(stream.Documents[0].RootNode);
        }
        catch (YamlException ex)
        {
            return CoreResult<JsonNode?>.Fail(ex.Message, ex.Start.Line, ex.Start.Column);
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

    private static CoreResult<string> WriteParsed(string source, int indentSize, bool flow)
    {
        var parsed = Parse(source);
        if (!parsed.Ok)
            return CoreResult<string>.Fail(parsed.Error!, parsed.Line, parsed.Column);
        return CoreResult<string>.Success(Write(parsed.Value, indentSize, flow));
    }

    private static CoreResult<JsonNode?> ToJson(YamlNode node)
    {
        if (node.Tag is not null && node.Tag.Value is not null && !AllowedTags.Contains(node.Tag.Value))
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
```

Replace `FormatterService.cs` with:

```csharp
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

        CoreResult<System.Text.Json.Nodes.JsonNode?> node = from switch
        {
            DocumentFormat.Json => JsonFormatter.Parse(source),
            DocumentFormat.Yaml => YamlFormatter.Parse(source),
            _ => CoreResult<System.Text.Json.Nodes.JsonNode?>.Fail("Unknown format.")
        };
        if (!node.Ok)
            return CoreResult<string>.Fail(node.Error!, node.Line, node.Column);

        return to switch
        {
            DocumentFormat.Json => CoreResult<string>.Success(JsonFormatter.WriteNode(node.Value, indentSize, indented: true)),
            DocumentFormat.Yaml => CoreResult<string>.Success(YamlFormatter.Write(node.Value, indentSize, flow: false)),
            _ => CoreResult<string>.Fail("Unknown format.")
        };
    }
}
```

If `YamlNode.Tag.Value` does not compile because `Tag` is already a string, use `node.Tag` in the allow-list check. YamlDotNet's `YamlNode.Tag` is a `string`. Use this check:

```csharp
if (!string.IsNullOrEmpty(node.Tag) && !AllowedTags.Contains(node.Tag))
    return CoreResult<JsonNode?>.Fail("Unsupported YAML construct.");
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "JsonFormatterTests|YamlFormatterTests" -v q`

Expected: PASS. JSON tests still pass.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core tests/Toolkit.Core.Tests/YamlFormatterTests.cs
git commit -m "feat: add YAML format and JSON conversion"
```

---

### Task 8: XML formatter

**Files:**
- Create: `src/Toolkit.Core/XmlFormatter.cs`
- Modify: `src/Toolkit.Core/FormatterService.cs`
- Create: `tests/Toolkit.Core.Tests/XmlFormatterTests.cs`
- Test: `tests/Toolkit.Core.Tests/XmlFormatterTests.cs`

**Interfaces:**
- Consumes: `FormatterService`, `JsonFormatter`, `YamlFormatter`, `DocumentFormat`.
- Produces: XML format, minify, validate, and conversion through the JSON hub, including the person/tags fixture.

- [ ] **Step 1: Write the failing tests**

Write `tests/Toolkit.Core.Tests/XmlFormatterTests.cs`:

```csharp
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
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Fixture), JsonNode.Parse(json.Value)));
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
        Assert.Contains("\n", formatted.Value);
        Assert.StartsWith("<?xml", minified.Value);
        Assert.DoesNotContain("\n  ", minified.Value);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter XmlFormatterTests -v q`

Expected: FAIL with `Unknown format.`

- [ ] **Step 3: Write XmlFormatter and update dispatch**

Write `src/Toolkit.Core/XmlFormatter.cs`:

```csharp
using System.Globalization;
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
        var parsed = Parse(source);
        if (!parsed.Ok)
            return CoreResult<string>.Fail(parsed.Error!, parsed.Line, parsed.Column);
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
        using var writer = new StringWriter();
        using (var xml = XmlWriter.Create(writer, settings))
            document.Save(xml);
        return writer.ToString();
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
```

Replace the switch arms in `FormatterService` so XML is handled. The full file is:

```csharp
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
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj -v q`

Expected: PASS for every Core test.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/XmlFormatter.cs src/Toolkit.Core/FormatterService.cs tests/Toolkit.Core.Tests/XmlFormatterTests.cs
git commit -m "feat: add XML format and JSON conversion"
```

---

### Task 9: Shell and Hash & Encoding view

**Files:**
- Create: `src/Toolkit.App/Toolkit.App.csproj` via `dotnet new wpf`
- Create: `src/Toolkit.App/Shell/IToolModule.cs`
- Create: `src/Toolkit.App/Shell/ISettingsStore.cs`
- Create: `src/Toolkit.App/Shell/SettingsStore.cs`
- Create: `src/Toolkit.App/Shell/ViewModelBase.cs`
- Create: `src/Toolkit.App/Shell/RelayCommand.cs`
- Create: `src/Toolkit.App/Shell/StatusText.cs`
- Create: `src/Toolkit.App/Tools/Hash/HashToolModule.cs`
- Create: `src/Toolkit.App/Tools/Hash/HashViewModel.cs`
- Create: `src/Toolkit.App/Tools/Hash/HashView.xaml`
- Create: `src/Toolkit.App/Tools/Hash/HashView.xaml.cs`
- Modify: `src/Toolkit.App/App.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`
- Test: `dotnet test` still passes. Launch with `dotnet run --project src/Toolkit.App`.

**Interfaces:**
- Consumes: `HashService`, `EncodingService`, `GuidService`, `SettingsDocument.AddTextHistory`, `SettingsDocument.AddFileHistory`.
- Produces: `IToolModule`, `ISettingsStore`, `SettingsStore.Load()`, `ViewModelBase`, `RelayCommand`, `StatusText.From`. The shell shows Hash & Encoding and saves `lastToolId`.

- [ ] **Step 1: Create the WPF project**

```powershell
dotnet new wpf -n Toolkit.App -o src/Toolkit.App -f net10.0-windows
dotnet sln Toolkit.sln add src/Toolkit.App/Toolkit.App.csproj
dotnet add src/Toolkit.App/Toolkit.App.csproj reference src/Toolkit.Core/Toolkit.Core.csproj
```

Set these properties in `src/Toolkit.App/Toolkit.App.csproj` inside the existing `PropertyGroup`:

```xml
<AssemblyName>Toolkit</AssemblyName>
<Version>0.1.0</Version>
```

- [ ] **Step 2: Write the shell types**

Write `src/Toolkit.App/Shell/IToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.Core;

namespace Toolkit.App.Shell;

public interface IToolModule
{
    string Id { get; }
    string Title { get; }
    FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store);
}
```

Write `src/Toolkit.App/Shell/ISettingsStore.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Shell;

public interface ISettingsStore
{
    SettingsDocument Current { get; }
    bool Save();
}
```

Write `src/Toolkit.App/Shell/SettingsStore.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Shell;

public sealed class SettingsStore : ISettingsStore
{
    private readonly string _path;
    public SettingsDocument Current { get; private set; }
    public string? StartupStatus { get; private set; }

    private SettingsStore(string path, SettingsDocument current, string? startupStatus)
    {
        _path = path;
        Current = current;
        StartupStatus = startupStatus;
    }

    public static SettingsStore Load()
    {
        var directory = Path.GetDirectoryName(Environment.ProcessPath)!;
        var path = Path.Combine(directory, "toolkit-settings.json");
        if (!File.Exists(path))
            return new SettingsStore(path, new SettingsDocument(), null);

        var json = File.ReadAllText(path);
        var loaded = SettingsDocument.FromJson(json);
        if (loaded.Ok)
            return new SettingsStore(path, loaded.Value!, null);

        try
        {
            File.Copy(path, path + ".bak", overwrite: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return new SettingsStore(path, new SettingsDocument(), "Settings file was unreadable and was reset.");
    }

    public bool Save()
    {
        try
        {
            File.WriteAllText(_path, Current.ToJson());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
```

Write `src/Toolkit.App/Shell/ViewModelBase.cs`:

```csharp
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Toolkit.App.Shell;

public abstract class ViewModelBase : INotifyPropertyChanged
{
    private string _status = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Status
    {
        get => _status;
        set => Set(ref _status, value);
    }

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
```

Write `src/Toolkit.App/Shell/RelayCommand.cs`:

```csharp
using System.Windows.Input;

namespace Toolkit.App.Shell;

public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Action<Exception> _onError;

    public RelayCommand(Action execute, Action<Exception> onError)
    {
        _execute = execute;
        _onError = onError;
    }

    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter)
    {
        try
        {
            _execute();
        }
        catch (Exception ex)
        {
            _onError(ex);
        }
    }
}
```

Write `src/Toolkit.App/Shell/StatusText.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Shell;

public static class StatusText
{
    public static string From<T>(CoreResult<T> result, string success)
    {
        if (result.Ok)
            return success;
        if (result.Line is int line && result.Column is int column)
            return $"{result.Error} (line {line}, column {column})";
        return result.Error ?? "";
    }
}
```

- [ ] **Step 3: Write the hash view model and view**

Write `src/Toolkit.App/Tools/Hash/HashViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Hash;

public sealed class DigestRow
{
    public string Name { get; init; } = "";
    public string Value { get; set; } = "";
}

public sealed class HashViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private string _inputText = "";
    private string _filePath = "";
    private bool _isFileMode;
    private string _encodeInput = "";
    private string _encodeOutput = "";
    private string _guid = "";

    public HashViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        History = new ObservableCollection<HistoryEntry>(settings.History);
        Digests = new ObservableCollection<DigestRow>(
            new[] { "MD5", "SHA-1", "SHA-256", "SHA-384", "SHA-512" }
                .Select(name => new DigestRow { Name = name }));
        HashCommand = new RelayCommand(Hash, OnError);
        EncodeCommand = new RelayCommand(() => Encode(encode: true), OnError);
        DecodeCommand = new RelayCommand(() => Encode(encode: false), OnError);
        GuidCommand = new RelayCommand(NewGuid, OnError);
        CopyCommand = new RelayCommand(CopySelected, OnError);
    }

    public ObservableCollection<DigestRow> Digests { get; }
    public ObservableCollection<HistoryEntry> History { get; }
    public string[] EncodeOperations { get; } = ["Base64", "URL", "Hex"];
    public string SelectedEncodeOperation { get; set; } = "Base64";
    public string? SelectedCopyText { get; set; }

    public string InputText { get => _inputText; set => Set(ref _inputText, value); }
    public string FilePath { get => _filePath; set => Set(ref _filePath, value); }
    public bool IsFileMode { get => _isFileMode; set => Set(ref _isFileMode, value); }
    public string EncodeInput { get => _encodeInput; set => Set(ref _encodeInput, value); }
    public string EncodeOutput { get => _encodeOutput; set => Set(ref _encodeOutput, value); }
    public string Guid { get => _guid; set => Set(ref _guid, value); }

    public ICommand HashCommand { get; }
    public ICommand EncodeCommand { get; }
    public ICommand DecodeCommand { get; }
    public ICommand GuidCommand { get; }
    public ICommand CopyCommand { get; }

    private void Hash()
    {
        var result = IsFileMode ? HashService.HashFile(FilePath) : HashService.HashText(InputText);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }
        foreach (var row in Digests)
            row.Value = result.Value![row.Name];
        DigestsReset();
        if (IsFileMode)
            _store.Current.AddFileHistory("hash-file", FilePath, result.Value!);
        else
            _store.Current.AddTextHistory("hash-text", InputText, result.Value!);
        RefreshHistory();
        Status = SaveOr("Hashed with 5 algorithms.");
    }

    private void Encode(bool encode)
    {
        CoreResult<string> result = (SelectedEncodeOperation, encode) switch
        {
            ("Base64", true) => EncodingService.Base64Encode(EncodeInput),
            ("Base64", false) => EncodingService.Base64Decode(EncodeInput),
            ("URL", true) => EncodingService.UrlEncode(EncodeInput),
            ("URL", false) => EncodingService.UrlDecode(EncodeInput),
            ("Hex", true) => EncodingService.HexEncode(EncodeInput),
            _ => EncodingService.HexDecode(EncodeInput)
        };
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }
        EncodeOutput = result.Value!;
        var operation = SelectedEncodeOperation.ToLowerInvariant() + (encode ? "-encode" : "-decode");
        if (operation == "url-encode")
            operation = "url-encode";
        operation = SelectedEncodeOperation switch
        {
            "Base64" => encode ? "base64-encode" : "base64-decode",
            "URL" => encode ? "url-encode" : "url-decode",
            _ => encode ? "hex-encode" : "hex-decode"
        };
        _store.Current.AddTextHistory(operation, EncodeInput, new Dictionary<string, string> { ["result"] = result.Value! });
        RefreshHistory();
        Status = SaveOr("Done.");
    }

    private void NewGuid()
    {
        Guid = GuidService.NewGuid();
        Status = "GUID generated.";
    }

    private void CopySelected()
    {
        try
        {
            if (string.IsNullOrEmpty(SelectedCopyText))
                return;
            Clipboard.SetText(SelectedCopyText);
            Status = "Copied.";
        }
        catch (Exception)
        {
            Status = "Could not copy.";
        }
    }

    private void RefreshHistory()
    {
        History.Clear();
        foreach (var entry in _store.Current.History)
            History.Add(entry);
    }

    private string SaveOr(string success)
    {
        return _store.Save() ? success : "Settings could not be saved.";
    }

    private void DigestsReset()
    {
        PropertyChangedDigests();
    }

    private void PropertyChangedDigests()
    {
        var current = Digests.ToList();
        Digests.Clear();
        foreach (var row in current)
            Digests.Add(row);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Remove the unused first `operation` assignment in `Encode`. The switch that sets `operation` is the one to keep. Delete these lines from `Encode`:

```csharp
        var operation = SelectedEncodeOperation.ToLowerInvariant() + (encode ? "-encode" : "-decode");
        if (operation == "url-encode")
            operation = "url-encode";
```

Write `src/Toolkit.App/Tools/Hash/HashToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Hash;

public sealed class HashToolModule : IToolModule
{
    public string Id => "hash-encoding";
    public string Title => "Hash & Encoding";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store)
    {
        var model = new HashViewModel(settings, store);
        return new HashView(model);
    }
}
```

Write `src/Toolkit.App/Tools/Hash/HashView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Hash.HashView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <Grid>
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="*" />
        <ColumnDefinition Width="16" />
        <ColumnDefinition Width="*" />
      </Grid.ColumnDefinitions>
      <DockPanel Grid.Column="0">
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
          <RadioButton Content="Text" IsChecked="{Binding IsFileMode, Converter={StaticResource InverseBool}}" Margin="0,0,12,0" />
          <RadioButton Content="File" IsChecked="{Binding IsFileMode}" />
        </StackPanel>
        <Button DockPanel.Dock="Top" Content="Hash" Command="{Binding HashCommand}" Margin="0,0,0,8" HorizontalAlignment="Left" />
        <TextBox DockPanel.Dock="Top" Text="{Binding InputText, UpdateSourceTrigger=PropertyChanged}" AcceptsReturn="True" Height="80" Margin="0,0,0,8" Visibility="{Binding IsFileMode, Converter={StaticResource InverseBoolToVis}}" />
        <DockPanel DockPanel.Dock="Top" Margin="0,0,0,8" Visibility="{Binding IsFileMode, Converter={StaticResource BoolToVis}}">
          <Button DockPanel.Dock="Right" Content="Browse" Click="Browse_Click" Margin="8,0,0,0" />
          <TextBox Text="{Binding FilePath, UpdateSourceTrigger=PropertyChanged}" />
        </DockPanel>
        <ItemsControl ItemsSource="{Binding Digests}">
          <ItemsControl.ItemTemplate>
            <DataTemplate>
              <DockPanel Margin="0,2">
                <TextBlock DockPanel.Dock="Left" Width="70" Text="{Binding Name}" />
                <Button DockPanel.Dock="Right" Content="Copy" Click="CopyDigest_Click" Tag="{Binding Value}" />
                <TextBox IsReadOnly="True" Text="{Binding Value}" />
              </DockPanel>
            </DataTemplate>
          </ItemsControl.ItemTemplate>
        </ItemsControl>
      </DockPanel>
      <DockPanel Grid.Column="2">
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
          <ComboBox Width="100" ItemsSource="{Binding EncodeOperations}" SelectedItem="{Binding SelectedEncodeOperation}" />
          <Button Content="Encode" Command="{Binding EncodeCommand}" Margin="8,0,0,0" />
          <Button Content="Decode" Command="{Binding DecodeCommand}" Margin="8,0,0,0" />
        </StackPanel>
        <TextBox DockPanel.Dock="Top" Text="{Binding EncodeInput, UpdateSourceTrigger=PropertyChanged}" AcceptsReturn="True" Height="60" Margin="0,0,0,8" />
        <DockPanel DockPanel.Dock="Top" Margin="0,0,0,8">
          <Button DockPanel.Dock="Right" Content="Copy" Click="CopyOutput_Click" />
          <TextBox IsReadOnly="True" Text="{Binding EncodeOutput}" />
        </DockPanel>
        <DockPanel DockPanel.Dock="Top" Margin="0,0,0,8">
          <Button DockPanel.Dock="Right" Content="Copy" Click="CopyGuid_Click" />
          <Button DockPanel.Dock="Left" Content="New GUID" Command="{Binding GuidCommand}" Margin="0,0,8,0" />
          <TextBox IsReadOnly="True" Text="{Binding Guid}" />
        </DockPanel>
        <ListBox ItemsSource="{Binding History}" DisplayMemberPath="InputPreview" />
      </DockPanel>
    </Grid>
  </DockPanel>
</UserControl>
```

The view uses three converters. Add them to `App.xaml` resources in this same step:

```xml
<Application.Resources>
  <BooleanToVisibilityConverter x:Key="BoolToVis" />
  <local:InverseBoolConverter x:Key="InverseBool" />
  <local:InverseBoolToVisibilityConverter x:Key="InverseBoolToVis" />
</Application.Resources>
```

Write `src/Toolkit.App/InverseBoolConverter.cs`:

```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Toolkit.App;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is false;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is false;
}

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not Visibility.Visible;
}
```

Set the `App.xaml` root to `xmlns:local="clr-namespace:Toolkit.App"`.

Write `src/Toolkit.App/Tools/Hash/HashView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Toolkit.App.Tools.Hash;

public partial class HashView : UserControl
{
    private readonly HashViewModel _model;

    public HashView(HashViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog();
        if (dialog.ShowDialog() != true)
            return;
        _model.FilePath = dialog.FileName;
    }

    private void CopyDigest_Click(object sender, RoutedEventArgs e)
    {
        _model.SelectedCopyText = (string?)((Button)sender).Tag;
        _model.CopyCommand.Execute(null);
    }

    private void CopyOutput_Click(object sender, RoutedEventArgs e)
    {
        _model.SelectedCopyText = _model.EncodeOutput;
        _model.CopyCommand.Execute(null);
    }

    private void CopyGuid_Click(object sender, RoutedEventArgs e)
    {
        _model.SelectedCopyText = _model.Guid;
        _model.CopyCommand.Execute(null);
    }
}
```

- [ ] **Step 4: Wire MainWindow and App**

Replace `src/Toolkit.App/MainWindow.xaml`:

```xml
<Window x:Class="Toolkit.App.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Toolkit" MinWidth="880" MinHeight="560" Width="1100" Height="700">
  <Grid>
    <Grid.ColumnDefinitions>
      <ColumnDefinition Width="220" />
      <ColumnDefinition Width="*" />
    </Grid.ColumnDefinitions>
    <ListBox x:Name="ToolList" DisplayMemberPath="Title" SelectionChanged="ToolList_SelectionChanged" />
    <ContentControl x:Name="ToolContent" Grid.Column="1" />
  </Grid>
</Window>
```

Replace `src/Toolkit.App/MainWindow.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;
using Toolkit.App.Shell;
using Toolkit.App.Tools.Hash;

namespace Toolkit.App;

public partial class MainWindow : Window
{
    private readonly SettingsStore _store;
    private readonly List<IToolModule> _modules;
    private bool _loading = true;

    public MainWindow(SettingsStore store)
    {
        _store = store;
        _modules =
        [
            new HashToolModule()
        ];
        InitializeComponent();
        ToolList.ItemsSource = _modules;
        var selected = _modules.FirstOrDefault(module => module.Id == store.Current.LastToolId) ?? _modules[0];
        ToolList.SelectedItem = selected;
        _loading = false;
        ShowModule(selected);
    }

    private void ToolList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ToolList.SelectedItem is not IToolModule module)
            return;
        _store.Current.LastToolId = module.Id;
        if (!_store.Save() && ToolContent.Content is FrameworkElement { DataContext: ViewModelBase model })
            model.Status = "Settings could not be saved.";
        ShowModule(module);
    }

    private void ShowModule(IToolModule module)
    {
        try
        {
            var view = module.CreateView(_store.Current, _store);
            ToolContent.Content = view;
            if (_store.StartupStatus is not null && view.DataContext is ViewModelBase model && string.IsNullOrEmpty(model.Status))
                model.Status = _store.StartupStatus;
        }
        catch (Exception ex)
        {
            ToolContent.Content = new TextBlock { Text = ex.Message, Margin = new Thickness(12), TextWrapping = TextWrapping.Wrap };
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _store.Save();
        base.OnClosed(e);
    }
}
```

Replace `App.xaml.cs` `OnStartup` so it does not use the default `StartupUri`. Remove `StartupUri` from `App.xaml`.

```csharp
using System.Windows;
using Toolkit.App.Shell;

namespace Toolkit.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var store = SettingsStore.Load();
        var window = new MainWindow(store);
        window.Show();
    }
}
```

- [ ] **Step 5: Build and run the Core tests**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS.

Run: `dotnet run --project src/Toolkit.App`

Expected: a window titled Toolkit opens, the sidebar contains Hash & Encoding, and hashing `abc` shows SHA-256 `ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad`. Close the window.

- [ ] **Step 6: Commit**

```powershell
git add src/Toolkit.App Toolkit.sln
git commit -m "feat: add the shell and hash tool"
```

---

### Task 10: Formatter view

**Files:**
- Create: `src/Toolkit.App/Tools/Formatter/FormatterToolModule.cs`
- Create: `src/Toolkit.App/Tools/Formatter/FormatterViewModel.cs`
- Create: `src/Toolkit.App/Tools/Formatter/FormatterView.xaml`
- Create: `src/Toolkit.App/Tools/Formatter/FormatterView.xaml.cs`
- Create: `src/Toolkit.App/Tools/Formatter/JsonHighlighting.xshd`
- Modify: `src/Toolkit.App/Toolkit.App.csproj`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`
- Test: `dotnet test` and a manual format of `{"b":1}`.

**Interfaces:**
- Consumes: `FormatterService`, `IToolModule`, `ISettingsStore`, `StatusText.From`, `DocumentFormat`.
- Produces: the Formatter sidebar item. `WriteResult` is true only when the result pane should change.

- [ ] **Step 1: Add AvalonEdit**

Run: `dotnet add src/Toolkit.App/Toolkit.App.csproj package AvalonEdit --version 6.3.1.120`

- [ ] **Step 2: Write the formatter view model**

Write `src/Toolkit.App/Tools/Formatter/FormatterViewModel.cs`:

```csharp
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Formatter;

public sealed class FormatterViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private int _indentSize;
    private string _sourceText = "";
    private string _resultText = "";

    public FormatterViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _indentSize = settings.IndentSize is 2 or 4 ? settings.IndentSize : 2;
        SourceFormat = DocumentFormat.Json;
        TargetFormat = DocumentFormat.Json;
        FormatCommand = new RelayCommand(() => Run(FormatterService.Format(SourceText, SourceFormat, IndentSize), "Formatted.", writeResult: true), OnError);
        MinifyCommand = new RelayCommand(() => Run(FormatterService.Minify(SourceText, SourceFormat), "Minified.", writeResult: true), OnError);
        ValidateCommand = new RelayCommand(Validate, OnError);
        ConvertCommand = new RelayCommand(() => Run(FormatterService.Convert(SourceText, SourceFormat, TargetFormat, IndentSize), "Converted.", writeResult: true), OnError);
    }

    public DocumentFormat[] Formats { get; } = [DocumentFormat.Json, DocumentFormat.Xml, DocumentFormat.Yaml];
    public int[] IndentChoices { get; } = [2, 4];
    public DocumentFormat SourceFormat { get; set; }
    public DocumentFormat TargetFormat { get; set; }
    public string SourceText { get => _sourceText; set => Set(ref _sourceText, value); }
    public string ResultText { get => _resultText; set => Set(ref _resultText, value); }
    public bool WriteResult { get; private set; }

    public int IndentSize
    {
        get => _indentSize;
        set
        {
            if (value is not (2 or 4) || value == _indentSize)
                return;
            _indentSize = value;
            Set(ref _indentSize, value);
            _store.Current.IndentSize = value;
            if (!_store.Save())
                Status = "Settings could not be saved.";
        }
    }

    public ICommand FormatCommand { get; }
    public ICommand MinifyCommand { get; }
    public ICommand ValidateCommand { get; }
    public ICommand ConvertCommand { get; }

    private void Validate()
    {
        WriteResult = false;
        var result = FormatterService.Validate(SourceText, SourceFormat);
        Status = StatusText.From(result, "Valid.");
    }

    private void Run(CoreResult<string> result, string success, bool writeResult)
    {
        if (!result.Ok)
        {
            WriteResult = false;
            Status = StatusText.From(result, success);
            return;
        }
        ResultText = result.Value!;
        WriteResult = writeResult;
        Status = success;
    }

    private void OnError(Exception ex)
    {
        WriteResult = false;
        Status = ex.Message;
    }
}
```

The `IndentSize` setter calls `Set` after assigning `_indentSize`, so change notification never sees a difference. Set the field through `Set` only:

```csharp
public int IndentSize
{
    get => _indentSize;
    set
    {
        if (value is not (2 or 4) || !Set(ref _indentSize, value))
            return;
        _store.Current.IndentSize = value;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }
}
```

- [ ] **Step 3: Write the formatter view**

Write `src/Toolkit.App/Tools/Formatter/JsonHighlighting.xshd`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<SyntaxDefinition name="JSON" xmlns="http://icsharpcode.net/sharpdevelop/syntaxdefinition/2008">
  <Color name="String" foreground="DarkGreen" />
  <Color name="Number" foreground="DarkBlue" />
  <Color name="Keyword" foreground="Blue" fontWeight="bold" />
  <RuleSet>
    <Span color="String">
      <Begin>"</Begin>
      <End>"</End>
    </Span>
    <Keywords color="Keyword">
      <Word>true</Word>
      <Word>false</Word>
      <Word>null</Word>
    </Keywords>
    <Rule color="Number">\b\d+(\.\d+)?([eE][+-]?\d+)?\b</Rule>
  </RuleSet>
</SyntaxDefinition>
```

In `Toolkit.App.csproj`, include the file as a resource:

```xml
<ItemGroup>
  <Resource Include="Tools\Formatter\JsonHighlighting.xshd" />
</ItemGroup>
```

Write `src/Toolkit.App/Tools/Formatter/FormatterView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Formatter.FormatterView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:avalon="http://icsharpcode.net/sharpdevelop/avalonedit">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="Source" VerticalAlignment="Center" />
      <ComboBox Width="90" Margin="8,0,12,0" ItemsSource="{Binding Formats}" SelectedItem="{Binding SourceFormat}" SelectionChanged="Format_Changed" />
      <TextBlock Text="Target" VerticalAlignment="Center" />
      <ComboBox Width="90" Margin="8,0,12,0" ItemsSource="{Binding Formats}" SelectedItem="{Binding TargetFormat}" />
      <TextBlock Text="Indent" VerticalAlignment="Center" />
      <ComboBox Width="50" Margin="8,0,12,0" ItemsSource="{Binding IndentChoices}" SelectedItem="{Binding IndentSize}" />
      <Button Content="Format" Command="{Binding FormatCommand}" Click="Action_Click" Margin="0,0,8,0" />
      <Button Content="Minify" Command="{Binding MinifyCommand}" Click="Action_Click" Margin="0,0,8,0" />
      <Button Content="Validate" Command="{Binding ValidateCommand}" Click="Action_Click" Margin="0,0,8,0" />
      <Button Content="Convert" Command="{Binding ConvertCommand}" Click="Action_Click" />
    </StackPanel>
    <Grid>
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="*" />
        <ColumnDefinition Width="12" />
        <ColumnDefinition Width="*" />
      </Grid.ColumnDefinitions>
      <avalon:TextEditor x:Name="SourceEditor" ShowLineNumbers="True" FontFamily="Consolas" FontSize="14" />
      <avalon:TextEditor x:Name="ResultEditor" Grid.Column="2" ShowLineNumbers="True" FontFamily="Consolas" FontSize="14" IsReadOnly="True" />
    </Grid>
  </DockPanel>
</UserControl>
```

Write `src/Toolkit.App/Tools/Formatter/FormatterView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using Toolkit.Core;

namespace Toolkit.App.Tools.Formatter;

public partial class FormatterView : UserControl
{
    private readonly FormatterViewModel _model;

    public FormatterView(FormatterViewModel model)
    {
        InitializeComponent();
        _model = model;
        DataContext = model;
        ApplyHighlighting();
    }

    private void Action_Click(object sender, RoutedEventArgs e)
    {
        _model.SourceText = SourceEditor.Text;
        if (_model.WriteResult)
            ResultEditor.Text = _model.ResultText;
    }

    private void Format_Changed(object sender, SelectionChangedEventArgs e) => ApplyHighlighting();

    private void ApplyHighlighting()
    {
        if (SourceEditor is null)
            return;
        SourceEditor.SyntaxHighlighting = _model.SourceFormat switch
        {
            DocumentFormat.Xml => HighlightingManager.Instance.GetDefinition("XML"),
            DocumentFormat.Json => LoadJsonHighlighting(),
            _ => LoadJsonHighlighting()
        };
    }

    private static IHighlightingDefinition LoadJsonHighlighting()
    {
        var uri = new Uri("pack://application:,,,/Tools/Formatter/JsonHighlighting.xshd");
        var stream = Application.GetResourceStream(uri)!.Stream;
        using var reader = XmlReader.Create(stream);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}
```

Button `Click` runs after `Command`, so `WriteResult` is already set. That order is what this view relies on.

Write `src/Toolkit.App/Tools/Formatter/FormatterToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Formatter;

public sealed class FormatterToolModule : IToolModule
{
    public string Id => "formatter";
    public string Title => "Formatter";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new FormatterView(new FormatterViewModel(settings, store));
}
```

In `MainWindow` constructor, the module list becomes:

```csharp
_modules =
[
    new HashToolModule(),
    new FormatterToolModule()
];
```

Add `using Toolkit.App.Tools.Formatter;`.

- [ ] **Step 4: Build, test, and open the formatter**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS.

Run: `dotnet run --project src/Toolkit.App`

Expected: sidebar shows Hash & Encoding and Formatter. In Formatter, source `{"b":1}`, Format, and the result pane shows indented JSON. Validate of `{` shows an error and leaves the result pane unchanged.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.App
git commit -m "feat: add the JSON XML YAML formatter view"
```

---

### Task 11: Subnet view

**Files:**
- Create: `src/Toolkit.App/Tools/Subnet/SubnetToolModule.cs`
- Create: `src/Toolkit.App/Tools/Subnet/SubnetViewModel.cs`
- Create: `src/Toolkit.App/Tools/Subnet/SubnetView.xaml`
- Create: `src/Toolkit.App/Tools/Subnet/SubnetView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`
- Test: `dotnet test` and a manual calculation of `192.168.1.10/24`.

**Interfaces:**
- Consumes: `SubnetService.CalculateCidr`, `CalculateMask`, `Split`, `SubnetInfo`, `SubnetSummary`, `ISettingsStore`.
- Produces: the Subnet Calculator sidebar item. A successful calculation stores `lastCidr` as `address/prefix`.

- [ ] **Step 1: Write the subnet view model**

Write `src/Toolkit.App/Tools/Subnet/SubnetViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Subnet;

public sealed class SubnetViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private string _cidr;
    private string _mask = "";
    private string _targetPrefix = "";
    private SubnetInfo? _current;

    public SubnetViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _cidr = settings.LastCidr;
        Splits = new ObservableCollection<SubnetSummary>();
        CalculateCommand = new RelayCommand(Calculate, OnError);
        SplitCommand = new RelayCommand(Split, OnError);
    }

    public string Cidr { get => _cidr; set => Set(ref _cidr, value); }
    public string Mask { get => _mask; set => Set(ref _mask, value); }
    public string TargetPrefix { get => _targetPrefix; set => Set(ref _targetPrefix, value); }
    public string PrefixLength { get; private set; } = "";
    public string SubnetMask { get; private set; } = "";
    public string WildcardMask { get; private set; } = "";
    public string NetworkAddress { get; private set; } = "";
    public string BroadcastAddress { get; private set; } = "";
    public string FirstHost { get; private set; } = "";
    public string LastHost { get; private set; } = "";
    public string UsableHostCount { get; private set; } = "";
    public string AddressBinary { get; private set; } = "";
    public string MaskBinary { get; private set; } = "";
    public ObservableCollection<SubnetSummary> Splits { get; }
    public ICommand CalculateCommand { get; }
    public ICommand SplitCommand { get; }

    private void Calculate()
    {
        CoreResult<SubnetInfo> result;
        if (string.IsNullOrWhiteSpace(Cidr))
            result = CoreResult<SubnetInfo>.Fail("Enter an IPv4 address and prefix or mask.");
        else if (Cidr.Contains('/'))
            result = SubnetService.CalculateCidr(Cidr);
        else
            result = SubnetService.CalculateMask(Cidr, Mask);

        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        var saved = result.Value!.Address + "/" + result.Value.PrefixLength;
        Cidr = saved;
        _store.Current.LastCidr = saved;
        Status = _store.Save() ? "Calculated." : "Settings could not be saved.";
    }

    private void Split()
    {
        if (_current is null)
        {
            Status = "Enter an IPv4 address and prefix or mask.";
            return;
        }
        if (!int.TryParse(TargetPrefix, out var prefix))
        {
            Status = $"Choose a prefix more specific than /{_current.PrefixLength}.";
            return;
        }
        var result = SubnetService.Split(_current, prefix);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }
        Splits.Clear();
        foreach (var row in result.Value!)
            Splits.Add(row);
        Status = $"Split into {result.Value!.Count} networks.";
    }

    private void Show(SubnetInfo info)
    {
        _current = info;
        PrefixLength = info.PrefixLength.ToString();
        SubnetMask = info.SubnetMask;
        WildcardMask = info.WildcardMask;
        NetworkAddress = info.NetworkAddress;
        BroadcastAddress = info.BroadcastAddress;
        FirstHost = info.FirstHost;
        LastHost = info.LastHost;
        UsableHostCount = info.UsableHostCount.ToString();
        AddressBinary = info.AddressBinary;
        MaskBinary = info.MaskBinary;
        foreach (var property in new[]
        {
            nameof(PrefixLength), nameof(SubnetMask), nameof(WildcardMask), nameof(NetworkAddress),
            nameof(BroadcastAddress), nameof(FirstHost), nameof(LastHost), nameof(UsableHostCount),
            nameof(AddressBinary), nameof(MaskBinary)
        })
        {
            SetPlaceholder(property);
        }
    }

    private void SetPlaceholder(string propertyName) =>
        OnProperty(propertyName);

    private void OnProperty(string propertyName) =>
        typeof(ViewModelBase).GetEvent(nameof(INotifyPropertyChanged.PropertyChanged));
}
```

That reflection stub does not raise notifications. Replace `Show` so each assignment uses a notifying setter. Give the result fields normal setters that call `Set`. Replace the result-field region and `Show` with:

```csharp
    private string _prefixLength = "";
    private string _subnetMask = "";
    private string _wildcardMask = "";
    private string _networkAddress = "";
    private string _broadcastAddress = "";
    private string _firstHost = "";
    private string _lastHost = "";
    private string _usableHostCount = "";
    private string _addressBinary = "";
    private string _maskBinary = "";

    public string PrefixLength { get => _prefixLength; private set => Set(ref _prefixLength, value); }
    public string SubnetMask { get => _subnetMask; private set => Set(ref _subnetMask, value); }
    public string WildcardMask { get => _wildcardMask; private set => Set(ref _wildcardMask, value); }
    public string NetworkAddress { get => _networkAddress; private set => Set(ref _networkAddress, value); }
    public string BroadcastAddress { get => _broadcastAddress; private set => Set(ref _broadcastAddress, value); }
    public string FirstHost { get => _firstHost; private set => Set(ref _firstHost, value); }
    public string LastHost { get => _lastHost; private set => Set(ref _lastHost, value); }
    public string UsableHostCount { get => _usableHostCount; private set => Set(ref _usableHostCount, value); }
    public string AddressBinary { get => _addressBinary; private set => Set(ref _addressBinary, value); }
    public string MaskBinary { get => _maskBinary; private set => Set(ref _maskBinary, value); }

    private void Show(SubnetInfo info)
    {
        _current = info;
        PrefixLength = info.PrefixLength.ToString();
        SubnetMask = info.SubnetMask;
        WildcardMask = info.WildcardMask;
        NetworkAddress = info.NetworkAddress;
        BroadcastAddress = info.BroadcastAddress;
        FirstHost = info.FirstHost;
        LastHost = info.LastHost;
        UsableHostCount = info.UsableHostCount.ToString();
        AddressBinary = info.AddressBinary;
        MaskBinary = info.MaskBinary;
    }

    private void OnError(Exception ex) => Status = ex.Message;
```

Delete the `SetPlaceholder` and `OnProperty` methods. Add `using System.ComponentModel;` is unnecessary if those methods are gone.

- [ ] **Step 2: Write the subnet view and register it**

Write `src/Toolkit.App/Tools/Subnet/SubnetView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Subnet.SubnetView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="CIDR or address" VerticalAlignment="Center" />
      <TextBox Width="180" Margin="8,0,12,0" Text="{Binding Cidr, UpdateSourceTrigger=PropertyChanged}">
        <TextBox.InputBindings>
          <KeyBinding Key="Enter" Command="{Binding CalculateCommand}" />
        </TextBox.InputBindings>
      </TextBox>
      <TextBlock Text="Mask" VerticalAlignment="Center" />
      <TextBox Width="140" Margin="8,0,12,0" Text="{Binding Mask, UpdateSourceTrigger=PropertyChanged}">
        <TextBox.InputBindings>
          <KeyBinding Key="Enter" Command="{Binding CalculateCommand}" />
        </TextBox.InputBindings>
      </TextBox>
      <Button Content="Calculate" Command="{Binding CalculateCommand}" />
    </StackPanel>
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="Split to /" VerticalAlignment="Center" />
      <TextBox Width="50" Margin="8,0,8,0" Text="{Binding TargetPrefix, UpdateSourceTrigger=PropertyChanged}" />
      <Button Content="Split" Command="{Binding SplitCommand}" />
    </StackPanel>
    <Grid DockPanel.Dock="Top" Margin="0,0,0,8">
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="160" />
        <ColumnDefinition Width="*" />
      </Grid.ColumnDefinitions>
      <Grid.RowDefinitions>
        <RowDefinition Height="Auto" /><RowDefinition Height="Auto" /><RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" /><RowDefinition Height="Auto" /><RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" /><RowDefinition Height="Auto" /><RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
      </Grid.RowDefinitions>
      <TextBlock Text="Prefix" />
      <TextBox Grid.Column="1" IsReadOnly="True" Text="{Binding PrefixLength}" Margin="0,2" />
      <TextBlock Grid.Row="1" Text="Mask" />
      <TextBox Grid.Row="1" Grid.Column="1" IsReadOnly="True" Text="{Binding SubnetMask}" Margin="0,2" />
      <TextBlock Grid.Row="2" Text="Wildcard" />
      <TextBox Grid.Row="2" Grid.Column="1" IsReadOnly="True" Text="{Binding WildcardMask}" Margin="0,2" />
      <TextBlock Grid.Row="3" Text="Network" />
      <TextBox Grid.Row="3" Grid.Column="1" IsReadOnly="True" Text="{Binding NetworkAddress}" Margin="0,2" />
      <TextBlock Grid.Row="4" Text="Broadcast" />
      <TextBox Grid.Row="4" Grid.Column="1" IsReadOnly="True" Text="{Binding BroadcastAddress}" Margin="0,2" />
      <TextBlock Grid.Row="5" Text="First host" />
      <TextBox Grid.Row="5" Grid.Column="1" IsReadOnly="True" Text="{Binding FirstHost}" Margin="0,2" />
      <TextBlock Grid.Row="6" Text="Last host" />
      <TextBox Grid.Row="6" Grid.Column="1" IsReadOnly="True" Text="{Binding LastHost}" Margin="0,2" />
      <TextBlock Grid.Row="7" Text="Usable hosts" />
      <TextBox Grid.Row="7" Grid.Column="1" IsReadOnly="True" Text="{Binding UsableHostCount}" Margin="0,2" />
      <TextBlock Grid.Row="8" Text="Address binary" />
      <TextBox Grid.Row="8" Grid.Column="1" IsReadOnly="True" Text="{Binding AddressBinary}" Margin="0,2" />
      <TextBlock Grid.Row="9" Text="Mask binary" />
      <TextBox Grid.Row="9" Grid.Column="1" IsReadOnly="True" Text="{Binding MaskBinary}" Margin="0,2" />
    </Grid>
    <ListBox ItemsSource="{Binding Splits}">
      <ListBox.ItemTemplate>
        <DataTemplate>
          <TextBlock>
            <Run Text="{Binding NetworkAddress}" />
            <Run Text="/" />
            <Run Text="{Binding PrefixLength}" />
            <Run Text="  " />
            <Run Text="{Binding FirstHost}" />
            <Run Text=" - " />
            <Run Text="{Binding LastHost}" />
            <Run Text="  usable " />
            <Run Text="{Binding UsableHostCount}" />
          </TextBlock>
        </DataTemplate>
      </ListBox.ItemTemplate>
    </ListBox>
  </DockPanel>
</UserControl>
```

The grid declares 10 rows and uses row 9. Change `Grid.RowDefinitions` to ten `Auto` rows.

Write `src/Toolkit.App/Tools/Subnet/SubnetView.xaml.cs`:

```csharp
using System.Windows.Controls;

namespace Toolkit.App.Tools.Subnet;

public partial class SubnetView : UserControl
{
    public SubnetView(SubnetViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
```

Write `src/Toolkit.App/Tools/Subnet/SubnetToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Subnet;

public sealed class SubnetToolModule : IToolModule
{
    public string Id => "subnet";
    public string Title => "Subnet Calculator";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new SubnetView(new SubnetViewModel(settings, store));
}
```

In `MainWindow`, the module list becomes:

```csharp
_modules =
[
    new HashToolModule(),
    new FormatterToolModule(),
    new SubnetToolModule()
];
```

Add `using Toolkit.App.Tools.Subnet;`.

- [ ] **Step 3: Build, test, and calculate a subnet**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS.

Run: `dotnet run --project src/Toolkit.App`

Expected: three sidebar items. Subnet Calculator for `192.168.1.10/24` shows network `192.168.1.0`, broadcast `192.168.1.255`, usable `254`. Split to `26` shows four rows. Close the app, launch again, and the subnet tool stays selected with `192.168.1.10/24` in the CIDR box.

- [ ] **Step 4: Commit**

```powershell
git add src/Toolkit.App
git commit -m "feat: add the subnet calculator view"
```

---

### Task 12: Publish and manual check

**Files:**
- Modify: none, unless a check fails.
- Test: `dotnet test` and the published `Toolkit.exe`.

**Interfaces:**
- Consumes: the finished app.
- Produces: `src/Toolkit.App/bin/Release/net10.0-windows/win-x64/publish/Toolkit.exe` and `toolkit-settings.json` beside it after the first run.

- [ ] **Step 1: Run the full test suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS. No skipped tests.

- [ ] **Step 2: Publish the single-file executable**

Run:

```powershell
dotnet publish src/Toolkit.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Expected: `Toolkit.exe` exists under `src/Toolkit.App/bin/Release/net10.0-windows/win-x64/publish`.

- [ ] **Step 3: Manual check**

Launch that `Toolkit.exe` directly, not through `dotnet run`.

- First launch, with no `toolkit-settings.json` in the publish folder, shows Hash & Encoding and the three sidebar titles.
- Hash text `abc`. SHA-256 is `ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad`. Status is `Hashed with 5 algorithms.`
- Encode `a b/c` as Base64, then decode the output back to `a b/c`.
- New GUID shows a lowercase GUID. It does not need to appear in the history list.
- Formatter: convert the person/tags JSON fixture to XML. The result contains `<person id="1">Ada</person>` and `<item>a</item>`. Convert that XML back to JSON and the person id and tags remain.
- Validate `{` in JSON. Status includes a line number. The result pane does not change.
- Subnet: `192.168.1.10/24` shows usable `254` and wildcard `0.0.0.255`. Split to `25` shows two networks.
- Switch to Subnet Calculator, close, launch the same exe, and Subnet Calculator is selected with the CIDR restored.
- `toolkit-settings.json` is in the publish folder beside `Toolkit.exe`.
- Replace that file's contents with `{`, launch again, and the status line reads `Settings file was unreadable and was reset.` A `toolkit-settings.json.bak` file is beside the exe.

- [ ] **Step 4: Commit any fixes**

If the check required code changes, commit them:

```powershell
git add src tests
git commit -m "fix: correct publish and manual-check failures"
```

If the check passed with no code changes, do not create an empty commit.

---

## Spec coverage

- Shell, module order, startup tool, create-view failure, and window minimum size: Task 9 and Task 11.
- Settings path, missing file, corrupt file, bak, save failure, indent, last CIDR, and history limits: Tasks 2, 9, 10, 11, and 12.
- Hash text, file stream, five digests, empty and unreadable files: Task 3 and Task 9.
- Base64, URL, hex, GUID, and copy status: Task 4 and Task 9.
- JSON, YAML, and XML formatter behavior and the person/tags fixture: Tasks 6, 7, 8, and 10.
- IPv4 subnet fields, `/31`, `/32`, split cap, and wider-prefix failure: Task 5 and Task 11.
- Publish command and manual check: Task 12.
