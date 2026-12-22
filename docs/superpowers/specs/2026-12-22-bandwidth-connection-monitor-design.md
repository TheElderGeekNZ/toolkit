# Bandwidth and connection monitor

Date: 2026-12-22
Status: Draft

## Purpose

Add one tool that lists the machine's TCP connections, TCP listeners, and UDP sockets, and that refreshes that list while the tool is open.

This is F020 from the backlog. The first version is a read-only socket list. It does not show per-process bandwidth, per-interface bandwidth, or alerts, and it does not close a socket or end a process.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the socket row, the filter, and the sort. `Toolkit.App` owns the view and the only code that reads the IP Helper tables and process names.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass fake rows. They never read a live socket table, and they never call `WindowsConnectionSource`.
- The list refreshes once a second, only while Bandwidth and Connection Monitor is the open tool. Leaving the tool stops the refresh.
- The list includes IPv4 and IPv6 TCP connections, TCP listeners, and UDP sockets.
- The filter is not trimmed. An empty filter keeps every row. Matching is a case-insensitive contains check on the process name, PID, local endpoint, or remote endpoint.
- Rows are ordered by process name ignoring case. When two names compare equal ignoring case, the smaller PID comes first. When that also ties, TCP comes before UDP. When that also ties, the ordinal local endpoint decides. When that also ties, the ordinal remote endpoint decides.
- A process name that cannot be read is stored as an empty string. The PID is still shown.
- A failed table read shows `The connection list could not be read.` The previous rows stay, and the next tick tries again. Toolkit does not elevate.
- Settings remember the last filter only.
- The list is read-only. Closing a socket, ending a process, bandwidth rates, and alerts are out of scope.

## Scope

In:

- Sidebar entry `connections` / Bandwidth and Connection Monitor, after System Resource Dashboard.
- One filter, a socket list, and the status line.
- IPv4 and IPv6 TCP and UDP sockets, including listeners.
- Remembering the last filter.
- A one-second refresh while the tool is open.

Out:

- Per-process bandwidth.
- Per-interface bandwidth.
- Alerts.
- Closing a socket or ending a process.
- A Refresh button.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record ConnectionEntry(
    string Protocol,
    string ProcessName,
    int Pid,
    string Local,
    string Remote,
    string State);

public interface IConnectionSource
{
    CoreResult<IReadOnlyList<ConnectionEntry>> List();
}

public static class ConnectionService
{
    public static CoreResult<IReadOnlyList<ConnectionEntry>> List(IConnectionSource source);
    public static IReadOnlyList<ConnectionEntry> Filter(IReadOnlyList<ConnectionEntry> rows, string filter);
}
```

`Protocol` is `TCP` or `UDP`. `Local` and `Remote` are already formatted endpoints. An IPv4 endpoint is `address:port`. An IPv6 endpoint is `[address]:port`. A UDP row uses `Remote` `-` and `State` `-`.

`List` asks the source, then sorts the rows. A source failure is returned unchanged.

`Filter` keeps a row when the filter is empty, or when the process name, PID text, local endpoint, or remote endpoint contains the filter, ignoring case. The PID text is the invariant decimal PID. A port matches because it is part of the local or remote endpoint.

The sort is the order in Decisions. Process-name comparison ignores case. The PID comparison is numeric. The protocol comparison puts `TCP` before `UDP`. The endpoint comparisons are ordinal.

`Toolkit.App` adds `WindowsConnectionSource`, which implements `IConnectionSource`. It reads four tables from `iphlpapi.dll`:

| Table | Call |
| --- | --- |
| IPv4 TCP | `GetExtendedTcpTable` with `TCP_TABLE_OWNER_PID_ALL` and `AF_INET` |
| IPv6 TCP | `GetExtendedTcpTable` with `TCP_TABLE_OWNER_PID_ALL` and `AF_INET6` |
| IPv4 UDP | `GetExtendedUdpTable` with `UDP_TABLE_OWNER_PID` and `AF_INET` |
| IPv6 UDP | `GetExtendedUdpTable` with `UDP_TABLE_OWNER_PID` and `AF_INET6` |

If any of the four calls fails, `List` returns `The connection list could not be read.` A failure does not escape as an exception.

TCP state numbers map to these names:

| Number | State |
| --- | --- |
| 1 | `CLOSED` |
| 2 | `LISTEN` |
| 3 | `SYN_SENT` |
| 4 | `SYN_RCVD` |
| 5 | `ESTABLISHED` |
| 6 | `FIN_WAIT1` |
| 7 | `FIN_WAIT2` |
| 8 | `CLOSE_WAIT` |
| 9 | `CLOSING` |
| 10 | `LAST_ACK` |
| 11 | `TIME_WAIT` |
| 12 | `DELETE_TCB` |

Any other state number is stored as its invariant decimal text.

The process name comes from `Process.GetProcessById`. If that call fails, the name is an empty string. The same PID is looked up once per refresh.

`Toolkit.App` also adds `ConnectionToolModule`, `ConnectionViewModel`, and `ConnectionView` in `Toolkit.App.Tools.Connections`. The module id is `connections` and the title is `Bandwidth and Connection Monitor`.

`SettingsDocument` adds `LastConnectionFilter`. A missing or null value loads as an empty string.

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

## Data flow

Opening the tool restores `LastConnectionFilter`, starts a one-second timer, and reads the list immediately. The read runs on a background thread. A busy flag ignores a tick that arrives while a read is still running. A read that finishes after the tool has closed is ignored.

A successful read replaces the stored rows, applies the current filter, and sets the status to `{n} sockets.` where `n` is the visible row count. If the previously selected row is still present, using protocol, PID, local endpoint, remote endpoint, and state, that row stays selected. Otherwise the selection clears.

Changing the filter saves `LastConnectionFilter`, filters the last successful rows, and updates the status. It does not read Windows again. A failed save shows `Settings could not be saved.`

Leaving the tool stops the timer. The next visit starts a new read and restores the saved filter.

The list columns, in order, are Protocol, Process, PID, Local, Remote, and State.

## Error handling

Expected failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes the background read is shown as that exception's message.

| Condition | Result |
| --- | --- |
| A successful read | `{n} sockets.` The visible rows update. |
| Any of the four table reads fails | `The connection list could not be read.` The previous rows stay. |
| A process name cannot be read | The process name is blank. The PID is shown. |
| The filter changes | The last successful rows are filtered. Windows is not read again. |
| The filter cannot be saved | `Settings could not be saved.` |
| A read finishes after the tool closes | Ignored. |

## Testing

`tests/Toolkit.Core.Tests/ConnectionServiceTests.cs` covers `ConnectionService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `LastConnectionFilter`. There is no app test project. The view model and `WindowsConnectionSource` are not unit tested. Tests never read a live socket table.

- Rows sort by process name ignoring case, then PID, then TCP before UDP, then local endpoint, then remote endpoint.
- An empty filter keeps every row.
- A filter matches process name, PID, local endpoint, or remote endpoint, ignoring case. A port matches through the endpoint text.
- A filter is not trimmed. A leading space does not match a name that has no leading space.
- A source failure is returned unchanged.
- `LastConnectionFilter` round-trips, and a null value loads as an empty string.

The view is checked by hand. Select Bandwidth and Connection Monitor. Confirm the status is a socket count and the list has rows. Type a filter that matches one visible process name, and confirm the list shrinks and the status count matches the visible rows. Leave the tool, come back, and confirm the filter is restored. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
