# System Resource Dashboard Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that shows current CPU, memory, disk, and network readings and a one-minute graph for each.

**Architecture:** `ResourceHistory` in `Toolkit.Core` turns two counter snapshots into one point and keeps the last 60 points. `WindowsResourceProbe` in `Toolkit.App` is the only type that reads Windows. The view samples once a second while it is open, on a background thread, and drops the history when it closes.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `kernel32.dll`, `pdh.dll`, `System.Net.NetworkInformation`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns the counter snapshot, the point math, and the 60-point history. `Toolkit.App` owns the view and the only code that reads Windows.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass fake snapshots. They never read live counters, and they never call `WindowsResourceProbe`.
- A sample is taken once a second, only while System Resource Dashboard is the open tool. Leaving the tool stops the timer and drops the history and the previous snapshot.
- The first snapshot is stored and does not add a point. Each later snapshot is compared with the previous one.
- History keeps the last 60 points. The oldest point is dropped when a 61st point arrives.
- CPU and memory are percents of the whole machine. Disk is the total of read and write bytes per second. Network is the total of sent and received bytes per second, excluding the loopback adapter.
- CPU and memory graphs use a fixed scale from 0 to 100. Disk and network graphs use 0 through the highest point currently in that graph.
- A failed Windows read shows `The resource sample could not be read.` The graphs stay unchanged, the previous snapshot stays, and the timer tries again one second later. Toolkit does not elevate.
- A counter that goes backwards, or a pair of snapshots with no elapsed time, drops that interval. The new snapshot becomes the baseline. That is not an error.
- Settings do not remember anything for this tool.
- `System.Diagnostics.PerformanceCounter` is not in the `net10.0-windows` reference assemblies. Adding its NuGet package would be a new package. `WindowsResourceProbe` reads the PhysicalDisk raw counters through `pdh.dll`.
- Sidebar entry `resources` / System Resource Dashboard, after Startup and Services.
- Read failure, and `MemoryTotal <= 0`: `The resource sample could not be read.`
- Before the first point: `Collecting.`
- After a point is added: `{n} samples.`
- An exception that escapes the background read is shown as that exception's message.
- Work on branch `cursor/system-resources-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/ResourceCounters.cs` — one snapshot
- Create: `src/Toolkit.Core/ResourcePoint.cs` — one computed sample
- Create: `src/Toolkit.Core/ResourceUpdate.cs` — a point, a skip, or a failure
- Create: `src/Toolkit.Core/ResourceHistory.cs` — `Next` and `Append`
- Create: `tests/Toolkit.Core.Tests/ResourceHistoryTests.cs`
- Create: `src/Toolkit.App/Tools/Resources/IResourceProbe.cs`
- Create: `src/Toolkit.App/Tools/Resources/WindowsResourceProbe.cs`
- Create: `src/Toolkit.App/Tools/Resources/ResourceViewModel.cs`
- Create: `src/Toolkit.App/Tools/Resources/ResourceView.xaml`
- Create: `src/Toolkit.App/Tools/Resources/ResourceView.xaml.cs`
- Create: `src/Toolkit.App/Tools/Resources/ResourceToolModule.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Startup and Services

The WPF folder is `Tools/Resources` and the namespace is `Toolkit.App.Tools.Resources`. The view model and `WindowsResourceProbe` are not unit tested.

---

### Task 1: Resource history

**Files:**
- Create: `src/Toolkit.Core/ResourceCounters.cs`
- Create: `src/Toolkit.Core/ResourcePoint.cs`
- Create: `src/Toolkit.Core/ResourceUpdate.cs`
- Create: `src/Toolkit.Core/ResourceHistory.cs`
- Test: `tests/Toolkit.Core.Tests/ResourceHistoryTests.cs`

**Interfaces:**
- Consumes: nothing
- Produces: `ResourceCounters`, `ResourcePoint`, `ResourceUpdate`, `ResourceHistory.Capacity`, `ResourceHistory.Next(ResourceCounters previous, ResourceCounters current)`, `ResourceHistory.Append(IReadOnlyList<ResourcePoint> history, ResourcePoint point)`

`TimestampTicks` are `Stopwatch.GetTimestamp()` values. Elapsed seconds are `(current.TimestampTicks - previous.TimestampTicks) / (double)Stopwatch.Frequency`.

`CpuKernel` includes idle time. CPU percent is `100 * (totalDelta - idleDelta) / totalDelta`, where `totalDelta` is the change in `CpuKernel + CpuUser` and `idleDelta` is the change in `CpuIdle`. Clamp that percent to 0 through 100. Idle greater than the total clamps to 0.

Memory percent is `100 * MemoryUsed / MemoryTotal`, clamped to 0 through 100.

Check order in `Next`:

1. Elapsed seconds `<= 0` returns a skip.
2. `MemoryTotal <= 0` returns `The resource sample could not be read.` and no point. Do not treat this as a skip.
3. `totalDelta <= 0`, or idle, disk, or network moving backwards, returns a skip.
4. Otherwise return one point. Disk bytes per second are the disk change divided by elapsed seconds. Network bytes per second are the network change divided by elapsed seconds.

A backwards idle is a skip, so that path does not reach the 100 clamp. The clamp still guards a computed percent outside 0 through 100.

- [ ] **Step 1: Write the failing tests**

Create `tests/Toolkit.Core.Tests/ResourceHistoryTests.cs`:

```csharp
using System.Diagnostics;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ResourceHistoryTests
{
    private static long Second => Stopwatch.Frequency;

    private static ResourceCounters Sample(
        long idle,
        long kernel,
        long user,
        long used,
        long total,
        long disk,
        long network,
        long ticks) =>
        new(idle, kernel, user, used, total, disk, network, ticks);

    [Fact]
    public void One_second_interval_returns_percents_and_byte_rates()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 0, 100, 0, 0, 0),
            Sample(25, 75, 25, 40, 100, 2048, 1024, Second));

        Assert.True(update.Ok);
        Assert.False(update.Skip);
        Assert.Equal(75, update.Point!.CpuPercent);
        Assert.Equal(40, update.Point.MemoryPercent);
        Assert.Equal(2048, update.Point.DiskBytesPerSecond);
        Assert.Equal(1024, update.Point.NetworkBytesPerSecond);
    }

    [Fact]
    public void A_two_second_gap_halves_the_byte_rate()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 50, 100, 0, 0, 0),
            Sample(0, 50, 50, 50, 100, 2048, 1024, Second * 2));

        Assert.True(update.Ok);
        Assert.Equal(1024, update.Point!.DiskBytesPerSecond);
        Assert.Equal(512, update.Point.NetworkBytesPerSecond);
    }

    [Fact]
    public void Cpu_idle_above_the_total_clamps_to_zero()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 10, 100, 0, 0, 0),
            Sample(150, 50, 50, 10, 100, 0, 0, Second));

        Assert.True(update.Ok);
        Assert.Equal(0, update.Point!.CpuPercent);
    }

    [Fact]
    public void Memory_above_100_clamps_to_100_and_below_zero_clamps_to_zero()
    {
        var high = ResourceHistory.Next(
            Sample(0, 0, 0, 0, 100, 0, 0, 0),
            Sample(0, 50, 50, 150, 100, 0, 0, Second));
        var low = ResourceHistory.Next(
            Sample(0, 0, 0, 0, 100, 0, 0, 0),
            Sample(0, 50, 50, -5, 100, 0, 0, Second));

        Assert.Equal(100, high.Point!.MemoryPercent);
        Assert.Equal(0, low.Point!.MemoryPercent);
    }

    [Fact]
    public void Memory_total_zero_fails_without_a_point()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 0, 100, 0, 0, 0),
            Sample(0, 50, 50, 0, 0, 10, 10, Second));

        Assert.False(update.Ok);
        Assert.False(update.Skip);
        Assert.Null(update.Point);
        Assert.Equal("The resource sample could not be read.", update.Error);
    }

    [Fact]
    public void Disk_moving_backwards_skips()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 10, 100, 50, 0, 0),
            Sample(0, 50, 50, 10, 100, 40, 10, Second));

        Assert.True(update.Skip);
        Assert.Null(update.Point);
        Assert.Null(update.Error);
    }

    [Fact]
    public void Network_moving_backwards_skips()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 10, 100, 0, 50, 0),
            Sample(0, 50, 50, 10, 100, 10, 40, Second));

        Assert.True(update.Skip);
    }

    [Fact]
    public void Idle_moving_backwards_skips()
    {
        var update = ResourceHistory.Next(
            Sample(100, 100, 0, 10, 100, 0, 0, 0),
            Sample(0, 200, 0, 10, 100, 10, 10, Second));

        Assert.True(update.Skip);
    }

    [Fact]
    public void Cpu_total_that_does_not_advance_skips()
    {
        var update = ResourceHistory.Next(
            Sample(10, 20, 20, 10, 100, 0, 0, 0),
            Sample(10, 20, 20, 10, 100, 10, 10, Second));

        Assert.True(update.Skip);
    }

    [Fact]
    public void A_timestamp_that_does_not_advance_skips()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 10, 100, 0, 0, Second),
            Sample(0, 50, 50, 10, 100, 10, 10, Second));

        Assert.True(update.Skip);
    }

    [Fact]
    public void Append_keeps_60_points_and_drops_the_oldest()
    {
        IReadOnlyList<ResourcePoint> history = [];
        for (var i = 0; i < 61; i++)
            history = ResourceHistory.Append(history, new ResourcePoint(i, 0, 0, 0));

        Assert.Equal(ResourceHistory.Capacity, history.Count);
        Assert.Equal(60, history.Count);
        Assert.Equal(1, history[0].CpuPercent);
        Assert.Equal(60, history[^1].CpuPercent);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter ResourceHistoryTests`

Expected: FAIL because `ResourceHistory` does not exist.

- [ ] **Step 3: Write the minimal implementation**

Create `src/Toolkit.Core/ResourceCounters.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ResourceCounters(
    long CpuIdle,
    long CpuKernel,
    long CpuUser,
    long MemoryUsed,
    long MemoryTotal,
    long DiskBytes,
    long NetworkBytes,
    long TimestampTicks);
```

Create `src/Toolkit.Core/ResourcePoint.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ResourcePoint(
    double CpuPercent,
    double MemoryPercent,
    double DiskBytesPerSecond,
    double NetworkBytesPerSecond);
```

Create `src/Toolkit.Core/ResourceUpdate.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ResourceUpdate(ResourcePoint? Point, string? Error)
{
    public bool Ok => Error is null;
    public bool Skip => Point is null && Error is null;
}
```

Create `src/Toolkit.Core/ResourceHistory.cs`:

```csharp
using System.Diagnostics;

namespace Toolkit.Core;

public static class ResourceHistory
{
    public const int Capacity = 60;

    public static ResourceUpdate Next(ResourceCounters previous, ResourceCounters current)
    {
        var elapsed = (current.TimestampTicks - previous.TimestampTicks) / (double)Stopwatch.Frequency;
        if (elapsed <= 0)
            return new ResourceUpdate(null, null);
        if (current.MemoryTotal <= 0)
            return new ResourceUpdate(null, "The resource sample could not be read.");

        var totalDelta = (current.CpuKernel + current.CpuUser) - (previous.CpuKernel + previous.CpuUser);
        var idleDelta = current.CpuIdle - previous.CpuIdle;
        var diskDelta = current.DiskBytes - previous.DiskBytes;
        var networkDelta = current.NetworkBytes - previous.NetworkBytes;
        if (totalDelta <= 0 || idleDelta < 0 || diskDelta < 0 || networkDelta < 0)
            return new ResourceUpdate(null, null);

        var cpu = 100.0 * (totalDelta - idleDelta) / totalDelta;
        if (cpu < 0)
            cpu = 0;
        if (cpu > 100)
            cpu = 100;

        var memory = 100.0 * current.MemoryUsed / current.MemoryTotal;
        if (memory < 0)
            memory = 0;
        if (memory > 100)
            memory = 100;

        return new ResourceUpdate(
            new ResourcePoint(cpu, memory, diskDelta / elapsed, networkDelta / elapsed),
            null);
    }

    public static IReadOnlyList<ResourcePoint> Append(IReadOnlyList<ResourcePoint> history, ResourcePoint point)
    {
        var next = new List<ResourcePoint>(history.Count + 1);
        next.AddRange(history);
        next.Add(point);
        while (next.Count > Capacity)
            next.RemoveAt(0);
        return next;
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter ResourceHistoryTests`

Expected: PASS, 11 tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME="Mark Winther"
$env:GIT_COMMITTER_NAME="Mark Winther"
$env:GIT_AUTHOR_EMAIL="3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_EMAIL="3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/ResourceCounters.cs src/Toolkit.Core/ResourcePoint.cs src/Toolkit.Core/ResourceUpdate.cs src/Toolkit.Core/ResourceHistory.cs tests/Toolkit.Core.Tests/ResourceHistoryTests.cs
git commit -m "feat: add resource history math"
```

---

### Task 2: Windows probe and dashboard view

**Files:**
- Create: `src/Toolkit.App/Tools/Resources/IResourceProbe.cs`
- Create: `src/Toolkit.App/Tools/Resources/WindowsResourceProbe.cs`
- Create: `src/Toolkit.App/Tools/Resources/ResourceViewModel.cs`
- Create: `src/Toolkit.App/Tools/Resources/ResourceView.xaml`
- Create: `src/Toolkit.App/Tools/Resources/ResourceView.xaml.cs`
- Create: `src/Toolkit.App/Tools/Resources/ResourceToolModule.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `ResourceCounters`, `ResourcePoint`, `ResourceUpdate`, `ResourceHistory.Next`, `ResourceHistory.Append`, `ResourceHistory.Capacity`, `CoreResult<T>`, `IToolModule`, `ViewModelBase`, `SettingsDocument`, `ISettingsStore`
- Produces: `IResourceProbe.Read`, `WindowsResourceProbe`, `ResourceViewModel.Start`, `ResourceViewModel.Stop`, `ResourceToolModule` with id `resources` and title `System Resource Dashboard`

There is no app test project. This task is checked by building and by the manual view check.

- [ ] **Step 1: Add the probe**

Create `src/Toolkit.App/Tools/Resources/IResourceProbe.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.Resources;

public interface IResourceProbe
{
    CoreResult<ResourceCounters> Read();
}
```

Create `src/Toolkit.App/Tools/Resources/WindowsResourceProbe.cs`:

```csharp
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Toolkit.Core;

namespace Toolkit.App.Tools.Resources;

public sealed class WindowsResourceProbe : IResourceProbe
{
    public CoreResult<ResourceCounters> Read()
    {
        try
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user))
                return CoreResult<ResourceCounters>.Fail("The resource sample could not be read.");

            var memory = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (!GlobalMemoryStatusEx(ref memory))
                return CoreResult<ResourceCounters>.Fail("The resource sample could not be read.");

            var disk = ReadDiskBytes();
            if (disk is null)
                return CoreResult<ResourceCounters>.Fail("The resource sample could not be read.");

            return CoreResult<ResourceCounters>.Success(new ResourceCounters(
                FileTimeToLong(idle),
                FileTimeToLong(kernel),
                FileTimeToLong(user),
                (long)(memory.TotalPhys - memory.AvailPhys),
                (long)memory.TotalPhys,
                disk.Value,
                ReadNetworkBytes(),
                Stopwatch.GetTimestamp()));
        }
        catch (Exception)
        {
            return CoreResult<ResourceCounters>.Fail("The resource sample could not be read.");
        }
    }

    private static long? ReadDiskBytes()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out var query) != 0)
            return null;
        try
        {
            if (PdhAddEnglishCounter(query, @"\PhysicalDisk(_Total)\Disk Read Bytes/sec", IntPtr.Zero, out var read) != 0)
                return null;
            if (PdhAddEnglishCounter(query, @"\PhysicalDisk(_Total)\Disk Write Bytes/sec", IntPtr.Zero, out var write) != 0)
                return null;
            if (PdhCollectQueryData(query) != 0)
                return null;
            if (PdhGetRawCounterValue(read, out _, out var readRaw) != 0)
                return null;
            if (PdhGetRawCounterValue(write, out _, out var writeRaw) != 0)
                return null;
            return readRaw.FirstValue + writeRaw.FirstValue;
        }
        finally
        {
            PdhCloseQuery(query);
        }
    }

    private static long ReadNetworkBytes()
    {
        long total = 0;
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;
            try
            {
                var stats = nic.GetIPStatistics();
                total += stats.BytesReceived;
                total += stats.BytesSent;
            }
            catch (NetworkInformationException)
            {
            }
        }

        return total;
    }

    private static long FileTimeToLong(FileTime value) => ((long)value.High << 32) | value.Low;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhFileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhRawCounter
    {
        public uint CStatus;
        public PdhFileTime TimeStamp;
        public long FirstValue;
        public long SecondValue;
        public uint MultiCount;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetRawCounterValue(IntPtr counter, out uint counterType, out PdhRawCounter value);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
```

Use the counter raw `FirstValue`, not a formatted per-second value. `PdhGetRawCounterValue` fills that field after one `PdhCollectQueryData`.

- [ ] **Step 2: Add the view model**

Create `src/Toolkit.App/Tools/Resources/ResourceViewModel.cs`:

```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Resources;

public sealed class ResourceViewModel : ViewModelBase
{
    public const double GraphWidth = 360;
    public const double GraphHeight = 72;

    private readonly IResourceProbe _probe;
    private readonly DispatcherTimer _timer;
    private ResourceCounters? _previous;
    private IReadOnlyList<ResourcePoint> _points = [];
    private int _busy;
    private int _generation;
    private string _cpuText = "";
    private string _memoryText = "";
    private string _diskText = "";
    private string _networkText = "";
    private PointCollection _cpuLine = new();
    private PointCollection _memoryLine = new();
    private PointCollection _diskLine = new();
    private PointCollection _networkLine = new();

    public ResourceViewModel(SettingsDocument settings, ISettingsStore store, IResourceProbe probe)
    {
        _ = settings;
        _ = store;
        _probe = probe;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Sample();
        Status = "Collecting.";
    }

    public string CpuText { get => _cpuText; private set => Set(ref _cpuText, value); }
    public string MemoryText { get => _memoryText; private set => Set(ref _memoryText, value); }
    public string DiskText { get => _diskText; private set => Set(ref _diskText, value); }
    public string NetworkText { get => _networkText; private set => Set(ref _networkText, value); }
    public PointCollection CpuLine { get => _cpuLine; private set => Set(ref _cpuLine, value); }
    public PointCollection MemoryLine { get => _memoryLine; private set => Set(ref _memoryLine, value); }
    public PointCollection DiskLine { get => _diskLine; private set => Set(ref _diskLine, value); }
    public PointCollection NetworkLine { get => _networkLine; private set => Set(ref _networkLine, value); }

    public void Start()
    {
        if (_timer.IsEnabled)
            return;
        Status = "Collecting.";
        Sample();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        Interlocked.Increment(ref _generation);
        Interlocked.Exchange(ref _busy, 0);
        _previous = null;
        _points = [];
        CpuText = "";
        MemoryText = "";
        DiskText = "";
        NetworkText = "";
        CpuLine = new PointCollection();
        MemoryLine = new PointCollection();
        DiskLine = new PointCollection();
        NetworkLine = new PointCollection();
        Status = "Collecting.";
    }

    private void Sample()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        var generation = _generation;
        Task.Run(() =>
        {
            CoreResult<ResourceCounters> read;
            try
            {
                read = _probe.Read();
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    if (generation != _generation)
                        return;
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
                return;
            }

            Post(() =>
            {
                if (generation != _generation)
                    return;
                Apply(read);
                Interlocked.Exchange(ref _busy, 0);
            });
        });
    }

    private void Apply(CoreResult<ResourceCounters> read)
    {
        if (!read.Ok || read.Value is null)
        {
            Status = read.Error ?? "The resource sample could not be read.";
            return;
        }

        if (_previous is null)
        {
            _previous = read.Value;
            Status = "Collecting.";
            return;
        }

        var update = ResourceHistory.Next(_previous, read.Value);
        if (!update.Ok)
        {
            Status = update.Error ?? "The resource sample could not be read.";
            return;
        }

        _previous = read.Value;
        if (update.Skip || update.Point is null)
            return;

        _points = ResourceHistory.Append(_points, update.Point);
        var point = update.Point;
        CpuText = Percent(point.CpuPercent);
        MemoryText = Percent(point.MemoryPercent);
        DiskText = Rate(point.DiskBytesPerSecond);
        NetworkText = Rate(point.NetworkBytesPerSecond);
        CpuLine = Line(_points.Select(item => item.CpuPercent).ToList(), 100);
        MemoryLine = Line(_points.Select(item => item.MemoryPercent).ToList(), 100);
        DiskLine = Line(_points.Select(item => item.DiskBytesPerSecond).ToList(), _points.Max(item => item.DiskBytesPerSecond));
        NetworkLine = Line(_points.Select(item => item.NetworkBytesPerSecond).ToList(), _points.Max(item => item.NetworkBytesPerSecond));
        Status = $"{_points.Count.ToString(CultureInfo.InvariantCulture)} samples.";
    }

    internal static string Percent(double value)
    {
        var rounded = Math.Round(value, 0, MidpointRounding.AwayFromZero);
        return rounded.ToString(CultureInfo.InvariantCulture) + "%";
    }

    internal static string Rate(double bytesPerSecond)
    {
        const double kilobyte = 1024;
        const double megabyte = 1024 * 1024;
        const double gigabyte = 1024d * 1024 * 1024;
        if (bytesPerSecond < kilobyte)
            return Math.Round(bytesPerSecond, 0, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture) + " B/s";
        if (bytesPerSecond < megabyte)
            return RoundOneDecimal(bytesPerSecond / kilobyte) + " KB/s";
        if (bytesPerSecond < gigabyte)
            return RoundOneDecimal(bytesPerSecond / megabyte) + " MB/s";
        return RoundOneDecimal(bytesPerSecond / gigabyte) + " GB/s";
    }

    private static string RoundOneDecimal(double value) =>
        Math.Round(value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture);

    internal static PointCollection Line(IReadOnlyList<double> values, double scaleMax)
    {
        var points = new PointCollection();
        var slot = GraphWidth / ResourceHistory.Capacity;
        for (var i = 0; i < values.Count && i < ResourceHistory.Capacity; i++)
        {
            double y = scaleMax <= 0
                ? GraphHeight
                : GraphHeight - (values[i] / scaleMax) * GraphHeight;
            if (y < 0)
                y = 0;
            if (y > GraphHeight)
                y = GraphHeight;
            points.Add(new Point(i * slot, y));
        }

        if (points.Count == 1)
            points.Add(new Point(slot, points[0].Y));
        return points;
    }

    private static void Post(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action);
    }
}
```

Percent text is the nearest whole number, halves away from zero, then `%`. Rate text uses 1024-based units, an invariant decimal point, and halves away from zero. `0` through `1023` is whole `B/s`. `1024` through `1048575` is one-decimal `KB/s`. `1048576` through `1073741823` is one-decimal `MB/s`. `1073741824` and above is one-decimal `GB/s`.

`Line` gives each point one of 60 slots. The oldest point is the leftmost slot. A scale of 0 draws every point on the bottom. One point also gets a second point one slot to the right at the same height so the segment is visible.

A failed read does not replace `_previous` or `_points`. A skip replaces `_previous` and leaves the texts, lines, and status unchanged. A `MemoryTotal <= 0` result from `Next` is a failure, so `_previous` stays. A sample whose generation no longer matches is ignored and does not clear `_busy`.

- [ ] **Step 3: Add the view and register the tool**

Create `src/Toolkit.App/Tools/Resources/ResourceView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Resources.ResourceView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <Grid>
      <Grid.RowDefinitions>
        <RowDefinition Height="*" />
        <RowDefinition Height="*" />
        <RowDefinition Height="*" />
        <RowDefinition Height="*" />
      </Grid.RowDefinitions>
      <DockPanel Margin="0,0,0,8">
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,4">
          <TextBlock Text="CPU" FontWeight="Bold" />
          <TextBlock Margin="12,0,0,0" Text="{Binding CpuText}" />
        </StackPanel>
        <Border BorderBrush="#FFCCCCCC" BorderThickness="1" Width="360" Height="72" HorizontalAlignment="Left">
          <Polyline Points="{Binding CpuLine}" Stroke="Black" StrokeThickness="1" />
        </Border>
      </DockPanel>
      <DockPanel Grid.Row="1" Margin="0,0,0,8">
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,4">
          <TextBlock Text="Memory" FontWeight="Bold" />
          <TextBlock Margin="12,0,0,0" Text="{Binding MemoryText}" />
        </StackPanel>
        <Border BorderBrush="#FFCCCCCC" BorderThickness="1" Width="360" Height="72" HorizontalAlignment="Left">
          <Polyline Points="{Binding MemoryLine}" Stroke="Black" StrokeThickness="1" />
        </Border>
      </DockPanel>
      <DockPanel Grid.Row="2" Margin="0,0,0,8">
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,4">
          <TextBlock Text="Disk" FontWeight="Bold" />
          <TextBlock Margin="12,0,0,0" Text="{Binding DiskText}" />
        </StackPanel>
        <Border BorderBrush="#FFCCCCCC" BorderThickness="1" Width="360" Height="72" HorizontalAlignment="Left">
          <Polyline Points="{Binding DiskLine}" Stroke="Black" StrokeThickness="1" />
        </Border>
      </DockPanel>
      <DockPanel Grid.Row="3">
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,4">
          <TextBlock Text="Network" FontWeight="Bold" />
          <TextBlock Margin="12,0,0,0" Text="{Binding NetworkText}" />
        </StackPanel>
        <Border BorderBrush="#FFCCCCCC" BorderThickness="1" Width="360" Height="72" HorizontalAlignment="Left">
          <Polyline Points="{Binding NetworkLine}" Stroke="Black" StrokeThickness="1" />
        </Border>
      </DockPanel>
    </Grid>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Resources/ResourceView.xaml.cs`:

```csharp
using System.Windows.Controls;

namespace Toolkit.App.Tools.Resources;

public partial class ResourceView : UserControl
{
    private readonly ResourceViewModel _model;

    public ResourceView(ResourceViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        Loaded += (_, _) => _model.Start();
        Unloaded += (_, _) => _model.Stop();
    }
}
```

Create `src/Toolkit.App/Tools/Resources/ResourceToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Resources;

public sealed class ResourceToolModule : IToolModule
{
    public string Id => "resources";
    public string Title => "System Resource Dashboard";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ResourceView(new ResourceViewModel(settings, store, new WindowsResourceProbe()));
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Resources;` and add `new ResourceToolModule()` as the last entry of `_modules`, after `new StartupToolModule()`.

- [ ] **Step 4: Build and run the unit tests**

Run: `dotnet test`

Expected: PASS. The app project builds. `ResourceHistoryTests` still passes. No package is added. `src/Toolkit.App/Toolkit.App.csproj` still has `<Version>0.1.0</Version>`.

- [ ] **Step 5: Check the view by hand**

Run: `dotnet run --project src/Toolkit.App/Toolkit.App.csproj`

Select System Resource Dashboard. Confirm the status is `Collecting.` Within a few seconds the status becomes `1 samples.` and then a higher count, and all four rows show a value and a line. Leave the tool, come back, and confirm the status is `Collecting.` again. Do not commit `toolkit-settings.json`.

- [ ] **Step 6: Commit**

```powershell
$env:GIT_AUTHOR_NAME="Mark Winther"
$env:GIT_COMMITTER_NAME="Mark Winther"
$env:GIT_AUTHOR_EMAIL="3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_EMAIL="3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/Resources src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the system resource dashboard"
```
