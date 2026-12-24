# Registry Viewer

Date: 2026-12-24
Status: Draft

## Purpose

Add one tool that browses `HKEY_CURRENT_USER` and `HKEY_LOCAL_MACHINE`, shows the values of the open key, and searches that key.

This is F010 from the backlog. The first version is read-only. It does not create, change, or delete keys or values, and it does not search a whole hive.

## Decisions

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

## Scope

In:

- Sidebar entry `registry` / Registry Viewer, after Window Layout Manager.
- A key tree for `HKEY_CURRENT_USER` and `HKEY_LOCAL_MACHINE`, a path box, Go, Refresh, a result list, and a search box.
- Read-only browsing of child keys and values.
- Search of the open key's values and immediate child names.
- Remembering the last opened key.

Out:

- Creating, changing, renaming, or deleting keys or values.
- Searching a whole hive or the whole registry.
- `HKEY_CLASSES_ROOT`, `HKEY_USERS`, and `HKEY_CURRENT_CONFIG`.
- Asking Windows to elevate Toolkit.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record RegistryPath(string Hive, string SubKey)
{
    public string FullPath { get; }
}

public sealed record RegistryValueRow(
    string Name,
    string Kind,
    string Data,
    string Expanded);

public sealed record RegistryKeyContents(
    string Path,
    IReadOnlyList<string> ChildNames,
    IReadOnlyList<RegistryValueRow> Values);

public sealed record RegistryMatch(
    string Kind,
    string Name,
    string Detail);

public static class RegistryService
{
    public static CoreResult<RegistryPath> ParsePath(string path);
    public static RegistryValueRow FormatValue(
        string name,
        string kind,
        object? value,
        string? expanded);
    public static IReadOnlyList<RegistryMatch> Search(
        RegistryKeyContents contents,
        string query);
}
```

`ParsePath` trims the path. An empty result returns `A registry path is required.` The hive is the text before the first backslash, or the whole path when there is no backslash. `HKEY_CURRENT_USER` and `HKCU` become hive `HKEY_CURRENT_USER`. `HKEY_LOCAL_MACHINE` and `HKLM` become hive `HKEY_LOCAL_MACHINE`. Any other hive returns `That registry hive is not supported.` The subkey is the rest of the path with leading and trailing backslashes removed. `FullPath` is the hive alone when the subkey is empty, otherwise `hive\subkey`.

`FormatValue` turns one registry value into display text. An empty name is shown as `(Default)`. `Kind` is the registry type name, such as `REG_SZ` or `REG_DWORD`.

| Kind | Data |
| --- | --- |
| `REG_SZ` | The string, or empty when the value is null. |
| `REG_EXPAND_SZ` | The stored string, unexpanded. `Expanded` is the expanded string passed in. |
| `REG_MULTI_SZ` | The strings joined with a single space. |
| `REG_DWORD` | The unsigned 32-bit number in decimal. A boxed `int` is converted with `unchecked((uint)value)`. |
| `REG_QWORD` | The unsigned 64-bit number in decimal. A boxed `long` is converted with `unchecked((ulong)value)`. |
| `REG_BINARY` | Uppercase hex bytes separated by spaces. Empty when there are no bytes. |
| Any other kind | Uppercase hex when the value is bytes, otherwise the value's text, or empty when the value is null. |

For every kind other than `REG_EXPAND_SZ`, `Expanded` is empty. Search uses `Data` and `Expanded` for readable kinds. It does not use `Data` when `Kind` is `REG_BINARY` or when `Data` is hex for another kind.

`Search` returns matches in this order: child key names, then values, each group in the order given. A child match has `Kind` `Key`, `Name` set to the child name, and an empty `Detail`. A value match has `Kind` set to the value kind, `Name` set to the display name, and `Detail` set to `Data`, or to `Data` and `Expanded` joined with a space when `Expanded` is not empty. An empty query returns every child and every value. Any other query keeps a child whose name contains the query, and a value whose display name, `Data`, or `Expanded` contains the query, using `StringComparison.OrdinalIgnoreCase`. Binary `Data` is ignored during that value-text check. The query is not trimmed. A query of spaces is not empty.

`SettingsDocument` adds `LastRegistryPath` as a string. A missing or null value loads as empty. `FromJson` does not open the registry. An unreadable saved path is handled when the tool opens.

`Toolkit.App` adds `IRegistrySource` in the app, not in Core:

```csharp
public interface IRegistrySource
{
    CoreResult<IReadOnlyList<string>> ListChildren(string path);
    CoreResult<RegistryKeyContents> Read(string path);
}
```

`WindowsRegistrySource` implements that interface. Both methods parse the path with `RegistryService.ParsePath` and open `HKEY_CURRENT_USER` or `HKEY_LOCAL_MACHINE` read-only. `ListChildren` returns the immediate child names, sorted with `StringComparer.OrdinalIgnoreCase`. `Read` returns those child names and the key's values. Values are sorted by display name with `StringComparer.OrdinalIgnoreCase`, with `(Default)` first. Each value is formatted by `RegistryService.FormatValue`. A value that cannot be read is skipped. A missing key returns `That registry key was not found.` A denied key returns `Access to that registry key was denied.` Any other read failure returns `The registry key could not be read.`

`Toolkit.App` also adds `RegistryToolModule`, `RegistryViewModel`, and `RegistryView` in `Toolkit.App.Tools.Registry`. The module id is `registry` and the title is `Registry Viewer`.

The sidebar order is:

| Order | Title | Id |
| --- | --- | --- |
| 1 | Hash & Encoding | `hash-encoding` |
| 2 | Formatter | `formatter` |
| 3 | Subnet Calculator | `subnet` |
| 4 | Timestamp Converter | `timestamp` |
| 5 | Regex Tester | `regex` |
| 6 | Environment Variables | `environment` |
| 7 | DNS Lookup | `dns` |
| 8 | File Renamer | `rename` |
| 9 | Text Expander | `snippets` |
| 10 | Quick Notes | `notes` |
| 11 | Disk Analyzer | `disk` |
| 12 | HTTP Client | `http` |
| 13 | Port Scanner | `scan` |
| 14 | Ping | `ping` |
| 15 | Process Manager | `process` |
| 16 | Clipboard History | `clipboard` |
| 17 | Code Snippets | `code-snippets` |
| 18 | Duplicate Finder | `duplicates` |
| 19 | Startup and Services | `startup` |
| 20 | System Resource Dashboard | `resources` |
| 21 | Bandwidth and Connection Monitor | `connections` |
| 22 | Color Picker and Palette | `color-picker` |
| 23 | Window Layout Manager | `window-layout` |
| 24 | Registry Viewer | `registry` |

## Data flow

Opening the tool loads `LastRegistryPath`. When that path is empty or cannot be opened, the tool opens `HKEY_CURRENT_USER`. The tree shows both hive roots and expands the path to the open key. Child nodes are loaded when a node is expanded.

Selecting a tree node, or pressing Go, reads that path. A successful read replaces the open key, fills the path box, shows the search matches for the current search text, and saves the path. The result list shows matching child keys and matching values. Selecting a child-key match opens that child.

Search filters the open key as the text changes. It does not read child keys.

Refresh reads the open key again and keeps the search text.

Leaving the tool saves `LastRegistryPath` when a key is open.

The viewer never writes the registry.

## Error handling

Expected failures return a `CoreResult` or a status string and do not throw. The window stays open.

| Condition | Result |
| --- | --- |
| Go with a trimmed empty path | `A registry path is required.` |
| Go with an unsupported hive | `That registry hive is not supported.` |
| The key does not exist | `That registry key was not found.` The previous key stays open. |
| The key cannot be opened because access is denied | `Access to that registry key was denied.` The previous key stays open. |
| The key cannot be read for another reason | `The registry key could not be read.` The previous key stays open. |
| A child list for the tree cannot be read | That node shows no children. The status line uses the same read error. |
| A single value cannot be read | That value is skipped. |
| Search has no matches | The result list is empty. |
| The last path cannot be saved | `Settings could not be saved.` |

A denied key stays visible in the tree.

## Testing

`tests/Toolkit.Core.Tests/RegistryServiceTests.cs` covers `RegistryService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `LastRegistryPath`. There is no app test project. The view model and `WindowsRegistrySource` are not unit tested. Tests never open the live registry.

- `ParsePath` accepts full hive names and `HKCU` / `HKLM`, ignores hive case, and rejects an empty path and an unsupported hive.
- `FormatValue` formats strings, expandable strings, multi-strings, numbers, and binary hex, and names the default value `(Default)`.
- `Search` matches child names, value names, and readable text, ignores case, skips binary data, and returns every row for an empty query.
- `LastRegistryPath` round-trips, and a null value loads as empty.

The view is checked by hand. Select Registry Viewer. Confirm both hives appear. Open `HKEY_CURRENT_USER\Environment`, confirm a known value is listed, and search for part of that name. Type `HKCU\Environment` in the path box, press Go, and confirm the same key opens. Open a missing path and confirm the previous key stays. Leave the tool, come back, and confirm the last key is restored. Do not change any registry value. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
