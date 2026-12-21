# Startup and services

Date: 2026-12-22
Status: Draft

## Purpose

Add one tool that lists startup items and Windows services, and that enables or disables the selected item after a confirm.

This is F007 from the backlog. The first version lists the items and changes their enabled state. It does not rate startup impact, recommend changes, start or stop a running service, or ask Windows to elevate Toolkit.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the records, the filter, the sort, and the enable and disable rules. `Toolkit.App` owns the view and the only code that reads or writes the Run keys, `StartupApproved`, the Startup folders, and Windows services.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass fake sources. They never open the real registry, a real Startup folder, or a real service, and they never call `WindowsStartupSource` or `WindowsServiceSource`.
- The filter is not trimmed. An empty filter keeps every row. Matching is a case-insensitive contains check on the startup item name, or on the service display name.
- Startup rows are ordered by name ignoring case. When two names compare equal ignoring case, the place order decides: User Run, Machine Run, User Startup, Machine Startup. When that also ties, the ordinal name order decides.
- Service rows are ordered by display name ignoring case. When two display names compare equal ignoring case, the ordinal service name decides.
- A startup item is disabled only when its `StartupApproved` value exists and the first byte is `03`. A missing value, or any other first byte, means enabled.
- Disable of a startup item writes a 12-byte `StartupApproved` value whose first byte is `03` and whose other bytes are `00`. Enable writes the same length with first byte `02`. The Run value or the shortcut stays in place.
- A service is enabled when its startup type is Automatic, Manual, Boot, or System. It is disabled when its startup type is Disabled.
- Disable of a service sets the startup type to Disabled. Enable of a Disabled service sets the startup type to Manual. Enable of a service that is already Automatic, Manual, Boot, or System leaves the startup type unchanged.
- Enable and Disable do not start or stop a running service.
- A change that Windows refuses is reported as that error. Toolkit does not elevate and does not retry.
- Settings remember the last filter only.
- List, Refresh, Enable, and Disable run off the UI thread, using the same busy-flag pattern as Process Manager. Only one of those actions runs at a time. Filtering uses the last successful lists and does not call Windows again.
- There is no timer and no automatic refresh.
- Impact ratings, recommendations, RunOnce, scheduled tasks, drivers, and service start or stop are out of scope.

## Scope

In:

- Sidebar entry `startup` / Startup and Services, after Duplicate Finder.
- One filter, Refresh, a Startup list, a Services list, Enable and Disable for each list, and the status line.
- User Run, machine Run, the 32-bit machine Run key, user Startup folder, machine Startup folder, and Windows services.
- Remembering the last filter.
- Load on open, Refresh on click, and a live filter as the user types.
- Enable or Disable for the selected row in that list, after a confirm.

Out:

- Impact ratings and recommendations.
- RunOnce keys and scheduled tasks.
- Device drivers.
- Starting or stopping a service.
- Deleting a Run value or a Startup shortcut.
- An elevation prompt.
- A timer or live auto-refresh.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record StartupEntry(
    string Name,
    string Place,
    string Command,
    bool Enabled);

public sealed record ServiceEntry(
    string DisplayName,
    string ServiceName,
    string StartType,
    bool Enabled);

public interface IStartupSource
{
    CoreResult<IReadOnlyList<StartupEntry>> List();
    CoreResult<bool> SetEnabled(StartupEntry entry, bool enabled);
}

public interface IServiceSource
{
    CoreResult<IReadOnlyList<ServiceEntry>> List();
    CoreResult<bool> SetStartType(string serviceName, string startType);
}

public static class StartupService
{
    public static CoreResult<IReadOnlyList<StartupEntry>> ListStartup(IStartupSource source);
    public static CoreResult<IReadOnlyList<ServiceEntry>> ListServices(IServiceSource source);
    public static IReadOnlyList<StartupEntry> FilterStartup(IReadOnlyList<StartupEntry> items, string filter);
    public static IReadOnlyList<ServiceEntry> FilterServices(IReadOnlyList<ServiceEntry> items, string filter);
    public static CoreResult<bool> EnableStartup(IStartupSource source, StartupEntry entry);
    public static CoreResult<bool> DisableStartup(IStartupSource source, StartupEntry entry);
    public static CoreResult<bool> EnableService(IServiceSource source, ServiceEntry entry);
    public static CoreResult<bool> DisableService(IServiceSource source, ServiceEntry entry);
}
```

`ListStartup` calls `source.List()`. A failed source list fails with `The startup list could not be read.` A successful list is sorted and returned.

`ListServices` calls `source.List()`. A failed source list fails with `The service list could not be read.` A successful list is sorted and returned. A null or blank display name loads as the service name. `Enabled` is true when `StartType` is `Automatic`, `Manual`, `Boot`, or `System`.

`FilterStartup` returns the rows whose `Name` contains `filter`, ignoring case. `FilterServices` returns the rows whose `DisplayName` contains `filter`, ignoring case. The filter is not trimmed. An empty filter returns every row, in the same order.

`EnableStartup` fails with `Already enabled.` when `entry.Enabled` is true, and does not call the source. Otherwise it calls `source.SetEnabled(entry, true)`.

`DisableStartup` fails with `Already disabled.` when `entry.Enabled` is false, and does not call the source. Otherwise it calls `source.SetEnabled(entry, false)`.

`EnableService` fails with `Already enabled.` when `entry.Enabled` is true, and does not call the source. Otherwise it calls `source.SetStartType(entry.ServiceName, "Manual")`.

`DisableService` fails with `Already disabled.` when `entry.Enabled` is false, and does not call the source. Otherwise it calls `source.SetStartType(entry.ServiceName, "Disabled")`.

A failed source change fails with the source error text.

`SettingsDocument` gains `LastStartupFilter`. It defaults to `""`. The JSON name is `lastStartupFilter`. A null loads as `""`.

`Toolkit.App` adds `WindowsStartupSource` and `WindowsServiceSource`:

```csharp
public sealed class WindowsStartupSource : IStartupSource
{
    public CoreResult<IReadOnlyList<StartupEntry>> List();
    public CoreResult<bool> SetEnabled(StartupEntry entry, bool enabled);
}

public sealed class WindowsServiceSource : IServiceSource
{
    public CoreResult<IReadOnlyList<ServiceEntry>> List();
    public CoreResult<bool> SetStartType(string serviceName, string startType);
}
```

`WindowsStartupSource.List` reads these places:

| Place | Source |
| --- | --- |
| User Run | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |
| Machine Run | `HKLM\Software\Microsoft\Windows\CurrentVersion\Run` and `HKLM\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run` |
| User Startup | `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup` |
| Machine Startup | `%ProgramData%\Microsoft\Windows\Start Menu\Programs\Startup` |

A Run value becomes one row. The name is the value name. The command is the value data as text. A missing key is an empty list for that place. A Startup folder row is one file in that folder, excluding `desktop.ini` ignoring case. The name is the file name. The command is the full path. A missing folder is an empty list for that place.

Enabled state comes from `StartupApproved`:

| Place | Key | Value name |
| --- | --- | --- |
| User Run | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run` | the Run value name |
| Machine Run | `HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run` | the Run value name |
| Machine Run, 32-bit key | `HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32` | the Run value name |
| User Startup | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder` | the file name |
| Machine Startup | `HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder` | the file name |

If any chosen place cannot be read, `List` returns `The startup list could not be read.`

`SetEnabled` writes the matching `StartupApproved` value. It creates the key when the key is missing. A failure returns the exception message.

`WindowsServiceSource.List` uses `ServiceController.GetServices()`. Each service becomes one row. `StartType` is `Automatic`, `Manual`, `Disabled`, `Boot`, or `System`. If the service list cannot be read, `List` returns `The service list could not be read.` A service that disappears while it is being read is skipped.

`SetStartType` opens that service and sets `Automatic`, `Manual`, or `Disabled`. A failure returns the exception message. Failures do not escape as exceptions.

`Toolkit.App` also adds `StartupToolModule`, `StartupViewModel`, and `StartupView` in `Toolkit.App.Tools.Startup`. The module id is `startup` and the title is `Startup and Services`. The view has the filter, Refresh, the Startup list with Enable and Disable, the Services list with Enable and Disable, and the status line. Enter in the filter box does not enable or disable an item.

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

## Data flow

Opening the tool restores the saved filter. Both lists then load. Refresh loads both lists again. There is no timer.

Changing the filter does not reload from Windows. It filters the last successful lists. An empty filter shows every row from those lists.

Refresh clears the status line, then loads both sources on a background thread. A busy flag ignores a second Refresh, Enable, or Disable while one is in flight. Opening the tool uses that same load path. Changing the filter still updates the visible rows from the last successful lists.

A successful load shows one Startup row as `{name}  {place}  {command}  {state}` and one Services row as `{displayName}  {serviceName}  {startType}  {state}`. `{state}` is `Enabled` or `Disabled`. The status is `{n} startup items, {m} services.` for the visible rows. A successful load saves the current filter to `LastStartupFilter`. Changing the filter also saves `LastStartupFilter`.

Enable or Disable with no selected row in that list sets `Select an item.` and does not ask.

Enable or Disable for an item that is already in that state sets `Already enabled.` or `Already disabled.` and does not ask.

Otherwise the view asks `Enable this item?` or `Disable this item?` with the title `Startup and Services`. No leaves the lists, the selection, and the status unchanged. Yes runs the matching Core call on a background thread. A successful change reloads both lists, keeps the current filter, and sets `Enabled.` or `Disabled.`

A failed list clears that list and does not change the saved filter. The other list still loads when its own source succeeds. When one list fails, the status is that list's read error. When both lists fail, the status is `The startup list could not be read. The service list could not be read.`

A failed change keeps the current lists, shows the error on the status line, and does not change the saved filter.

A successful list or filter that cannot be written still shows the rows. The status becomes `Settings could not be saved.`

## Error handling

Expected failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes the background work is shown as that exception's message.

| Condition | Result |
| --- | --- |
| Both lists succeed | `{n} startup items, {m} services.` |
| Filter changes after a successful load | `{n} startup items, {m} services.` for the visible rows |
| Enable or Disable with no selection in that list | `Select an item.` |
| Confirm is cancelled | Lists, selection, and status stay unchanged |
| Enable when the item is already enabled | `Already enabled.` The source is not called. |
| Disable when the item is already disabled | `Already disabled.` The source is not called. |
| The startup list cannot be read | `The startup list could not be read.` |
| The service list cannot be read | `The service list could not be read.` |
| Both lists cannot be read | `The startup list could not be read. The service list could not be read.` |
| Windows refuses the change | That error text |
| Enable succeeds | `Enabled.` |
| Disable succeeds | `Disabled.` |
| Success that cannot be saved | `Settings could not be saved.` |

The confirm questions are `Enable this item?` and `Disable this item?` The title is `Startup and Services`.

## Testing

`tests/Toolkit.Core.Tests/StartupServiceTests.cs` covers `StartupService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `LastStartupFilter`. There is no app test project. The view model and the Windows sources are not unit tested. Tests never open the registry, a Startup folder, or a service.

The fake sources return fixed lists and record each change they were asked to make.

- Startup rows with mixed names and places are returned sorted by name ignoring case, then by place order.
- Service rows with mixed display names are returned sorted by display name ignoring case, then by service name.
- Filter `"tool"` keeps a startup name `Toolkit Helper` and a service display name `Toolkit Service`, and drops `notepad`. Filter `""` keeps every row.
- A fake that fails `List` surfaces the matching read error.
- Enable on an enabled startup item fails with `Already enabled.` The source is not called.
- Disable on a disabled service fails with `Already disabled.` The source is not called.
- Enable on a disabled service asks the fake to set `Manual`.
- Disable on an enabled startup item asks the fake to set enabled false.
- A fake that fails a change surfaces that error text.
- `LastStartupFilter` round-trips. A null loads as `""`.

The view is checked by hand. Select Startup and Services. Confirm both lists load. Filter to a name that is on this PC and confirm both lists narrow. Select one enabled startup item that belongs to the current user, choose Disable, and decline. The item stays enabled. Disable again and confirm. The status is `Disabled.` and the row shows Disabled. Enable it again and confirm. The status is `Enabled.` Close, launch again, and confirm Startup and Services is selected and the filter is restored. Do not disable a machine startup item or a service during that check. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
