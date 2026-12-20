# Ping

Date: 2026-12-20
Status: Draft

## Purpose

Add one tool that pings a host and traces the hop path to that host.

This is F019 from the backlog. The first version is ping and traceroute, not a continuous monitor.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns host checks, the ping run, the traceroute run, and `IPingProbe`. `Toolkit.App` owns the view and the real ICMP send.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass a fake probe. They never send ICMP, and they never call `WindowsPingProbe`.
- `WindowsPingProbe` is the only type that uses `System.Net.NetworkInformation.Ping`.
- The host is trimmed before validation and before it is probed. A host is blank when the trimmed text is empty.
- A host is accepted when it is an IPv4 address or a DNS host name. An IPv6 address is rejected. `Uri.CheckHostName` is the check: `IPv4` and `Dns` are accepted; `IPv6` and `Unknown` are rejected.
- Ping sends 4 probes. Traceroute sends one probe per hop, up to 30 hops.
- The timeout is fixed at 4_000 milliseconds per probe.
- A timed-out ping reply or traceroute hop is not a run failure. That row is marked timed out.
- If the host cannot be resolved, or the probe reports that the host cannot be reached, the run fails.
- Settings remember the last host only.
- Ping and Trace run off the UI thread, using the same busy-flag pattern as DNS Lookup. Only one of the two runs at a time.
- Continuous ping and reverse-DNS names for hops are out of scope.

## Scope

In:

- Sidebar entry `ping` / Ping, after Port Scanner.
- Host, Ping, Trace, a result list, and the status line.
- Remembering the last host.
- Four ping replies, traceroute up to 30 hops, one probe per hop, and a 4 second timeout.

Out:

- Continuous ping until Stop.
- Three probes per hop.
- IPv6.
- Showing hop host names.
- Saving anything other than the last host.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record PingEcho(
    string Address,
    long RoundtripMilliseconds,
    bool TimedOut,
    bool Reached);

public sealed record TraceHop(
    int Hop,
    string Address,
    long RoundtripMilliseconds,
    bool TimedOut);

public interface IPingProbe
{
    CoreResult<PingEcho> Send(string host, int ttl, int timeoutMilliseconds);
}

public static class PingService
{
    public static CoreResult<IReadOnlyList<PingEcho>> Ping(IPingProbe probe, string host);
    public static CoreResult<IReadOnlyList<TraceHop>> Trace(IPingProbe probe, string host);
}
```

`Ping` and `Trace` trim `host`. When the trimmed host is empty, they fail with `Enter a host.` and do not call the probe. When `Uri.CheckHostName` is not `IPv4` or `Dns`, they fail with `Enter a hostname or IPv4 address.` and do not call the probe.

`Ping` calls `Send` 4 times with the trimmed host, ttl `128`, and timeout `4_000`. The four echoes are returned in send order. A failed `Send` fails the whole ping with `The host could not be reached.` A timed-out echo is kept.

`Trace` calls `Send` with ttl `1`, then `2`, and so on, up to ttl `30`, timeout `4_000`. Each result becomes a `TraceHop` whose `Hop` is that ttl. A timed-out probe is a hop with `TimedOut` true. When `Reached` is true, traceroute stops after that hop. If hop 30 never has `Reached` true, traceroute succeeds with 30 hops. A failed `Send` fails the whole trace with `The host could not be reached.`

`SettingsDocument` gains `LastPingHost`. It defaults to `""`. The JSON name is `lastPingHost`. A null loads as `""`.

`Toolkit.App` adds `WindowsPingProbe`:

```csharp
public sealed class WindowsPingProbe : IPingProbe
{
    public CoreResult<PingEcho> Send(string host, int ttl, int timeoutMilliseconds);
}
```

`Send` uses `Ping` with the given ttl and timeout. `IPStatus.Success` is `Reached` true and `TimedOut` false. `IPStatus.TtlExpired` is `Reached` false and `TimedOut` false, with the hop address. `IPStatus.TimedOut` is `TimedOut` true and `Reached` false. A resolve failure or another status that means the host cannot be reached returns `The host could not be reached.` Failures do not escape `Send` as exceptions.

`Toolkit.App` also adds `PingToolModule`, `PingViewModel`, and `PingView`. The module id is `ping` and the title is `Ping`. The view has the host, Ping, Trace, the result list, and the status line. Enter in the host box runs Ping.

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

## Data flow

Opening the tool restores the saved host. The list is empty. The status line is empty. Nothing is sent.

Changing the host does not clear a previous list by itself.

Ping or Trace clears the list and the status line, then runs the matching `PingService` method through `WindowsPingProbe` on a background thread. A busy flag ignores a second Ping or Trace while one is in flight.

A successful ping shows one row per reply: the address and the round-trip milliseconds, or `*` when that reply timed out. The status is `4 replies.` A successful ping saves the trimmed host to `LastPingHost`.

A successful trace shows one row per hop: the hop number, the address or `*`, and the round-trip milliseconds. When the destination was reached at hop H, the status is `Reached in H hops.`, or `Reached in 1 hop.` when H is 1. When all 30 hops finish without reaching the destination, the status is `Stopped at 30 hops.` A successful trace saves the trimmed host to `LastPingHost`.

A failed run clears the list, shows the error on the status line, and does not change the saved host.

A successful run that cannot be written still shows the rows. The status becomes `Settings could not be saved.`

Round-trip times are decimal digits with no thousands separator.

## Error handling

Expected failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes the background work is shown as that exception's message through the same post path DNS Lookup uses.

| Condition | Result |
| --- | --- |
| Host is empty after trim | `Enter a host.` The probe is not called. |
| Host is not an IPv4 address or DNS name | `Enter a hostname or IPv4 address.` The probe is not called. |
| The host cannot be reached | `The host could not be reached.` |
| Ping succeeds | `4 replies.` |
| Trace reaches the destination at hop 1 | `Reached in 1 hop.` |
| Trace reaches the destination at hop H greater than 1 | `Reached in H hops.` |
| Trace uses 30 hops without reaching the destination | `Stopped at 30 hops.` |
| Success that cannot be saved | `Settings could not be saved.` |

A timed-out reply or hop is not a run failure.

## Testing

`tests/Toolkit.Core.Tests/PingServiceTests.cs` covers `PingService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `LastPingHost`. There is no app test project. The view model is not unit tested. Tests never call `WindowsPingProbe`.

The fake probe records each host, ttl, and timeout it was asked to send, and returns a fixed sequence of results.

- `""` and `"   "` fail with `Enter a host.` The probe is not called.
- `"::1"` fails with `Enter a hostname or IPv4 address.` The probe is not called.
- A trimmed host `127.0.0.1` and a hostname `localhost` each reach Ping with timeout `4_000` and four sends.
- A fake that returns four successful echoes produces four rows in send order.
- A fake that times out the second ping reply still succeeds, and that row is timed out.
- A fake that fails a send surfaces `The host could not be reached.`
- Trace stops when the fake reports `Reached` true. Hop numbers start at 1.
- Trace that never reports `Reached` returns 30 hops.
- A timed-out hop is kept as a timed-out row.
- `LastPingHost` round-trips. A null loads as `""`.

The view is checked by hand. Select Ping. Enter `127.0.0.1` and Ping. Four reply rows appear and the status is `4 replies.` Then Trace `127.0.0.1`. At least hop 1 appears. Close and reopen the tool (or restart the app) and confirm the host is still `127.0.0.1`. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
