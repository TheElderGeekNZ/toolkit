# Process Manager

Date: 2026-12-20
Status: Draft

## Purpose

Add one tool that lists running processes, filters them by name, and ends one selected process after a confirm.

This is F006 from the backlog. The first version lists name, PID, and memory. It does not show the command line, the parent, or network connections.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns listing rules, filtering, sorting, and the self-kill check. `Toolkit.App` owns the view and the real process list and kill.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass a fake process source. They never list or kill a live process, and they never call `WindowsProcessSource`.
- `WindowsProcessSource` is the only type that uses `System.Diagnostics.Process`.
- The filter is not trimmed. An empty filter keeps every row. Matching is a case-insensitive contains check on the process name.
- Memory is the working set in bytes. The row shows whole megabytes, rounded down: `workingSetBytes / (1024 * 1024)`.
- Rows are ordered by name ignoring case. When two names compare equal ignoring case, the smaller PID comes first. When that also ties, the ordinal name order decides.
- End Process refuses Toolkit's own PID and does not call the source. Any other selected PID is passed to the source. Windows may still refuse a protected process.
- Settings remember the last filter only.
- List, Refresh, and End Process run off the UI thread, using the same busy-flag pattern as Ping. Only one of those actions runs at a time. Filtering uses the last successful list and does not call Windows again.
- There is no timer and no automatic refresh.
- Command line, parent, network connections, export, and killing a process tree are out of scope.

## Scope

In:

- Sidebar entry `process` / Process Manager, after Ping.
- Filter, Refresh, End Process, a process list, and the status line.
- Remembering the last filter.
- Load on open, Refresh on click, and a live filter as the user types.
- End Process for any selected process except Toolkit itself, after a confirm.

Out:

- A timer or live auto-refresh.
- Command line, parent process, network connections, and export.
- Ending Toolkit.
- Killing a process tree.
- Saving anything other than the last filter.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record ProcessEntry(
    string Name,
    int Pid,
    long WorkingSetBytes);

public interface IProcessSource
{
    CoreResult<IReadOnlyList<ProcessEntry>> List();
    CoreResult<bool> End(int pid);
}

public static class ProcessService
{
    public static CoreResult<IReadOnlyList<ProcessEntry>> List(IProcessSource source);
    public static IReadOnlyList<ProcessEntry> Filter(IReadOnlyList<ProcessEntry> processes, string filter);
    public static CoreResult<bool> End(IProcessSource source, int pid, int selfPid);
}
```

`List` calls `source.List()`. A failed source list fails with `The process list could not be read.` A successful list is sorted by name ignoring case, then by PID, then by ordinal name, and returned.

`Filter` returns the rows whose `Name` contains `filter`, ignoring case. The filter is not trimmed. An empty filter returns every row, in the same order.

`End` fails with `Toolkit cannot end itself.` when `pid` equals `selfPid`, and does not call the source. Otherwise it calls `source.End(pid)`. A failed source end fails with `The process could not be ended.` A successful source end returns success.

`SettingsDocument` gains `LastProcessFilter`. It defaults to `""`. The JSON name is `lastProcessFilter`. A null loads as `""`.

`Toolkit.App` adds `WindowsProcessSource`:

```csharp
public sealed class WindowsProcessSource : IProcessSource
{
    public CoreResult<IReadOnlyList<ProcessEntry>> List();
    public CoreResult<bool> End(int pid);
}
```

`List` calls `Process.GetProcesses()`. For each process it reads the name, PID, and working set. A process that exits while it is being read is skipped. If the process list itself cannot be read, `List` returns `The process list could not be read.` Failures do not escape `List` as exceptions.

`End` calls `Process.GetProcessById(pid)` and then `Kill`. If the process is already gone, or Windows refuses the kill, `End` returns `The process could not be ended.` Failures do not escape `End` as exceptions.

`Toolkit.App` also adds `ProcessToolModule`, `ProcessViewModel`, and `ProcessView`. The module id is `process` and the title is `Process Manager`. The view has the filter, Refresh, End Process, the process list, and the status line. Enter in the filter box does not end a process.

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

## Data flow

Opening the tool restores the saved filter. The list then loads. Refresh loads the list again. There is no timer.

Changing the filter does not reload from Windows. It filters the last successful list. An empty filter shows every row from that list.

Refresh clears the status line, then calls `ProcessService.List` through `WindowsProcessSource` on a background thread. A busy flag ignores a second Refresh or End Process while one is in flight. Opening the tool uses that same load path. Changing the filter still updates the visible rows from the last successful list.

A successful list shows one row per visible process: `{name}  {pid}  {mb} MB`. The megabyte value is decimal digits with no thousands separator. The status is `{n} processes.` for the visible rows. A successful list saves the current filter to `LastProcessFilter`. Changing the filter also saves `LastProcessFilter`.

End Process with no selected row sets the status to `Select a process.` and does not confirm.

End Process with a selected row asks `End {name} ({pid})?` with Yes and No. No leaves the list and the status unchanged. Yes calls `ProcessService.End` with the selected PID and Toolkit's own PID on a background thread. A successful end reloads the list, keeps the current filter, and sets the status to `Ended {name} ({pid}).`

A failed list clears the list, shows the error on the status line, and does not change the saved filter.

A failed end keeps the current list, shows the error on the status line, and does not change the saved filter.

A successful list or filter that cannot be written still shows the rows. The status becomes `Settings could not be saved.`

## Error handling

Expected failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes the background work is shown as that exception's message through the same post path DNS Lookup uses.

| Condition | Result |
| --- | --- |
| List succeeds | `{n} processes.` |
| Filter changes after a successful list | `{n} processes.` for the visible rows |
| End Process with no selection | `Select a process.` |
| Confirm is cancelled | List and status stay unchanged |
| Selected PID is Toolkit | `Toolkit cannot end itself.` The source is not called. |
| The process list cannot be read | `The process list could not be read.` |
| The process cannot be ended | `The process could not be ended.` |
| End succeeds | `Ended {name} ({pid}).` |
| Success that cannot be saved | `Settings could not be saved.` |

## Testing

`tests/Toolkit.Core.Tests/ProcessServiceTests.cs` covers `ProcessService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `LastProcessFilter`. There is no app test project. The view model is not unit tested. Tests never call `WindowsProcessSource`.

The fake source returns a fixed list and records each PID it was asked to end.

- A fake list with mixed names and PIDs is returned sorted by name ignoring case, then by PID.
- Filter `"tool"` keeps `Toolkit` and `MyToolkitHost` and drops `notepad`. Filter `""` keeps every row.
- A fake that fails `List` surfaces `The process list could not be read.`
- `End` with `pid` equal to `selfPid` fails with `Toolkit cannot end itself.` The source is not called.
- A fake that succeeds `End` returns success, and the fake recorded that PID.
- A fake that fails `End` surfaces `The process could not be ended.`
- `LastProcessFilter` round-trips. A null loads as `""`.

The view is checked by hand. Select Process Manager. Confirm the list is not empty. Filter to `Toolkit` and confirm Toolkit is listed. Select Toolkit, click End Process, confirm, and check that the status is `Toolkit cannot end itself.` Close and reopen the tool (or restart the app) and confirm the filter is still `Toolkit`. Do not end any other process during that check. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
