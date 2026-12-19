# Port Scanner Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that TCP-scans a port range on one host and lists the open ports.

**Architecture:** `PortScanService` in `Toolkit.Core` validates the host and port range, probes at most 16 ports at a time, and calls `IPortProbe` with a fixed 1 second timeout. `WindowsPortProbe` in `Toolkit.App` is the only type that opens a TCP socket. The view scans on a background thread and remembers the last host.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Net.Sockets`. No new packages.

## Global Constraints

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
- If the host cannot be resolved, or the probe reports that the host cannot be reached, the scan fails with `The host could not be reached.` After the first failed probe, no new probes are started. The scan does not return a partial list.
- Settings remember the last host only. Start and end ports are not saved.
- Scan runs off the UI thread, using the same busy-flag pattern as DNS Lookup.
- UDP is out of scope.
- Sidebar entry `scan` / Port Scanner, after HTTP Client.
- Blank host: `Enter a host.`
- Bad host: `Enter a hostname or IPv4 address.`
- Bad start: `Enter a start port from 1 to 65535.`
- Bad end: `Enter an end port from 1 to 65535.`
- Start greater than end: `Start port must be at most the end port.`
- Unreachable host: `The host could not be reached.`
- Success: `No open ports.`, `1 open port.`, or `N open ports.`
- Success that cannot be saved: `Settings could not be saved.`
- Work on branch `cursor/port-scanner-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/IPortProbe.cs`
- Create: `src/Toolkit.Core/PortScanService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `LastScanHost`
- Create: `tests/Toolkit.Core.Tests/PortScanServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Scan/WindowsPortProbe.cs`
- Create: `src/Toolkit.App/Tools/Scan/PortScannerToolModule.cs`
- Create: `src/Toolkit.App/Tools/Scan/PortScannerViewModel.cs`
- Create: `src/Toolkit.App/Tools/Scan/PortScannerView.xaml`
- Create: `src/Toolkit.App/Tools/Scan/PortScannerView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after HTTP Client

---

### Task 1: Settings and PortScanService

**Files:**
- Create the Core types listed above
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/PortScanServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `IPortProbe.Probe`, `PortScanService.Scan`, `SettingsDocument.LastScanHost`

- [ ] **Step 1: Write the failing tests**

Add to `SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Last_scan_host_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastScanHost = "127.0.0.1" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastScanHost":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal("127.0.0.1", loaded.Value!.LastScanHost);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastScanHost);
}
```

Create `tests/Toolkit.Core.Tests/PortScanServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class PortScanServiceTests
{
    private sealed class FakeProbe : IPortProbe
    {
        private readonly object _gate = new();
        public List<(string Host, int Port, int Timeout)> Calls { get; } = [];
        public HashSet<int> OpenPorts { get; } = [];
        public CoreResult<bool>? FailWith { get; set; }

        public CoreResult<bool> Probe(string host, int port, int timeoutMilliseconds)
        {
            lock (_gate)
                Calls.Add((host, port, timeoutMilliseconds));
            if (FailWith is not null)
                return FailWith.Value;
            return CoreResult<bool>.Success(OpenPorts.Contains(port));
        }
    }

    [Fact]
    public void Blank_host_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        var empty = PortScanService.Scan(probe, "", "1", "1024");
        var spaces = PortScanService.Scan(probe, "   ", "1", "1024");

        Assert.False(empty.Ok);
        Assert.Equal("Enter a host.", empty.Error);
        Assert.False(spaces.Ok);
        Assert.Equal("Enter a host.", spaces.Error);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Ipv6_host_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        var result = PortScanService.Scan(probe, "::1", "1", "1024");

        Assert.False(result.Ok);
        Assert.Equal("Enter a hostname or IPv4 address.", result.Error);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Bad_start_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        foreach (var start in new[] { "0", "65536", "abc" })
        {
            var result = PortScanService.Scan(probe, "127.0.0.1", start, "1024");
            Assert.False(result.Ok);
            Assert.Equal("Enter a start port from 1 to 65535.", result.Error);
        }

        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Bad_end_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        foreach (var end in new[] { "0", "65536", "abc" })
        {
            var result = PortScanService.Scan(probe, "127.0.0.1", "1", end);
            Assert.False(result.Ok);
            Assert.Equal("Enter an end port from 1 to 65535.", result.Error);
        }

        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Start_greater_than_end_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        var result = PortScanService.Scan(probe, "127.0.0.1", "80", "79");

        Assert.False(result.Ok);
        Assert.Equal("Start port must be at most the end port.", result.Error);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Valid_hosts_reach_probe_with_fixed_timeout()
    {
        var ipv4 = new FakeProbe();
        var dns = new FakeProbe();

        var ipResult = PortScanService.Scan(ipv4, "  127.0.0.1  ", "80", "80");
        var nameResult = PortScanService.Scan(dns, "localhost", "80", "80");

        Assert.True(ipResult.Ok);
        Assert.True(nameResult.Ok);
        Assert.Equal("127.0.0.1", ipv4.Calls.Single().Host);
        Assert.Equal(80, ipv4.Calls.Single().Port);
        Assert.Equal(1_000, ipv4.Calls.Single().Timeout);
        Assert.Equal("localhost", dns.Calls.Single().Host);
        Assert.Equal(1_000, dns.Calls.Single().Timeout);
    }

    [Fact]
    public void Open_ports_are_returned_sorted()
    {
        var probe = new FakeProbe();
        probe.OpenPorts.Add(443);
        probe.OpenPorts.Add(80);

        var result = PortScanService.Scan(probe, "127.0.0.1", "79", "443");

        Assert.True(result.Ok);
        Assert.Equal(new[] { 80, 443 }, result.Value);
    }

    [Fact]
    public void All_closed_succeeds_with_empty_list()
    {
        var probe = new FakeProbe();

        var result = PortScanService.Scan(probe, "127.0.0.1", "1", "3");

        Assert.True(result.Ok);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public void Probe_failure_fails_the_scan()
    {
        var probe = new FakeProbe
        {
            FailWith = CoreResult<bool>.Fail("ignored")
        };

        var result = PortScanService.Scan(probe, "127.0.0.1", "80", "80");

        Assert.False(result.Ok);
        Assert.Equal("The host could not be reached.", result.Error);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "FullyQualifiedName~PortScanService|FullyQualifiedName~Last_scan_host" -v q`

Expected: FAIL (types or property missing).

- [ ] **Step 3: Implement**

Add `LastScanHost` after `LastHttpUrl` on `SettingsDocument`, default `""`, coalesce null in `FromJson` with `document.LastScanHost ??= "";`.

Create the Core files:

```csharp
namespace Toolkit.Core;

public interface IPortProbe
{
    CoreResult<bool> Probe(string host, int port, int timeoutMilliseconds);
}
```

```csharp
using System.Collections.Concurrent;
using System.Globalization;

namespace Toolkit.Core;

public static class PortScanService
{
    public static CoreResult<IReadOnlyList<int>> Scan(
        IPortProbe probe,
        string host,
        string startPort,
        string endPort)
    {
        var trimmedHost = host.Trim();
        if (trimmedHost.Length == 0)
            return CoreResult<IReadOnlyList<int>>.Fail("Enter a host.");

        var kind = Uri.CheckHostName(trimmedHost);
        if (kind is not (UriHostNameType.IPv4 or UriHostNameType.Dns))
            return CoreResult<IReadOnlyList<int>>.Fail("Enter a hostname or IPv4 address.");

        if (!TryPort(startPort, out var start))
            return CoreResult<IReadOnlyList<int>>.Fail("Enter a start port from 1 to 65535.");
        if (!TryPort(endPort, out var end))
            return CoreResult<IReadOnlyList<int>>.Fail("Enter an end port from 1 to 65535.");
        if (start > end)
            return CoreResult<IReadOnlyList<int>>.Fail("Start port must be at most the end port.");

        var open = new ConcurrentBag<int>();
        var failed = 0;
        Parallel.For(start, end + 1, new ParallelOptions { MaxDegreeOfParallelism = 16 }, (port, state) =>
        {
            if (Volatile.Read(ref failed) != 0)
            {
                state.Stop();
                return;
            }

            var result = probe.Probe(trimmedHost, port, 1_000);
            if (!result.Ok)
            {
                Interlocked.Exchange(ref failed, 1);
                state.Stop();
                return;
            }

            if (result.Value)
                open.Add(port);
        });

        if (failed != 0)
            return CoreResult<IReadOnlyList<int>>.Fail("The host could not be reached.");

        var ports = open.ToList();
        ports.Sort();
        return CoreResult<IReadOnlyList<int>>.Success(ports);
    }

    private static bool TryPort(string text, out int port)
    {
        port = 0;
        if (!int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return false;
        if (parsed is < 1 or > 65535)
            return false;
        port = parsed;
        return true;
    }
}
```

- [ ] **Step 4: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core tests/Toolkit.Core.Tests
git commit -m "feat: add port scan service"
```

Do not stage the plan file.

---

### Task 2: Port scanner view

**Files:**
- Create: `src/Toolkit.App/Tools/Scan/WindowsPortProbe.cs`
- Create: `src/Toolkit.App/Tools/Scan/PortScannerToolModule.cs`
- Create: `src/Toolkit.App/Tools/Scan/PortScannerViewModel.cs`
- Create: `src/Toolkit.App/Tools/Scan/PortScannerView.xaml`
- Create: `src/Toolkit.App/Tools/Scan/PortScannerView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `PortScanService.Scan`, `IPortProbe`, `LastScanHost`
- Produces: sidebar module `scan` / `Port Scanner`

- [ ] **Step 1: Implement WindowsPortProbe**

```csharp
using System.Net;
using System.Net.Sockets;
using Toolkit.Core;

namespace Toolkit.App.Tools.Scan;

public sealed class WindowsPortProbe : IPortProbe
{
    public CoreResult<bool> Probe(string host, int port, int timeoutMilliseconds)
    {
        IPAddress? address;
        try
        {
            if (IPAddress.TryParse(host, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
            {
                address = parsed;
            }
            else
            {
                address = Dns.GetHostAddresses(host)
                    .FirstOrDefault(candidate => candidate.AddressFamily == AddressFamily.InterNetwork);
            }
        }
        catch (SocketException)
        {
            return CoreResult<bool>.Fail("The host could not be reached.");
        }
        catch (ArgumentException)
        {
            return CoreResult<bool>.Fail("The host could not be reached.");
        }

        if (address is null)
            return CoreResult<bool>.Fail("The host could not be reached.");

        try
        {
            using var client = new TcpClient(AddressFamily.InterNetwork);
            var connect = client.ConnectAsync(address, port);
            if (!connect.Wait(timeoutMilliseconds))
            {
                client.Close();
                return CoreResult<bool>.Success(false);
            }

            connect.GetAwaiter().GetResult();
            return CoreResult<bool>.Success(client.Connected);
        }
        catch (AggregateException ex) when (ex.InnerException is SocketException socket)
        {
            return MapSocket(socket);
        }
        catch (SocketException ex)
        {
            return MapSocket(ex);
        }
        catch (ObjectDisposedException)
        {
            return CoreResult<bool>.Success(false);
        }
    }

    private static CoreResult<bool> MapSocket(SocketException ex) => ex.SocketErrorCode switch
    {
        SocketError.ConnectionRefused => CoreResult<bool>.Success(false),
        SocketError.TimedOut => CoreResult<bool>.Success(false),
        SocketError.ConnectionReset => CoreResult<bool>.Success(false),
        _ => CoreResult<bool>.Fail("The host could not be reached.")
    };
}
```

Do not treat a refused or timed-out connect as a scan failure. Resolve failure is a scan failure.

- [ ] **Step 2: Implement the view model and view**

Mirror `HttpClientViewModel` busy-flag and `Post` dispatcher pattern.

`PortScannerViewModel`:
- Restore `LastScanHost` on open. Start is `"1"`. End is `"1024"`. `Ports` is empty. Status empty.
- `ScanCommand` uses the busy flag, clears `Ports` and `Status`, then `Task.Run`.
- Call `PortScanService.Scan(_probe, Host, StartPort, EndPort)`.
- Success: set `Ports` to the open ports as invariant decimal strings, trim and save host to `LastScanHost`, set Host to the trimmed host, set status from the count, then save settings.
- Failure: clear `Ports`, show the error, do not change the saved host.
- Save failure after success: keep the ports, status `Settings could not be saved.`
- Enter in the host box runs Scan.

Status line helper:

```csharp
private static string SuccessStatus(int count) => count switch
{
    0 => "No open ports.",
    1 => "1 open port.",
    _ => $"{count.ToString(CultureInfo.InvariantCulture)} open ports."
};
```

`PortScannerView.xaml`: DockPanel with bottom status, top rows for Host + Scan, Start, End, then a ListBox of open ports. Match existing Margin `12` and horizontal stacks used by Disk Analyzer. No new styles.

`PortScannerToolModule`: id `scan`, title `Port Scanner`, create view with `new WindowsPortProbe()`.

Register `new PortScannerToolModule()` after `new HttpClientToolModule()` in `MainWindow.xaml.cs`. Add `using Toolkit.App.Tools.Scan;`.

- [ ] **Step 3: Build and test**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`
Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 4: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/Scan src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the port scanner view"
```

Do not stage the plan file.

---

### Task 3: Manual check

**Files:**
- Check the running app. Do not add a project or package.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 2: Check the window**

Run `dotnet run --project src/Toolkit.App`. Drive the real window.

- Select Port Scanner.
- Enter `127.0.0.1`, leave start `1` and end `1024`, and Scan.
- The status line is `No open ports.`, `1 open port.`, or `N open ports.`
- Close and reopen the tool (or restart the app) and confirm the host is still `127.0.0.1` and the range is again `1` and `1024`.
- Do not commit `toolkit-settings.json`.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix with message `fix: correct the port scanner manual check`.
