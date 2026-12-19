# Port scanner

Date: 2026-12-19
Status: Draft

## Purpose

Add one tool that TCP-scans a port range on one host and lists the open ports.

This is F016 from the backlog. The first version is a TCP scanner, not a packet capture or a listener.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns host and range checks, the concurrent scan, and `IPortProbe`. `Toolkit.App` owns the view and the real TCP connect.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass a fake probe. They never open a socket, and they never call `WindowsPortProbe`.
- `WindowsPortProbe` is the only type that opens a TCP socket.
- The host is trimmed before validation and before it is probed. A host is blank when the trimmed text is empty.
- A host is accepted when it is an IPv4 address or a DNS host name. An IPv6 address is rejected. `Uri.CheckHostName` is the check: `IPv4` and `Dns` are accepted; `IPv6` and `Unknown` are rejected.
- Start and end ports are trimmed, then parsed as integers with `NumberStyles.None` and invariant culture. Each must be from 1 to 65535. Start must be less than or equal to end.
- The timeout is fixed at 1_000 milliseconds per port.
- At most 16 ports are probed at a time.
- A successful TCP connect means the port is open. A refused connection or a timeout means the port is closed. Closed ports are omitted from the result.
- If the host cannot be resolved, or the probe reports that the host cannot be reached, the scan fails. It is not treated as every port being closed.
- Settings remember the last host only. Start and end ports are not saved.
- Scan runs off the UI thread, using the same busy-flag pattern as DNS Lookup.
- UDP is out of scope.

## Scope

In:

- Sidebar entry `scan` / Port Scanner, after HTTP Client.
- Host, start port, end port, Scan, a list of open ports, and the status line.
- Remembering the last host.
- Default range 1 to 1024 on every open.
- A 1 second per-port timeout and at most 16 probes at a time.

Out:

- UDP.
- Showing closed ports.
- A cancel button or a progress bar.
- Service-name lookup for a port.
- Saving the start or end port.
- IPv6.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public interface IPortProbe
{
    CoreResult<bool> Probe(string host, int port, int timeoutMilliseconds);
}

public static class PortScanService
{
    public static CoreResult<IReadOnlyList<int>> Scan(
        IPortProbe probe,
        string host,
        string startPort,
        string endPort);
}
```

`Scan` trims `host`, `startPort`, and `endPort`. When the trimmed host is empty, it fails with `Enter a host.` and does not call the probe. When `Uri.CheckHostName` is not `IPv4` or `Dns`, it fails with `Enter a hostname or IPv4 address.` and does not call the probe.

When the trimmed start is not an integer from 1 to 65535, `Scan` fails with `Enter a start port from 1 to 65535.` When the trimmed end is not an integer from 1 to 65535, `Scan` fails with `Enter an end port from 1 to 65535.` When the start is greater than the end, `Scan` fails with `Start port must be at most the end port.` Those three cases do not call the probe.

For a valid range, `Scan` probes every port from start through end inclusive. It calls `Probe` with the trimmed host, the port, and timeout `1_000`. At most 16 probes run at once. A successful `true` is an open port. A successful `false` is closed. A failed `Probe` fails the whole scan with `The host could not be reached.` After the first failed probe, no new probes are started. The scan does not return a partial list.

Open ports are returned sorted by port number, smallest first.

`SettingsDocument` gains `LastScanHost`. It defaults to `""`. The JSON name is `lastScanHost`. A null loads as `""`.

`Toolkit.App` adds `WindowsPortProbe`:

```csharp
public sealed class WindowsPortProbe : IPortProbe
{
    public CoreResult<bool> Probe(string host, int port, int timeoutMilliseconds);
}
```

`Probe` resolves the host to an IPv4 address. When resolution fails or yields no IPv4 address, it returns `The host could not be reached.` It then attempts a TCP connect with the given timeout. A completed connect is `true`. A refused connection or a timeout is `false`. Other socket failures that mean the host cannot be reached return `The host could not be reached.` Probe failures do not escape `Probe` as exceptions.

`Toolkit.App` also adds `PortScannerToolModule`, `PortScannerViewModel`, and `PortScannerView`. The module id is `scan` and the title is `Port Scanner`. The view has the host, start port, end port, Scan, the open-port list, and the status line. Enter in the host box runs Scan.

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

## Data flow

Opening the tool restores the saved host. Start is `1`. End is `1024`. The list is empty. The status line is empty. Nothing is scanned.

Changing the host, start, or end does not clear a previous list by itself.

Scan clears the list and the status line, then runs `PortScanService.Scan` through `WindowsPortProbe` on a background thread. A busy flag ignores a second Scan while one is in flight.

A successful scan shows each open port as decimal digits with no thousands separator, one port per row, saves the trimmed host to `LastScanHost`, and sets the status line from the count of open ports. When there are zero open ports, the status is `No open ports.` When there is one, the status is `1 open port.` When there are N, the status is `N open ports.` N is the decimal count with no thousands separator.

A failed scan clears the list, shows the error on the status line, and does not change the saved host.

A successful scan that cannot be written still shows the ports. The status becomes `Settings could not be saved.`

## Error handling

Expected failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes the background work is shown as that exception's message through the same post path DNS Lookup uses.

| Condition | Result |
| --- | --- |
| Host is empty after trim | `Enter a host.` The probe is not called. |
| Host is not an IPv4 address or DNS name | `Enter a hostname or IPv4 address.` The probe is not called. |
| Start is not an integer from 1 to 65535 | `Enter a start port from 1 to 65535.` The probe is not called. |
| End is not an integer from 1 to 65535 | `Enter an end port from 1 to 65535.` The probe is not called. |
| Start is greater than end | `Start port must be at most the end port.` The probe is not called. |
| The host cannot be reached | `The host could not be reached.` |
| Success with zero open ports | `No open ports.` |
| Success with one open port | `1 open port.` |
| Success with N open ports | `N open ports.` |
| Success that cannot be saved | `Settings could not be saved.` |

A closed port or a per-port timeout is not a scan failure.

## Testing

`tests/Toolkit.Core.Tests/PortScanServiceTests.cs` covers `PortScanService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `LastScanHost`. There is no app test project. The view model is not unit tested. Tests never call `WindowsPortProbe`.

The fake probe records each host, port, and timeout it was asked to probe, and returns a fixed result or a per-port result.

- `""` and `"   "` fail with `Enter a host.` The probe is not called.
- `"::1"` fails with `Enter a hostname or IPv4 address.` The probe is not called.
- Start `"0"`, `"65536"`, and `"abc"` fail with `Enter a start port from 1 to 65535.` The probe is not called.
- End `"0"`, `"65536"`, and `"abc"` fail with `Enter an end port from 1 to 65535.` The probe is not called.
- Start `"80"` and end `"79"` fail with `Start port must be at most the end port.` The probe is not called.
- A trimmed host `127.0.0.1` and a hostname `localhost` each reach the probe with timeout `1_000`.
- A fake that reports ports 80 and 443 open in the range 79 to 443 returns `80` then `443`.
- A fake that reports every port closed succeeds with an empty list.
- A fake that fails a probe surfaces `The host could not be reached.`
- `LastScanHost` round-trips. A null loads as `""`.

The view is checked by hand. Select Port Scanner. Enter `127.0.0.1`, leave start `1` and end `1024`, and Scan. The status line is one of the three success forms. Close and reopen the tool (or restart the app) and confirm the host is still `127.0.0.1` and the range is again `1` and `1024`. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
