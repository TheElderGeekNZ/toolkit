# System resource dashboard

Date: 2026-12-22
Status: Draft

## Purpose

Add one tool that shows the current CPU, memory, disk, and network readings, and a one-minute graph for each.

This is F003 from the backlog. The first version samples while the tool is open and draws four graphs. It does not raise alerts, keep history after the tool closes, or split the readings by disk or network adapter.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the counter snapshot, the point math, and the 60-point history. `Toolkit.App` owns the view and the only code that reads Windows.
- There is no new package. The assembly version stays `0.1.0`. `System.Diagnostics.PerformanceCounter` and `System.Net.NetworkInformation` are already in the current references.
- Tests pass fake snapshots. They never read live counters, and they never call `WindowsResourceProbe`.
- A sample is taken once a second, only while System Resource Dashboard is the open tool. Leaving the tool stops the timer and drops the history and the previous snapshot.
- The first snapshot is stored and does not add a point. Each later snapshot is compared with the previous one.
- History keeps the last 60 points. The oldest point is dropped when a 61st point arrives.
- CPU and memory are percents of the whole machine. Disk is the total of read and write bytes per second. Network is the total of sent and received bytes per second, excluding the loopback adapter.
- CPU and memory graphs use a fixed scale from 0 to 100. Disk and network graphs use 0 through the highest point currently in that graph.
- A failed Windows read shows `The resource sample could not be read.` The graphs stay unchanged, the previous snapshot stays, and the timer tries again one second later. Toolkit does not elevate.
- A counter that goes backwards, or a pair of snapshots with no elapsed time, drops that interval. The new snapshot becomes the baseline. That is not an error.
- Settings do not remember anything for this tool.
- Alerts, per-disk graphs, per-adapter graphs, a history longer than 60 points, and sampling while another tool is open are out of scope.

## Scope

In:

- Sidebar entry `resources` / System Resource Dashboard, after Startup and Services.
- Four rows, in order: CPU, Memory, Disk, Network. Each row has the name, the current value, and a line of up to 60 points.
- A one-second sample while the tool is open.
- The status line.

Out:

- Alerts.
- A history that survives leaving the tool.
- Sampling while another tool is open.
- A Refresh button.
- Separate lines for each disk or each network adapter.
- Free disk space.
- A new package.
- A settings field.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record ResourceCounters(
    long CpuIdle,
    long CpuKernel,
    long CpuUser,
    long MemoryUsed,
    long MemoryTotal,
    long DiskBytes,
    long NetworkBytes,
    long TimestampTicks);

public sealed record ResourcePoint(
    double CpuPercent,
    double MemoryPercent,
    double DiskBytesPerSecond,
    double NetworkBytesPerSecond);

public sealed record ResourceUpdate(ResourcePoint? Point, string? Error)
{
    public bool Ok => Error is null;
    public bool Skip => Point is null && Error is null;
}

public static class ResourceHistory
{
    public const int Capacity = 60;

    public static ResourceUpdate Next(ResourceCounters previous, ResourceCounters current);
    public static IReadOnlyList<ResourcePoint> Append(IReadOnlyList<ResourcePoint> history, ResourcePoint point);
}
```

`TimestampTicks` are `Stopwatch.GetTimestamp()` values. Elapsed seconds are `(current.TimestampTicks - previous.TimestampTicks) / (double)Stopwatch.Frequency`.

`CpuKernel` includes idle time, matching `GetSystemTimes`. CPU percent is `100 * (totalDelta - idleDelta) / totalDelta`, where `totalDelta` is the change in `CpuKernel + CpuUser` and `idleDelta` is the change in `CpuIdle`. The result is clamped to 0 through 100.

Memory percent is `100 * MemoryUsed / MemoryTotal`, clamped to 0 through 100. `MemoryTotal <= 0` makes `Next` fail with `The resource sample could not be read.`

Disk bytes per second are the change in `DiskBytes` divided by elapsed seconds. Network bytes per second are the change in `NetworkBytes` divided by elapsed seconds.

`Next` returns a skip (`Point` null and `Error` null) when elapsed seconds are less than or equal to 0, when `totalDelta` is less than or equal to 0, or when `idleDelta`, `DiskBytes`, or `NetworkBytes` moves backwards. A skip does not change the caller's previous snapshot until the caller stores the new snapshot itself. The view stores the new snapshot after a skip.

`Next` returns a point when the interval is usable. `Append` adds that point and, while the list has more than 60 points, removes index 0.

`Toolkit.App` adds:

```csharp
public interface IResourceProbe
{
    CoreResult<ResourceCounters> Read();
}

public sealed class WindowsResourceProbe : IResourceProbe
{
    public CoreResult<ResourceCounters> Read();
}
```

`WindowsResourceProbe.Read` fills one snapshot:

| Field | Source |
| --- | --- |
| `CpuIdle`, `CpuKernel`, `CpuUser` | `GetSystemTimes`, in 100-nanosecond units |
| `MemoryUsed`, `MemoryTotal` | `GlobalMemoryStatusEx`, total physical minus available physical, and total physical |
| `DiskBytes` | Raw cumulative value of `PhysicalDisk(_Total)\Disk Read Bytes/sec` plus the raw cumulative value of `PhysicalDisk(_Total)\Disk Write Bytes/sec`. Use the counter raw value, not its formatted per-second value. |
| `NetworkBytes` | `BytesReceived + BytesSent` for every `NetworkInterface` whose type is not `Loopback` |
| `TimestampTicks` | `Stopwatch.GetTimestamp()` |

An interface whose statistics cannot be read is skipped. If the CPU, memory, or disk counters cannot be read, `Read` fails with `The resource sample could not be read.` A failure does not escape as an exception.

`Toolkit.App` also adds `ResourceToolModule`, `ResourceViewModel`, and `ResourceView` in `Toolkit.App.Tools.Resources`. The module id is `resources` and the title is `System Resource Dashboard`.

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

## Data flow

Opening the tool starts a one-second timer and takes a sample immediately. That first sample is stored and adds no point. The status is `Collecting.`

Each later tick reads the probe on a background thread. A busy flag ignores a tick that arrives while a read is still running. A sample that finishes after the tool has closed is ignored.

A successful `Next` that returns a point appends it, shows that point's values, and sets the status to `{n} samples.` A skip stores the new snapshot, leaves the points and the current values unchanged, and leaves the status at `Collecting.` or `{n} samples.`

Closing the tool, or selecting another tool, stops the timer and drops the history and the snapshot. The next visit starts at `Collecting.`

The current CPU and memory text is the nearest whole percent, with halves rounded away from zero, then a `%` sign. Disk and network text uses 1024-based units, an invariant decimal point, and halves rounded away from zero:

| Bytes per second | Text |
| --- | --- |
| 0 through 1023 | `{n} B/s`, whole number, halves away from zero |
| 1024 through 1,048,575 | `{n} KB/s`, one decimal |
| 1,048,576 through 1,073,741,823 | `{n} MB/s`, one decimal |
| 1,073,741,824 and above | `{n} GB/s`, one decimal |

The graph keeps the unrounded values. CPU and memory lines are drawn from 0 at the bottom to 100 at the top. Disk and network lines are drawn from 0 to the highest value in that line. When that highest value is 0, the line stays on the bottom. Each point uses one of 60 equal slots. The oldest point is the leftmost slot. Fewer than 60 points fill from the left and leave the right slots empty.

## Error handling

Expected failures return a `CoreResult` or a `ResourceUpdate` and do not throw. The window stays open. An exception that still escapes the background read is shown as that exception's message.

| Condition | Result |
| --- | --- |
| First snapshot stored | `Collecting.` No point is added. |
| A point is added | `{n} samples.` The four current values update. |
| The Windows read fails | `The resource sample could not be read.` Graphs and the previous snapshot stay. |
| `MemoryTotal` is less than or equal to 0 | `The resource sample could not be read.` Graphs and the previous snapshot stay. |
| Elapsed time is less than or equal to 0 | Skip. The new snapshot is stored. Graphs stay. |
| CPU total does not advance | Skip. The new snapshot is stored. Graphs stay. |
| CPU idle, disk bytes, or network bytes move backwards | Skip. The new snapshot is stored. Graphs stay. |
| A sample finishes after the tool closes | Ignored. |

## Testing

`tests/Toolkit.Core.Tests/ResourceHistoryTests.cs` covers `ResourceHistory`. There is no app test project. The view model and `WindowsResourceProbe` are not unit tested. Tests never read live counters.

- A one-second interval with a known CPU delta, memory use, disk delta, and network delta returns those percents and bytes per second.
- CPU percent above 100 is clamped to 100. CPU idle greater than the total clamps the percent to 0.
- Memory percent above 100 is clamped to 100.
- `MemoryTotal` of 0 returns `The resource sample could not be read.` and no point.
- A disk counter that decreases returns a skip.
- A timestamp that does not advance returns a skip.
- `Append` of a 61st point keeps 60 points and drops the oldest.

The view is checked by hand. Select System Resource Dashboard. Confirm the status is `Collecting.` Within a few seconds the status becomes `1 samples.` and then a higher count, and all four rows show a value. Leave the tool, come back, and confirm the status is `Collecting.` again. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
