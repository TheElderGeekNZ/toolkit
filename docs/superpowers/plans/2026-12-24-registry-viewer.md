# Registry Viewer Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a read-only sidebar tool that browses `HKEY_CURRENT_USER` and `HKEY_LOCAL_MACHINE`, shows the values of the open key, and searches that key.

**Architecture:** `RegistryService` in `Toolkit.Core` owns path parsing, value text, and search. `WindowsRegistrySource` in `Toolkit.App` is the only type that opens the live registry. The view remembers the last opened path in settings.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `Microsoft.Win32`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns path parsing, search, and value text. `Toolkit.App` owns the view and the live registry reads.
- There is no new package. The assembly version stays `0.1.0`.
- Tests parse paths, format values, and filter rows. They never open the live registry, and they never call `WindowsRegistrySource`.
- The viewer opens only `HKEY_CURRENT_USER` and `HKEY_LOCAL_MACHINE`. Other hives are rejected.
- A path may use the full hive name or `HKCU` / `HKLM`. Hive names match ignoring case. The stored and displayed path uses the full hive name.
- Search looks only at the open key. It matches immediate child key names, value names, and readable value text. It does not walk into child keys. Binary data is not searched. A binary value can still match by name.
- Search ignores case. An empty query shows every child name and every value of the open key.
- Every value type is shown. Binary data is hex. `REG_EXPAND_SZ` shows the stored text and the expanded text. Other types leave the expanded text empty.
- Expandable strings are read with `RegistryValueOptions.DoNotExpandEnvironmentNames`, then expanded separately for display.
- A denied key stays in the tree. Opening it shows an access error and leaves the previous key open.
- Settings remember the last successfully opened path only.
- Editing, favorites, export, remote registry, and searching below the open key are out of scope.
- Sidebar entry `registry` / Registry Viewer, after Window Layout Manager.
- Go with a trimmed empty path shows `A registry path is required.`
- Go with an unsupported hive shows `That registry hive is not supported.`
- A missing key shows `That registry key was not found.` The previous key stays open.
- A denied key shows `Access to that registry key was denied.` The previous key stays open.
- Any other read failure shows `The registry key could not be read.` The previous key stays open.
- A failed settings save shows `Settings could not be saved.`
- Work on branch `cursor/registry-viewer-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not commit `toolkit-settings.json`.
- Do not change any registry value.

## File structure

- Create: `src/Toolkit.Core/RegistryPath.cs`
- Create: `src/Toolkit.Core/RegistryValueRow.cs`
- Create: `src/Toolkit.Core/RegistryKeyContents.cs`
- Create: `src/Toolkit.Core/RegistryMatch.cs`
- Create: `src/Toolkit.Core/RegistryService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `LastRegistryPath`
- Create: `tests/Toolkit.Core.Tests/RegistryServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Registry/IRegistrySource.cs`
- Create: `src/Toolkit.App/Tools/Registry/WindowsRegistrySource.cs`
- Create: `src/Toolkit.App/Tools/Registry/RegistryNode.cs`
- Create: `src/Toolkit.App/Tools/Registry/RegistryToolModule.cs`
- Create: `src/Toolkit.App/Tools/Registry/RegistryViewModel.cs`
- Create: `src/Toolkit.App/Tools/Registry/RegistryView.xaml`
- Create: `src/Toolkit.App/Tools/Registry/RegistryView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Window Layout Manager

The WPF folder is `Tools/Registry` and the namespace is `Toolkit.App.Tools.Registry`. That namespace does not shadow `Microsoft.Win32`.

---

### Task 1: RegistryService and LastRegistryPath

**Files:**
- Create: `src/Toolkit.Core/RegistryPath.cs`
- Create: `src/Toolkit.Core/RegistryValueRow.cs`
- Create: `src/Toolkit.Core/RegistryKeyContents.cs`
- Create: `src/Toolkit.Core/RegistryMatch.cs`
- Create: `src/Toolkit.Core/RegistryService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/RegistryServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `RegistryPath`, `RegistryValueRow`, `RegistryKeyContents`, `RegistryMatch`, `RegistryService.ParsePath`, `RegistryService.FormatValue`, `RegistryService.Search`, `SettingsDocument.LastRegistryPath`

- [ ] **Step 1: Write the failing tests**

Add this fact to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`, after `Window_layouts_round_trip_and_null_loads_empty`:

```csharp
[Fact]
public void Last_registry_path_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastRegistryPath = @"HKEY_CURRENT_USER\Environment" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastRegistryPath":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal(@"HKEY_CURRENT_USER\Environment", loaded.Value!.LastRegistryPath);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastRegistryPath);
}
```

Create `tests/Toolkit.Core.Tests/RegistryServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class RegistryServiceTests
{
    [Fact]
    public void Parse_path_accepts_short_and_full_hives_and_rejects_others()
    {
        var shortUser = RegistryService.ParsePath(@"  hkcu\Environment  ");
        var fullMachine = RegistryService.ParsePath(@"HKEY_LOCAL_MACHINE\SOFTWARE");
        var hiveOnly = RegistryService.ParsePath("HKEY_CURRENT_USER");
        var empty = RegistryService.ParsePath("   ");
        var other = RegistryService.ParsePath(@"HKEY_CLASSES_ROOT\txtfile");

        Assert.True(shortUser.Ok);
        Assert.Equal("HKEY_CURRENT_USER", shortUser.Value!.Hive);
        Assert.Equal("Environment", shortUser.Value.SubKey);
        Assert.Equal(@"HKEY_CURRENT_USER\Environment", shortUser.Value.FullPath);
        Assert.True(fullMachine.Ok);
        Assert.Equal(@"HKEY_LOCAL_MACHINE\SOFTWARE", fullMachine.Value!.FullPath);
        Assert.True(hiveOnly.Ok);
        Assert.Equal("HKEY_CURRENT_USER", hiveOnly.Value!.FullPath);
        Assert.Equal("", hiveOnly.Value.SubKey);
        Assert.False(empty.Ok);
        Assert.Equal("A registry path is required.", empty.Error);
        Assert.False(other.Ok);
        Assert.Equal("That registry hive is not supported.", other.Error);
    }

    [Fact]
    public void Format_value_covers_common_kinds_and_the_default_name()
    {
        var text = RegistryService.FormatValue("", "REG_SZ", "hello", null);
        var expand = RegistryService.FormatValue("TEMP", "REG_EXPAND_SZ", @"%TEMP%", @"C:\Temp");
        var multi = RegistryService.FormatValue("List", "REG_MULTI_SZ", new[] { "a", "b" }, null);
        var dword = RegistryService.FormatValue("Flags", "REG_DWORD", -1, null);
        var qword = RegistryService.FormatValue("Big", "REG_QWORD", -1L, null);
        var binary = RegistryService.FormatValue("Blob", "REG_BINARY", new byte[] { 0x0A, 0xFF }, null);

        Assert.Equal("(Default)", text.Name);
        Assert.Equal("REG_SZ", text.Kind);
        Assert.Equal("hello", text.Data);
        Assert.Equal("", text.Expanded);
        Assert.Equal(@"%TEMP%", expand.Data);
        Assert.Equal(@"C:\Temp", expand.Expanded);
        Assert.Equal("a b", multi.Data);
        Assert.Equal("4294967295", dword.Data);
        Assert.Equal("18446744073709551615", qword.Data);
        Assert.Equal("0A FF", binary.Data);
        Assert.Equal("", binary.Expanded);
    }

    [Fact]
    public void Search_matches_names_and_readable_text_and_skips_binary_data()
    {
        var contents = new RegistryKeyContents(
            @"HKEY_CURRENT_USER\Software\Demo",
            ["Alpha", "Beta"],
            [
                RegistryService.FormatValue("Path", "REG_SZ", @"C:\Tools", null),
                RegistryService.FormatValue("Blob", "REG_BINARY", new byte[] { 0x41, 0x42 }, null),
                RegistryService.FormatValue("TEMP", "REG_EXPAND_SZ", @"%TEMP%", @"C:\Temp")
            ]);

        var all = RegistryService.Search(contents, "");
        var child = RegistryService.Search(contents, "alp");
        var valueName = RegistryService.Search(contents, "path");
        var text = RegistryService.Search(contents, "tools");
        var expanded = RegistryService.Search(contents, @"c:\temp");
        var binaryName = RegistryService.Search(contents, "blob");
        var binaryData = RegistryService.Search(contents, "41 42");
        var spaces = RegistryService.Search(contents, " ");

        Assert.Equal(5, all.Count);
        Assert.Equal("Key", all[0].Kind);
        Assert.Equal("Alpha", all[0].Name);
        Assert.Equal("REG_SZ", all[2].Kind);
        Assert.Single(child);
        Assert.Equal("Alpha", child[0].Name);
        Assert.Single(valueName);
        Assert.Equal("Path", valueName[0].Name);
        Assert.Single(text);
        Assert.Equal(@"C:\Tools", text[0].Detail);
        Assert.Single(expanded);
        Assert.Equal(@"%TEMP% C:\Temp", expanded[0].Detail);
        Assert.Single(binaryName);
        Assert.Equal("Blob", binaryName[0].Name);
        Assert.Empty(binaryData);
        Assert.Empty(spaces);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test`

Expected: FAIL because `RegistryService` and `LastRegistryPath` do not exist.

- [ ] **Step 3: Write the implementation**

Create `src/Toolkit.Core/RegistryPath.cs`:

```csharp
namespace Toolkit.Core;

public sealed record RegistryPath(string Hive, string SubKey)
{
    public string FullPath => SubKey.Length == 0 ? Hive : Hive + "\\" + SubKey;
}
```

Create `src/Toolkit.Core/RegistryValueRow.cs`:

```csharp
namespace Toolkit.Core;

public sealed record RegistryValueRow(
    string Name,
    string Kind,
    string Data,
    string Expanded);
```

Create `src/Toolkit.Core/RegistryKeyContents.cs`:

```csharp
namespace Toolkit.Core;

public sealed record RegistryKeyContents(
    string Path,
    IReadOnlyList<string> ChildNames,
    IReadOnlyList<RegistryValueRow> Values);
```

Create `src/Toolkit.Core/RegistryMatch.cs`:

```csharp
namespace Toolkit.Core;

public sealed record RegistryMatch(
    string Kind,
    string Name,
    string Detail);
```

Create `src/Toolkit.Core/RegistryService.cs`:

```csharp
namespace Toolkit.Core;

public static class RegistryService
{
    public static CoreResult<RegistryPath> ParsePath(string path)
    {
        var trimmed = path.Trim();
        if (trimmed.Length == 0)
            return CoreResult<RegistryPath>.Fail("A registry path is required.");

        var slash = trimmed.IndexOf('\\');
        var hiveText = slash < 0 ? trimmed : trimmed[..slash];
        var subKey = slash < 0 ? "" : trimmed[(slash + 1)..].Trim('\\');
        var hive = CanonicalHive(hiveText);
        if (hive is null)
            return CoreResult<RegistryPath>.Fail("That registry hive is not supported.");
        return CoreResult<RegistryPath>.Success(new RegistryPath(hive, subKey));
    }

    public static RegistryValueRow FormatValue(string name, string kind, object? value, string? expanded)
    {
        var display = name.Length == 0 ? "(Default)" : name;
        var data = FormatData(kind, value);
        var expandedText = kind == "REG_EXPAND_SZ" ? expanded ?? "" : "";
        return new RegistryValueRow(display, kind, data, expandedText);
    }

    public static IReadOnlyList<RegistryMatch> Search(RegistryKeyContents contents, string query)
    {
        var matches = new List<RegistryMatch>();
        foreach (var child in contents.ChildNames)
        {
            if (query.Length == 0 || Contains(child, query))
                matches.Add(new RegistryMatch("Key", child, ""));
        }

        foreach (var value in contents.Values)
        {
            if (query.Length == 0 || ValueMatches(value, query))
            {
                var detail = value.Expanded.Length == 0 ? value.Data : value.Data + " " + value.Expanded;
                matches.Add(new RegistryMatch(value.Kind, value.Name, detail));
            }
        }

        return matches;
    }

    private static string? CanonicalHive(string hive)
    {
        if (hive.Equals("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase) ||
            hive.Equals("HKCU", StringComparison.OrdinalIgnoreCase))
            return "HKEY_CURRENT_USER";
        if (hive.Equals("HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase) ||
            hive.Equals("HKLM", StringComparison.OrdinalIgnoreCase))
            return "HKEY_LOCAL_MACHINE";
        return null;
    }

    private static string FormatData(string kind, object? value)
    {
        if (value is null)
            return "";
        if (kind == "REG_SZ" || kind == "REG_EXPAND_SZ")
            return value as string ?? "";
        if (kind == "REG_MULTI_SZ")
            return value is string[] parts ? string.Join(" ", parts) : "";
        if (kind == "REG_DWORD" && value is int dword)
            return unchecked((uint)dword).ToString();
        if (kind == "REG_QWORD" && value is long qword)
            return unchecked((ulong)qword).ToString();
        if (value is byte[] bytes)
            return ToHex(bytes);
        return value.ToString() ?? "";
    }

    private static string ToHex(byte[] bytes)
    {
        if (bytes.Length == 0)
            return "";
        var parts = new string[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
            parts[i] = bytes[i].ToString("X2");
        return string.Join(" ", parts);
    }

    private static bool ValueMatches(RegistryValueRow value, string query)
    {
        if (Contains(value.Name, query))
            return true;
        if (IsHexKind(value))
            return value.Expanded.Length > 0 && Contains(value.Expanded, query);
        return Contains(value.Data, query) || (value.Expanded.Length > 0 && Contains(value.Expanded, query));
    }

    private static bool IsHexKind(RegistryValueRow value) =>
        value.Kind == "REG_BINARY" ||
        (value.Kind is not ("REG_SZ" or "REG_EXPAND_SZ" or "REG_MULTI_SZ" or "REG_DWORD" or "REG_QWORD") &&
         value.Data.Length > 0);

    private static bool Contains(string text, string query) =>
        text.Contains(query, StringComparison.OrdinalIgnoreCase);
}
```

`REG_DWORD` and `REG_QWORD` format only when the boxed value is `int` or `long`. Any other boxed number falls through to `ToString`.

In `src/Toolkit.Core/SettingsDocument.cs`, add this property after `LastConnectionFilter`:

```csharp
public string LastRegistryPath { get; set; } = "";
```

In `FromJson`, after `document.LastConnectionFilter ??= "";`, add:

```csharp
document.LastRegistryPath ??= "";
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test`

Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/Toolkit.Core/RegistryPath.cs src/Toolkit.Core/RegistryValueRow.cs src/Toolkit.Core/RegistryKeyContents.cs src/Toolkit.Core/RegistryMatch.cs src/Toolkit.Core/RegistryService.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/RegistryServiceTests.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: add registry path parsing, value text, and search"
```

Set the author environment variables from Global Constraints on that commit.

---

### Task 2: Registry source and viewer

**Files:**
- Create: `src/Toolkit.App/Tools/Registry/IRegistrySource.cs`
- Create: `src/Toolkit.App/Tools/Registry/WindowsRegistrySource.cs`
- Create: `src/Toolkit.App/Tools/Registry/RegistryNode.cs`
- Create: `src/Toolkit.App/Tools/Registry/RegistryViewModel.cs`
- Create: `src/Toolkit.App/Tools/Registry/RegistryView.xaml`
- Create: `src/Toolkit.App/Tools/Registry/RegistryView.xaml.cs`
- Create: `src/Toolkit.App/Tools/Registry/RegistryToolModule.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `RegistryPath`, `RegistryValueRow`, `RegistryKeyContents`, `RegistryMatch`, `RegistryService`, `SettingsDocument.LastRegistryPath`, `ISettingsStore`, `ViewModelBase`, `RelayCommand`
- Produces: sidebar tool `registry` / Registry Viewer

- [ ] **Step 1: Write the registry source**

Create `src/Toolkit.App/Tools/Registry/IRegistrySource.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.Registry;

public interface IRegistrySource
{
    CoreResult<IReadOnlyList<string>> ListChildren(string path);
    CoreResult<RegistryKeyContents> Read(string path);
}
```

Create `src/Toolkit.App/Tools/Registry/WindowsRegistrySource.cs`. Do not dispose `Registry.CurrentUser` or `Registry.LocalMachine`. Dispose only a subkey that `OpenSubKey` returned.

```csharp
using System.Security;
using Microsoft.Win32;
using Toolkit.Core;

namespace Toolkit.App.Tools.Registry;

public sealed class WindowsRegistrySource : IRegistrySource
{
    public CoreResult<IReadOnlyList<string>> ListChildren(string path)
    {
        var opened = Open(path);
        if (!opened.Ok)
            return CoreResult<IReadOnlyList<string>>.Fail(opened.Error!);
        var key = opened.Value.Key;
        try
        {
            var names = key.GetSubKeyNames();
            Array.Sort(names, StringComparer.OrdinalIgnoreCase);
            return CoreResult<IReadOnlyList<string>>.Success(names);
        }
        catch (SecurityException)
        {
            return CoreResult<IReadOnlyList<string>>.Fail("Access to that registry key was denied.");
        }
        catch (UnauthorizedAccessException)
        {
            return CoreResult<IReadOnlyList<string>>.Fail("Access to that registry key was denied.");
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<string>>.Fail("The registry key could not be read.");
        }
        finally
        {
            if (opened.Value.Owned)
                key.Dispose();
        }
    }

    public CoreResult<RegistryKeyContents> Read(string path)
    {
        var parsed = RegistryService.ParsePath(path);
        if (!parsed.Ok)
            return CoreResult<RegistryKeyContents>.Fail(parsed.Error!);
        var opened = Open(parsed.Value!.FullPath);
        if (!opened.Ok)
            return CoreResult<RegistryKeyContents>.Fail(opened.Error!);
        var key = opened.Value.Key;
        try
        {
            var children = key.GetSubKeyNames();
            Array.Sort(children, StringComparer.OrdinalIgnoreCase);
            var values = new List<RegistryValueRow>();
            foreach (var name in key.GetValueNames())
            {
                try
                {
                    var kind = KindName(key.GetValueKind(name));
                    object? value;
                    string? expanded = null;
                    if (kind == "REG_EXPAND_SZ")
                    {
                        value = key.GetValue(name, "", RegistryValueOptions.DoNotExpandEnvironmentNames);
                        var stored = value as string ?? "";
                        expanded = Environment.ExpandEnvironmentVariables(stored);
                    }
                    else
                    {
                        value = key.GetValue(name);
                    }

                    values.Add(RegistryService.FormatValue(name, kind, value, expanded));
                }
                catch (Exception)
                {
                }
            }

            values.Sort(CompareValues);
            return CoreResult<RegistryKeyContents>.Success(
                new RegistryKeyContents(parsed.Value.FullPath, children, values));
        }
        catch (SecurityException)
        {
            return CoreResult<RegistryKeyContents>.Fail("Access to that registry key was denied.");
        }
        catch (UnauthorizedAccessException)
        {
            return CoreResult<RegistryKeyContents>.Fail("Access to that registry key was denied.");
        }
        catch (Exception)
        {
            return CoreResult<RegistryKeyContents>.Fail("The registry key could not be read.");
        }
        finally
        {
            if (opened.Value.Owned)
                key.Dispose();
        }
    }

    private static CoreResult<(RegistryKey Key, bool Owned)> Open(string path)
    {
        var parsed = RegistryService.ParsePath(path);
        if (!parsed.Ok)
            return CoreResult<(RegistryKey Key, bool Owned)>.Fail(parsed.Error!);
        try
        {
            var root = parsed.Value!.Hive == "HKEY_CURRENT_USER" ? Registry.CurrentUser : Registry.LocalMachine;
            if (parsed.Value.SubKey.Length == 0)
                return CoreResult<(RegistryKey Key, bool Owned)>.Success((root, false));
            var key = root.OpenSubKey(parsed.Value.SubKey, false);
            if (key is null)
                return CoreResult<(RegistryKey Key, bool Owned)>.Fail("That registry key was not found.");
            return CoreResult<(RegistryKey Key, bool Owned)>.Success((key, true));
        }
        catch (SecurityException)
        {
            return CoreResult<(RegistryKey Key, bool Owned)>.Fail("Access to that registry key was denied.");
        }
        catch (UnauthorizedAccessException)
        {
            return CoreResult<(RegistryKey Key, bool Owned)>.Fail("Access to that registry key was denied.");
        }
        catch (Exception)
        {
            return CoreResult<(RegistryKey Key, bool Owned)>.Fail("The registry key could not be read.");
        }
    }

    private static string KindName(RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.String => "REG_SZ",
        RegistryValueKind.ExpandString => "REG_EXPAND_SZ",
        RegistryValueKind.MultiString => "REG_MULTI_SZ",
        RegistryValueKind.DWord => "REG_DWORD",
        RegistryValueKind.QWord => "REG_QWORD",
        RegistryValueKind.Binary => "REG_BINARY",
        RegistryValueKind.None => "REG_NONE",
        _ => "REG_UNKNOWN"
    };

    private static int CompareValues(RegistryValueRow left, RegistryValueRow right)
    {
        if (left.Name == "(Default)" && right.Name != "(Default)")
            return -1;
        if (right.Name == "(Default)" && left.Name != "(Default)")
            return 1;
        return StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
    }
}
```

- [ ] **Step 2: Write the view, view model, and module**

Create `src/Toolkit.App/Tools/Registry/RegistryNode.cs`:

```csharp
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Toolkit.App.Tools.Registry;

public sealed class RegistryNode : INotifyPropertyChanged
{
    private bool _isExpanded;
    private bool _isSelected;

    public RegistryNode(string name, string path)
    {
        Name = name;
        Path = path;
        Children = [];
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; }
    public string Path { get; }
    public ObservableCollection<RegistryNode> Children { get; }
    public bool ChildrenLoaded { get; set; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => Set(ref _isExpanded, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }

    private void Set(ref bool field, bool value, [CallerMemberName] string? name = null)
    {
        if (field == value)
            return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
```

Create `src/Toolkit.App/Tools/Registry/RegistryViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Registry;

public sealed class RegistryViewModel : ViewModelBase
{
    private readonly SettingsDocument _settings;
    private readonly ISettingsStore _store;
    private readonly IRegistrySource _source;
    private RegistryKeyContents? _open;
    private string _path = "";
    private string _search = "";
    private RegistryMatch? _selectedMatch;
    private bool _opening;

    public RegistryViewModel(SettingsDocument settings, ISettingsStore store, IRegistrySource source)
    {
        _settings = settings;
        _store = store;
        _source = source;
        Roots =
        [
            new RegistryNode("HKEY_CURRENT_USER", "HKEY_CURRENT_USER"),
            new RegistryNode("HKEY_LOCAL_MACHINE", "HKEY_LOCAL_MACHINE")
        ];
        Matches = [];
        GoCommand = new RelayCommand(Go, OnError);
        RefreshCommand = new RelayCommand(Refresh, OnError);
        var start = settings.LastRegistryPath.Length == 0 ? "HKEY_CURRENT_USER" : settings.LastRegistryPath;
        if (!OpenPath(start, false) && start != "HKEY_CURRENT_USER")
            OpenPath("HKEY_CURRENT_USER", false);
    }

    public ObservableCollection<RegistryNode> Roots { get; }
    public ObservableCollection<RegistryMatch> Matches { get; }
    public string Path { get => _path; set => Set(ref _path, value); }
    public ICommand GoCommand { get; }
    public ICommand RefreshCommand { get; }

    public string Search
    {
        get => _search;
        set
        {
            if (Set(ref _search, value))
                ApplySearch();
        }
    }

    public RegistryMatch? SelectedMatch
    {
        get => _selectedMatch;
        set
        {
            if (!Set(ref _selectedMatch, value) || value is null || _opening)
                return;
            if (value.Kind == "Key" && _open is not null)
                OpenPath(_open.Path + "\\" + value.Name, true);
        }
    }

    public void SelectNode(RegistryNode node)
    {
        if (_open is not null && node.Path.Equals(_open.Path, StringComparison.OrdinalIgnoreCase))
            return;
        OpenPath(node.Path, true);
    }

    public void ExpandNode(RegistryNode node)
    {
        if (node.ChildrenLoaded)
            return;
        var listed = _source.ListChildren(node.Path);
        node.Children.Clear();
        node.ChildrenLoaded = true;
        if (!listed.Ok)
        {
            Status = listed.Error!;
            return;
        }

        foreach (var child in listed.Value!)
            node.Children.Add(new RegistryNode(child, node.Path + "\\" + child));
    }

    public void SavePath()
    {
        if (_open is null)
            return;
        _settings.LastRegistryPath = _open.Path;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void Go() => OpenPath(Path, true);

    private void Refresh()
    {
        if (_open is null)
            return;
        OpenPath(_open.Path, true);
    }

    private bool OpenPath(string path, bool save)
    {
        var parsed = RegistryService.ParsePath(path);
        if (!parsed.Ok)
        {
            Status = parsed.Error!;
            return false;
        }

        var read = _source.Read(parsed.Value!.FullPath);
        if (!read.Ok)
        {
            Status = read.Error!;
            return false;
        }

        _opening = true;
        _open = read.Value!;
        Path = _open.Path;
        ApplySearch();
        Reveal(_open.Path);
        Status = "";
        _opening = false;
        if (save)
            SavePath();
        return true;
    }

    private void ApplySearch()
    {
        Matches.Clear();
        if (_open is null)
            return;
        foreach (var match in RegistryService.Search(_open, Search))
            Matches.Add(match);
    }

    private void Reveal(string path)
    {
        var parts = path.Split('\\');
        RegistryNode? node = null;
        foreach (var root in Roots)
        {
            if (root.Name == parts[0])
            {
                node = root;
                break;
            }
        }

        if (node is null)
            return;
        var current = node.Path;
        node.IsExpanded = true;
        ExpandNode(node);
        for (var i = 1; i < parts.Length; i++)
        {
            current += "\\" + parts[i];
            RegistryNode? next = null;
            foreach (var child in node.Children)
            {
                if (child.Name.Equals(parts[i], StringComparison.OrdinalIgnoreCase))
                {
                    next = child;
                    break;
                }
            }

            if (next is null)
                return;
            node = next;
            node.IsExpanded = true;
            ExpandNode(node);
        }

        node.IsSelected = true;
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/Registry/RegistryView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Registry.RegistryView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             Unloaded="OnUnloaded">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <Grid>
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="280" />
        <ColumnDefinition Width="*" />
      </Grid.ColumnDefinitions>
      <TreeView ItemsSource="{Binding Roots}" SelectedItemChanged="OnSelectedItemChanged">
        <TreeView.ItemContainerStyle>
          <Style TargetType="TreeViewItem">
            <Setter Property="IsExpanded" Value="{Binding IsExpanded, Mode=TwoWay}" />
            <Setter Property="IsSelected" Value="{Binding IsSelected, Mode=TwoWay}" />
            <EventSetter Event="Expanded" Handler="OnExpanded" />
          </Style>
        </TreeView.ItemContainerStyle>
        <TreeView.ItemTemplate>
          <HierarchicalDataTemplate ItemsSource="{Binding Children}">
            <TextBlock Text="{Binding Name, Mode=OneWay}" />
          </HierarchicalDataTemplate>
        </TreeView.ItemTemplate>
      </TreeView>
      <DockPanel Grid.Column="1" Margin="12,0,0,0">
        <DockPanel DockPanel.Dock="Top" Margin="0,0,0,8">
          <Button DockPanel.Dock="Right" Content="Go" Command="{Binding GoCommand}" Margin="8,0,0,0" Padding="12,4" />
          <Button DockPanel.Dock="Right" Content="Refresh" Command="{Binding RefreshCommand}" Margin="8,0,0,0" Padding="12,4" />
          <TextBox Text="{Binding Path, UpdateSourceTrigger=PropertyChanged}" />
        </DockPanel>
        <TextBox DockPanel.Dock="Top" Margin="0,0,0,8" Text="{Binding Search, UpdateSourceTrigger=PropertyChanged}" />
        <ListBox ItemsSource="{Binding Matches}" SelectedItem="{Binding SelectedMatch}">
          <ListBox.ItemTemplate>
            <DataTemplate>
              <TextBlock>
                <Run Text="{Binding Kind, Mode=OneWay}" />
                <Run Text=" — " />
                <Run Text="{Binding Name, Mode=OneWay}" />
                <Run Text=" — " />
                <Run Text="{Binding Detail, Mode=OneWay}" />
              </TextBlock>
            </DataTemplate>
          </ListBox.ItemTemplate>
        </ListBox>
      </DockPanel>
    </Grid>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Registry/RegistryView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Registry;

public partial class RegistryView : UserControl
{
    private readonly RegistryViewModel _model;

    public RegistryView(RegistryViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void OnExpanded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TreeViewItem { DataContext: RegistryNode node })
            _model.ExpandNode(node);
    }

    private void OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is RegistryNode node)
            _model.SelectNode(node);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => _model.SavePath();
}
```

Create `src/Toolkit.App/Tools/Registry/RegistryToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Registry;

public sealed class RegistryToolModule : IToolModule
{
    public string Id => "registry";
    public string Title => "Registry Viewer";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new RegistryView(new RegistryViewModel(settings, store, new WindowsRegistrySource()));
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Registry;` and register `new RegistryToolModule()` after `new WindowLayoutToolModule()`.

- [ ] **Step 3: Build and test**

Run: `dotnet test`

Expected: PASS

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: success with 0 errors.

- [ ] **Step 4: Check the view by hand**

Run the app. Select Registry Viewer. Confirm both hives appear. Open `HKEY_CURRENT_USER\Environment`, confirm a known value is listed, and search for part of that name. Type `HKCU\Environment` in the path box, press Go, and confirm the same key opens. Open a missing path and confirm the previous key stays. Leave the tool, come back, and confirm the last key is restored. Do not change any registry value. Do not commit `toolkit-settings.json`.

- [ ] **Step 5: Commit**

```bash
git add src/Toolkit.App/Tools/Registry src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the registry viewer"
```

Set the author environment variables from Global Constraints on that commit.
