# Bandwidth and Connection Monitor Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that lists IPv4 and IPv6 TCP connections, TCP listeners, and UDP sockets, and refreshes that list while the tool is open.

**Architecture:** `ConnectionService` in `Toolkit.Core` sorts and filters socket rows from a fakeable source. `WindowsConnectionSource` in `Toolkit.App` is the only type that reads the IP Helper tables and process names. The view refreshes once a second while it is open and remembers the last filter.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `iphlpapi.dll`. No new packages.

## Global Constraints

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
- Sidebar entry `connections` / Bandwidth and Connection Monitor, after System Resource Dashboard.
- Successful read: `{n} sockets.`
- Failed read: `The connection list could not be read.`
- Failed save: `Settings could not be saved.`
- Work on branch `cursor/bandwidth-monitor-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/ConnectionEntry.cs`
- Create: `src/Toolkit.Core/IConnectionSource.cs`
- Create: `src/Toolkit.Core/ConnectionService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `LastConnectionFilter`
- Create: `tests/Toolkit.Core.Tests/ConnectionServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Connections/WindowsConnectionSource.cs`
- Create: `src/Toolkit.App/Tools/Connections/ConnectionToolModule.cs`
- Create: `src/Toolkit.App/Tools/Connections/ConnectionViewModel.cs`
- Create: `src/Toolkit.App/Tools/Connections/ConnectionView.xaml`
- Create: `src/Toolkit.App/Tools/Connections/ConnectionView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after System Resource Dashboard

The WPF folder is `Tools/Connections` and the namespace is `Toolkit.App.Tools.Connections`.

---

### Task 1: Settings and ConnectionService

**Files:**
- Create: `src/Toolkit.Core/ConnectionEntry.cs`
- Create: `src/Toolkit.Core/IConnectionSource.cs`
- Create: `src/Toolkit.Core/ConnectionService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/ConnectionServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `ConnectionEntry`, `IConnectionSource.List`, `ConnectionService.List`, `ConnectionService.Filter`, `SettingsDocument.LastConnectionFilter`

`ConnectionService.List` returns a source failure unchanged. It does not replace the source error text.

- [ ] **Step 1: Write the failing tests**

Add this fact to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`, after `Last_startup_filter_round_trips_and_null_loads_empty`:

```csharp
[Fact]
public void Last_connection_filter_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastConnectionFilter = "443" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastConnectionFilter":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal("443", loaded.Value!.LastConnectionFilter);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastConnectionFilter);
}
```

Create `tests/Toolkit.Core.Tests/ConnectionServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ConnectionServiceTests
{
    private sealed class FakeSource : IConnectionSource
    {
        public CoreResult<IReadOnlyList<ConnectionEntry>> ListResult { get; set; } =
            CoreResult<IReadOnlyList<ConnectionEntry>>.Success([]);

        public CoreResult<IReadOnlyList<ConnectionEntry>> List() => ListResult;
    }

    private static ConnectionEntry Row(
        string protocol,
        string name,
        int pid,
        string local,
        string remote,
        string state) =>
        new(protocol, name, pid, local, remote, state);

    [Fact]
    public void Rows_sort_by_name_pid_protocol_and_endpoints()
    {
        var source = new FakeSource
        {
            ListResult = CoreResult<IReadOnlyList<ConnectionEntry>>.Success(
            [
                Row("TCP", "beta", 2, "10.0.0.8:1", "10.0.0.9:2", "ESTABLISHED"),
                Row("UDP", "Alpha", 9, "10.0.0.1:53", "-", "-"),
                Row("TCP", "Alpha", 3, "10.0.0.2:80", "10.0.0.3:1", "LISTEN"),
                Row("TCP", "Alpha", 3, "10.0.0.1:80", "10.0.0.4:2", "ESTABLISHED"),
                Row("TCP", "Alpha", 3, "10.0.0.1:80", "10.0.0.4:1", "ESTABLISHED")
            ])
        };

        var listed = ConnectionService.List(source);

        Assert.True(listed.Ok);
        Assert.Equal(
            ["10.0.0.4:1", "10.0.0.4:2", "10.0.0.3:1", "-", "10.0.0.9:2"],
            listed.Value!.Select(row => row.Remote));
        Assert.Equal(["Alpha", "Alpha", "Alpha", "Alpha", "beta"], listed.Value.Select(row => row.ProcessName));
        Assert.Equal([3, 3, 3, 9, 2], listed.Value.Select(row => row.Pid));
    }

    [Fact]
    public void Empty_filter_keeps_every_row()
    {
        var rows = new[]
        {
            Row("TCP", "chrome", 10, "127.0.0.1:1", "127.0.0.1:2", "ESTABLISHED"),
            Row("UDP", "dns", 11, "0.0.0.0:53", "-", "-")
        };

        var filtered = ConnectionService.Filter(rows, "");

        Assert.Equal(2, filtered.Count);
    }

    [Fact]
    public void Filter_matches_name_pid_and_endpoint_ignoring_case()
    {
        var rows = new[]
        {
            Row("TCP", "Chrome", 42, "127.0.0.1:5000", "10.0.0.8:443", "ESTABLISHED"),
            Row("UDP", "dns", 7, "[::]:53", "-", "-")
        };

        Assert.Equal(["Chrome"], ConnectionService.Filter(rows, "chrome").Select(row => row.ProcessName));
        Assert.Equal([42], ConnectionService.Filter(rows, "42").Select(row => row.Pid));
        Assert.Equal(["Chrome"], ConnectionService.Filter(rows, ":443").Select(row => row.ProcessName));
        Assert.Equal(["dns"], ConnectionService.Filter(rows, "[::]").Select(row => row.ProcessName));
    }

    [Fact]
    public void Filter_is_not_trimmed()
    {
        var rows = new[]
        {
            Row("TCP", "chrome", 10, "127.0.0.1:1", "127.0.0.1:2", "ESTABLISHED")
        };

        Assert.Empty(ConnectionService.Filter(rows, " chrome"));
    }

    [Fact]
    public void Source_failure_is_returned_unchanged()
    {
        var source = new FakeSource
        {
            ListResult = CoreResult<IReadOnlyList<ConnectionEntry>>.Fail("socket table missing")
        };

        var listed = ConnectionService.List(source);

        Assert.False(listed.Ok);
        Assert.Equal("socket table missing", listed.Error);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "ConnectionServiceTests|Last_connection_filter"`

Expected: FAIL because `ConnectionService` and `LastConnectionFilter` do not exist.

- [ ] **Step 3: Write the minimal implementation**

Create `src/Toolkit.Core/ConnectionEntry.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ConnectionEntry(
    string Protocol,
    string ProcessName,
    int Pid,
    string Local,
    string Remote,
    string State);
```

Create `src/Toolkit.Core/IConnectionSource.cs`:

```csharp
namespace Toolkit.Core;

public interface IConnectionSource
{
    CoreResult<IReadOnlyList<ConnectionEntry>> List();
}
```

Create `src/Toolkit.Core/ConnectionService.cs`:

```csharp
namespace Toolkit.Core;

public static class ConnectionService
{
    public static CoreResult<IReadOnlyList<ConnectionEntry>> List(IConnectionSource source)
    {
        var list = source.List();
        if (!list.Ok)
            return list;

        var sorted = (list.Value ?? [])
            .OrderBy(row => row.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Pid)
            .ThenBy(row => row.Protocol == "TCP" ? 0 : 1)
            .ThenBy(row => row.Local, StringComparer.Ordinal)
            .ThenBy(row => row.Remote, StringComparer.Ordinal)
            .ToList();
        return CoreResult<IReadOnlyList<ConnectionEntry>>.Success(sorted);
    }

    public static IReadOnlyList<ConnectionEntry> Filter(IReadOnlyList<ConnectionEntry> rows, string filter)
    {
        if (filter.Length == 0)
            return rows;

        return rows
            .Where(row =>
                row.ProcessName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                row.Pid.ToString(System.Globalization.CultureInfo.InvariantCulture).Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                row.Local.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                row.Remote.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
```

In `src/Toolkit.Core/SettingsDocument.cs`, add the property after `LastStartupFilter`:

```csharp
public string LastConnectionFilter { get; set; } = "";
```

In `FromJson`, after the `LastStartupFilter` null coalesce, add:

```csharp
document.LastConnectionFilter ??= "";
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "ConnectionServiceTests|Last_connection_filter"`

Expected: PASS, 6 tests.

Then run: `dotnet test`

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME="Mark Winther"
$env:GIT_COMMITTER_NAME="Mark Winther"
$env:GIT_AUTHOR_EMAIL="3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_EMAIL="3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/ConnectionEntry.cs src/Toolkit.Core/IConnectionSource.cs src/Toolkit.Core/ConnectionService.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/ConnectionServiceTests.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: add connection list sorting and filtering"
```

---

### Task 2: Windows source and connection view

**Files:**
- Create: `src/Toolkit.App/Tools/Connections/WindowsConnectionSource.cs`
- Create: `src/Toolkit.App/Tools/Connections/ConnectionViewModel.cs`
- Create: `src/Toolkit.App/Tools/Connections/ConnectionView.xaml`
- Create: `src/Toolkit.App/Tools/Connections/ConnectionView.xaml.cs`
- Create: `src/Toolkit.App/Tools/Connections/ConnectionToolModule.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `ConnectionEntry`, `IConnectionSource`, `ConnectionService.List`, `ConnectionService.Filter`, `SettingsDocument.LastConnectionFilter`, `IToolModule`, `ViewModelBase`, `ISettingsStore`
- Produces: `WindowsConnectionSource`, `ConnectionViewModel.Start`, `ConnectionViewModel.Stop`, `ConnectionToolModule` with id `connections` and title `Bandwidth and Connection Monitor`

There is no app test project. This task is checked by building, running `dotnet test`, and the manual view check.

- [ ] **Step 1: Add the Windows source**

Create `src/Toolkit.App/Tools/Connections/WindowsConnectionSource.cs`:

```csharp
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using Toolkit.Core;

namespace Toolkit.App.Tools.Connections;

public sealed class WindowsConnectionSource : IConnectionSource
{
    public CoreResult<IReadOnlyList<ConnectionEntry>> List()
    {
        try
        {
            var names = new Dictionary<int, string>();
            var rows = new List<ConnectionEntry>();
            if (!ReadTcp4(rows, names) || !ReadTcp6(rows, names) || !ReadUdp4(rows, names) || !ReadUdp6(rows, names))
                return CoreResult<IReadOnlyList<ConnectionEntry>>.Fail("The connection list could not be read.");
            return CoreResult<IReadOnlyList<ConnectionEntry>>.Success(rows);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<ConnectionEntry>>.Fail("The connection list could not be read.");
        }
    }

    private static bool ReadTcp4(List<ConnectionEntry> rows, Dictionary<int, string> names)
    {
        if (!ReadTable(GetExtendedTcpTable, AfInet, TcpTableOwnerPidAll, out var buffer, out var size))
            return false;
        try
        {
            var count = Marshal.ReadInt32(buffer);
            var offset = 4;
            var rowSize = Marshal.SizeOf<TcpRow>();
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<TcpRow>(buffer + offset);
                rows.Add(new ConnectionEntry(
                    "TCP",
                    Name(row.OwningPid, names),
                    (int)row.OwningPid,
                    Endpoint4(row.LocalAddr, row.LocalPort),
                    Endpoint4(row.RemoteAddr, row.RemotePort),
                    State(row.State)));
                offset += rowSize;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool ReadTcp6(List<ConnectionEntry> rows, Dictionary<int, string> names)
    {
        if (!ReadTable(GetExtendedTcpTable, AfInet6, TcpTableOwnerPidAll, out var buffer, out var size))
            return false;
        try
        {
            var count = Marshal.ReadInt32(buffer);
            var offset = 4;
            var rowSize = Marshal.SizeOf<Tcp6Row>();
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<Tcp6Row>(buffer + offset);
                rows.Add(new ConnectionEntry(
                    "TCP",
                    Name(row.OwningPid, names),
                    (int)row.OwningPid,
                    Endpoint6(row.LocalAddr, row.LocalScopeId, row.LocalPort),
                    Endpoint6(row.RemoteAddr, row.RemoteScopeId, row.RemotePort),
                    State(row.State)));
                offset += rowSize;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool ReadUdp4(List<ConnectionEntry> rows, Dictionary<int, string> names)
    {
        if (!ReadTable(GetExtendedUdpTable, AfInet, UdpTableOwnerPid, out var buffer, out var size))
            return false;
        try
        {
            var count = Marshal.ReadInt32(buffer);
            var offset = 4;
            var rowSize = Marshal.SizeOf<UdpRow>();
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<UdpRow>(buffer + offset);
                rows.Add(new ConnectionEntry(
                    "UDP",
                    Name(row.OwningPid, names),
                    (int)row.OwningPid,
                    Endpoint4(row.LocalAddr, row.LocalPort),
                    "-",
                    "-"));
                offset += rowSize;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool ReadUdp6(List<ConnectionEntry> rows, Dictionary<int, string> names)
    {
        if (!ReadTable(GetExtendedUdpTable, AfInet6, UdpTableOwnerPid, out var buffer, out var size))
            return false;
        try
        {
            var count = Marshal.ReadInt32(buffer);
            var offset = 4;
            var rowSize = Marshal.SizeOf<Udp6Row>();
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<Udp6Row>(buffer + offset);
                rows.Add(new ConnectionEntry(
                    "UDP",
                    Name(row.OwningPid, names),
                    (int)row.OwningPid,
                    Endpoint6(row.LocalAddr, row.LocalScopeId, row.LocalPort),
                    "-",
                    "-"));
                offset += rowSize;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private delegate uint TableReader(IntPtr table, ref int size, bool order, int af, int tableClass, int reserved);

    private static bool ReadTable(TableReader read, int af, int tableClass, out IntPtr buffer, out int size)
    {
        buffer = IntPtr.Zero;
        size = 0;
        var result = read(IntPtr.Zero, ref size, true, af, tableClass, 0);
        if (result != ErrorInsufficientBuffer && result != 0)
            return false;
        if (size <= 0)
            size = 4;
        buffer = Marshal.AllocHGlobal(size);
        result = read(buffer, ref size, true, af, tableClass, 0);
        if (result == 0)
            return true;
        Marshal.FreeHGlobal(buffer);
        buffer = IntPtr.Zero;
        return false;
    }

    private static string Name(uint pid, Dictionary<int, string> names)
    {
        var id = (int)pid;
        if (names.TryGetValue(id, out var cached))
            return cached;
        try
        {
            using var process = Process.GetProcessById(id);
            cached = process.ProcessName;
        }
        catch (Exception)
        {
            cached = "";
        }

        names[id] = cached;
        return cached;
    }

    private static string Endpoint4(uint address, uint port) =>
        new IPAddress(BitConverter.GetBytes(address)).ToString() + ":" + Port(port).ToString(CultureInfo.InvariantCulture);

    private static string Endpoint6(byte[] address, uint scopeId, uint port)
    {
        var ip = new IPAddress(address, scopeId);
        return "[" + ip + "]:" + Port(port).ToString(CultureInfo.InvariantCulture);
    }

    private static int Port(uint value) => ((int)value & 0xFF) << 8 | ((int)value >> 8) & 0xFF;

    private static string State(uint state) => state switch
    {
        1 => "CLOSED",
        2 => "LISTEN",
        3 => "SYN_SENT",
        4 => "SYN_RCVD",
        5 => "ESTABLISHED",
        6 => "FIN_WAIT1",
        7 => "FIN_WAIT2",
        8 => "CLOSE_WAIT",
        9 => "CLOSING",
        10 => "LAST_ACK",
        11 => "TIME_WAIT",
        12 => "DELETE_TCB",
        _ => state.ToString(CultureInfo.InvariantCulture)
    };

    private const int AfInet = 2;
    private const int AfInet6 = 23;
    private const int TcpTableOwnerPidAll = 5;
    private const int UdpTableOwnerPid = 1;
    private const uint ErrorInsufficientBuffer = 122;

    [StructLayout(LayoutKind.Sequential)]
    private struct TcpRow
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Tcp6Row
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] LocalAddr;
        public uint LocalScopeId;
        public uint LocalPort;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] RemoteAddr;
        public uint RemoteScopeId;
        public uint RemotePort;
        public uint State;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UdpRow
    {
        public uint LocalAddr;
        public uint LocalPort;
        public uint OwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Udp6Row
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] LocalAddr;
        public uint LocalScopeId;
        public uint LocalPort;
        public uint OwningPid;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int af, int tableClass, int reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedUdpTable(IntPtr table, ref int size, bool order, int af, int tableClass, int reserved);
}
```

`BitConverter.GetBytes` keeps the IPv4 octets in the order the table stores them. Ports use the low 16 bits in network byte order. The same PID is looked up once per `List` call. Each reader frees its buffer in `finally`.

- [ ] **Step 2: Add the view model**

Create `src/Toolkit.App/Tools/Connections/ConnectionViewModel.cs`:

```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Connections;

public sealed class ConnectionViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IConnectionSource _source;
    private readonly DispatcherTimer _timer;
    private IReadOnlyList<ConnectionEntry> _all = [];
    private IReadOnlyList<ConnectionEntry> _rows = [];
    private ConnectionEntry? _selectedRow;
    private string _filter;
    private int _busy;
    private int _generation;

    public ConnectionViewModel(SettingsDocument settings, ISettingsStore store, IConnectionSource source)
    {
        _store = store;
        _source = source;
        _filter = settings.LastConnectionFilter;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
    }

    public string Filter
    {
        get => _filter;
        set
        {
            if (!Set(ref _filter, value))
                return;
            ShowFiltered();
            RememberFilter();
        }
    }

    public IReadOnlyList<ConnectionEntry> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ConnectionEntry? SelectedRow { get => _selectedRow; set => Set(ref _selectedRow, value); }

    public void Start()
    {
        if (_timer.IsEnabled)
            return;
        Refresh();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        Interlocked.Increment(ref _generation);
        Interlocked.Exchange(ref _busy, 0);
    }

    private void Refresh()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        var generation = _generation;
        Task.Run(() =>
        {
            CoreResult<IReadOnlyList<ConnectionEntry>> result;
            try
            {
                result = ConnectionService.List(_source);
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
                Apply(result);
                Interlocked.Exchange(ref _busy, 0);
            });
        });
    }

    private void Apply(CoreResult<IReadOnlyList<ConnectionEntry>> result)
    {
        if (!result.Ok || result.Value is null)
        {
            Status = result.Error ?? "The connection list could not be read.";
            return;
        }

        _all = result.Value;
        ShowFiltered();
    }

    private void ShowFiltered()
    {
        var selected = SelectedRow;
        var visible = ConnectionService.Filter(_all, Filter);
        Rows = visible;
        SelectedRow = selected is null
            ? null
            : visible.FirstOrDefault(row =>
                row.Protocol == selected.Protocol &&
                row.Pid == selected.Pid &&
                row.Local == selected.Local &&
                row.Remote == selected.Remote &&
                row.State == selected.State);
        Status = $"{visible.Count.ToString(CultureInfo.InvariantCulture)} sockets.";
    }

    private void RememberFilter()
    {
        _store.Current.LastConnectionFilter = Filter;
        if (!_store.Save())
            Status = "Settings could not be saved.";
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

A failed read leaves `_all` unchanged and sets `The connection list could not be read.` A later filter change filters those previous rows and sets `{n} sockets.` A successful read replaces the rows and sets `{n} sockets.`

`Stop` does not clear the saved filter. The next visit creates a new view model and restores `LastConnectionFilter`.

- [ ] **Step 3: Add the view and register the tool**

Create `src/Toolkit.App/Tools/Connections/ConnectionView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Connections.ConnectionView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="Filter" VerticalAlignment="Center" />
      <TextBox Width="360" Margin="8,0,0,0" Text="{Binding Filter, UpdateSourceTrigger=PropertyChanged}" />
    </StackPanel>
    <ListView ItemsSource="{Binding Rows}" SelectedItem="{Binding SelectedRow}">
      <ListView.View>
        <GridView>
          <GridViewColumn Header="Protocol" DisplayMemberBinding="{Binding Protocol}" Width="70" />
          <GridViewColumn Header="Process" DisplayMemberBinding="{Binding ProcessName}" Width="140" />
          <GridViewColumn Header="PID" DisplayMemberBinding="{Binding Pid}" Width="60" />
          <GridViewColumn Header="Local" DisplayMemberBinding="{Binding Local}" Width="180" />
          <GridViewColumn Header="Remote" DisplayMemberBinding="{Binding Remote}" Width="180" />
          <GridViewColumn Header="State" DisplayMemberBinding="{Binding State}" Width="110" />
        </GridView>
      </ListView.View>
    </ListView>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Connections/ConnectionView.xaml.cs`:

```csharp
using System.Windows.Controls;

namespace Toolkit.App.Tools.Connections;

public partial class ConnectionView : UserControl
{
    private readonly ConnectionViewModel _model;

    public ConnectionView(ConnectionViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        Loaded += (_, _) => _model.Start();
        Unloaded += (_, _) => _model.Stop();
    }
}
```

Create `src/Toolkit.App/Tools/Connections/ConnectionToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Connections;

public sealed class ConnectionToolModule : IToolModule
{
    public string Id => "connections";
    public string Title => "Bandwidth and Connection Monitor";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ConnectionView(new ConnectionViewModel(settings, store, new WindowsConnectionSource()));
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Connections;` and add `new ConnectionToolModule()` as the last entry of `_modules`, after `new ResourceToolModule()`.

- [ ] **Step 4: Build and run the unit tests**

Run: `dotnet test`

Expected: PASS.

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: Build succeeded. `src/Toolkit.App/Toolkit.App.csproj` still has `<Version>0.1.0</Version>`. No package was added.

- [ ] **Step 5: Check the view by hand**

Run: `dotnet run --project src/Toolkit.App/Toolkit.App.csproj`

Select Bandwidth and Connection Monitor. Confirm the status is a socket count and the list has rows. Type a filter that matches one visible process name, and confirm the list shrinks and the status count matches the visible rows. Leave the tool, come back, and confirm the filter is restored. Do not commit `toolkit-settings.json`.

- [ ] **Step 6: Commit**

```powershell
$env:GIT_AUTHOR_NAME="Mark Winther"
$env:GIT_COMMITTER_NAME="Mark Winther"
$env:GIT_AUTHOR_EMAIL="3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_EMAIL="3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/Connections src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the bandwidth and connection monitor"
```
