# Startup and Services Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that lists startup items and Windows services, and that enables or disables the selected item after a confirm.

**Architecture:** `StartupService` in `Toolkit.Core` sorts, filters, and applies the enable and disable rules through fakeable sources. `WindowsStartupSource` and `WindowsServiceSource` in `Toolkit.App` are the only types that touch the Run keys, `StartupApproved`, the Startup folders, and the service registry. The view loads and changes items on a background thread and remembers the last filter.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `Microsoft.Win32.Registry`. No new packages.

## Global Constraints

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
- List, Refresh, Enable, and Disable run off the UI thread. Only one of those actions runs at a time. Filtering uses the last successful lists and does not call Windows again.
- There is no timer and no automatic refresh.
- Sidebar entry `startup` / Startup and Services, after Duplicate Finder.
- `System.ServiceProcess.ServiceController` is not in the current project references. Adding it would be a new package. `WindowsServiceSource` reads and writes `HKLM\SYSTEM\CurrentControlSet\Services` instead of calling `ServiceController`.
- Both lists succeed: `{n} startup items, {m} services.`
- No selection: `Select an item.`
- Already enabled: `Already enabled.`
- Already disabled: `Already disabled.`
- Startup list failure: `The startup list could not be read.`
- Service list failure: `The service list could not be read.`
- Both lists fail: `The startup list could not be read. The service list could not be read.`
- Enable success: `Enabled.`
- Disable success: `Disabled.`
- Success that cannot be saved: `Settings could not be saved.`
- Confirm questions: `Enable this item?` and `Disable this item?` Title: `Startup and Services`.
- Work on branch `cursor/startup-services-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/StartupEntry.cs`
- Create: `src/Toolkit.Core/ServiceEntry.cs`
- Create: `src/Toolkit.Core/IStartupSource.cs`
- Create: `src/Toolkit.Core/IServiceSource.cs`
- Create: `src/Toolkit.Core/StartupService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `LastStartupFilter`
- Create: `tests/Toolkit.Core.Tests/StartupServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Startup/WindowsStartupSource.cs`
- Create: `src/Toolkit.App/Tools/Startup/WindowsServiceSource.cs`
- Create: `src/Toolkit.App/Tools/Startup/StartupToolModule.cs`
- Create: `src/Toolkit.App/Tools/Startup/StartupViewModel.cs`
- Create: `src/Toolkit.App/Tools/Startup/StartupView.xaml`
- Create: `src/Toolkit.App/Tools/Startup/StartupView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Duplicate Finder

The WPF folder is `Tools/Startup` and the namespace is `Toolkit.App.Tools.Startup`.

---

### Task 1: Settings and StartupService

**Files:**
- Create the Core types listed above
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/StartupServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `StartupEntry`, `ServiceEntry`, `IStartupSource`, `IServiceSource`, `StartupService.ListStartup`, `StartupService.ListServices`, `StartupService.FilterStartup`, `StartupService.FilterServices`, `StartupService.EnableStartup`, `StartupService.DisableStartup`, `StartupService.EnableService`, `StartupService.DisableService`, `SettingsDocument.LastStartupFilter`

- [ ] **Step 1: Write the failing tests**

Add to `SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Last_startup_filter_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastStartupFilter = "Toolkit" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastStartupFilter":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal("Toolkit", loaded.Value!.LastStartupFilter);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastStartupFilter);
}
```

Create `tests/Toolkit.Core.Tests/StartupServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class StartupServiceTests
{
    private sealed class FakeStartup : IStartupSource
    {
        public List<(string Name, bool Enabled)> Changes { get; } = [];
        public CoreResult<IReadOnlyList<StartupEntry>> ListResult { get; set; } =
            CoreResult<IReadOnlyList<StartupEntry>>.Success([]);
        public CoreResult<bool> SetResult { get; set; } = CoreResult<bool>.Success(true);

        public CoreResult<IReadOnlyList<StartupEntry>> List() => ListResult;

        public CoreResult<bool> SetEnabled(StartupEntry entry, bool enabled)
        {
            Changes.Add((entry.Name, enabled));
            return SetResult;
        }
    }

    private sealed class FakeServices : IServiceSource
    {
        public List<(string Name, string StartType)> Changes { get; } = [];
        public CoreResult<IReadOnlyList<ServiceEntry>> ListResult { get; set; } =
            CoreResult<IReadOnlyList<ServiceEntry>>.Success([]);
        public CoreResult<bool> SetResult { get; set; } = CoreResult<bool>.Success(true);

        public CoreResult<IReadOnlyList<ServiceEntry>> List() => ListResult;

        public CoreResult<bool> SetStartType(string serviceName, string startType)
        {
            Changes.Add((serviceName, startType));
            return SetResult;
        }
    }

    private static StartupEntry Start(string name, string place, bool enabled = true) =>
        new(name, place, name + ".exe", enabled);

    private static ServiceEntry Service(string display, string name, string startType) =>
        new(display, name, startType, startType is "Automatic" or "Manual" or "Boot" or "System");

    [Fact]
    public void Startup_rows_sort_by_name_then_place()
    {
        var source = new FakeStartup
        {
            ListResult = CoreResult<IReadOnlyList<StartupEntry>>.Success(
            [
                Start("beta", "User Startup"),
                Start("Alpha", "Machine Startup"),
                Start("Alpha", "User Run"),
                Start("Alpha", "Machine Run")
            ])
        };

        var listed = StartupService.ListStartup(source);

        Assert.True(listed.Ok);
        Assert.Equal(
            ["User Run", "Machine Run", "Machine Startup", "User Startup"],
            listed.Value!.Select(item => item.Place));
        Assert.Equal(["Alpha", "Alpha", "Alpha", "beta"], listed.Value.Select(item => item.Name));
    }

    [Fact]
    public void Service_rows_sort_by_display_name_then_service_name()
    {
        var source = new FakeServices
        {
            ListResult = CoreResult<IReadOnlyList<ServiceEntry>>.Success(
            [
                Service("beta", "BetaSvc", "Manual"),
                Service("Alpha", "Zulu", "Automatic"),
                Service("Alpha", "AlphaSvc", "Disabled")
            ])
        };

        var listed = StartupService.ListServices(source);

        Assert.True(listed.Ok);
        Assert.Equal(["AlphaSvc", "Zulu", "BetaSvc"], listed.Value!.Select(item => item.ServiceName));
    }

    [Fact]
    public void Blank_service_display_name_loads_as_the_service_name()
    {
        var source = new FakeServices
        {
            ListResult = CoreResult<IReadOnlyList<ServiceEntry>>.Success(
            [
                new ServiceEntry("", "PlainSvc", "Manual", true),
                new ServiceEntry("   ", "SpaceSvc", "Disabled", false)
            ])
        };

        var listed = StartupService.ListServices(source);

        Assert.True(listed.Ok);
        Assert.Equal(["PlainSvc", "SpaceSvc"], listed.Value!.Select(item => item.DisplayName));
        Assert.True(listed.Value[0].Enabled);
        Assert.False(listed.Value[1].Enabled);
    }

    [Fact]
    public void Filter_matches_startup_name_and_service_display_name()
    {
        var startup = StartupService.FilterStartup(
        [
            Start("Toolkit Helper", "User Run"),
            Start("notepad", "User Run")
        ], "tool");
        var services = StartupService.FilterServices(
        [
            Service("Toolkit Service", "ToolkitSvc", "Manual"),
            Service("notepad", "NoteSvc", "Manual")
        ], "tool");

        Assert.Equal(["Toolkit Helper"], startup.Select(item => item.Name));
        Assert.Equal(["Toolkit Service"], services.Select(item => item.DisplayName));
        Assert.Equal(2, StartupService.FilterStartup(
        [
            Start("Toolkit Helper", "User Run"),
            Start("notepad", "User Run")
        ], "").Count);
        Assert.Equal(2, StartupService.FilterServices(
        [
            Service("Toolkit Service", "ToolkitSvc", "Manual"),
            Service("notepad", "NoteSvc", "Manual")
        ], "").Count);
    }

    [Fact]
    public void Failed_lists_surface_the_read_error()
    {
        var startup = new FakeStartup
        {
            ListResult = CoreResult<IReadOnlyList<StartupEntry>>.Fail("The startup list could not be read.")
        };
        var services = new FakeServices
        {
            ListResult = CoreResult<IReadOnlyList<ServiceEntry>>.Fail("The service list could not be read.")
        };

        Assert.Equal("The startup list could not be read.", StartupService.ListStartup(startup).Error);
        Assert.Equal("The service list could not be read.", StartupService.ListServices(services).Error);
    }

    [Fact]
    public void Enable_and_disable_skip_an_item_already_in_that_state()
    {
        var startup = new FakeStartup();
        var services = new FakeServices();

        Assert.Equal("Already enabled.", StartupService.EnableStartup(startup, Start("One", "User Run")).Error);
        Assert.Equal("Already disabled.", StartupService.DisableService(services, Service("Off", "OffSvc", "Disabled")).Error);
        Assert.Empty(startup.Changes);
        Assert.Empty(services.Changes);
    }

    [Fact]
    public void Enable_and_disable_call_the_source()
    {
        var startup = new FakeStartup();
        var services = new FakeServices();

        Assert.True(StartupService.DisableStartup(startup, Start("One", "User Run")).Ok);
        Assert.True(StartupService.EnableService(services, Service("Off", "OffSvc", "Disabled")).Ok);
        Assert.Equal([("One", false)], startup.Changes);
        Assert.Equal([("OffSvc", "Manual")], services.Changes);
    }

    [Fact]
    public void Failed_change_surfaces_the_source_error()
    {
        var startup = new FakeStartup { SetResult = CoreResult<bool>.Fail("Access denied.") };

        var result = StartupService.DisableStartup(startup, Start("One", "User Run"));

        Assert.False(result.Ok);
        Assert.Equal("Access denied.", result.Error);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "FullyQualifiedName~StartupServiceTests|FullyQualifiedName~Last_startup_filter" -v q`

Expected: FAIL because `StartupService` and `LastStartupFilter` do not exist.

- [ ] **Step 3: Write the Core types and settings**

Create `src/Toolkit.Core/StartupEntry.cs`:

```csharp
namespace Toolkit.Core;

public sealed record StartupEntry(string Name, string Place, string Command, bool Enabled);
```

Create `src/Toolkit.Core/ServiceEntry.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ServiceEntry(string DisplayName, string ServiceName, string StartType, bool Enabled);
```

Create `src/Toolkit.Core/IStartupSource.cs`:

```csharp
namespace Toolkit.Core;

public interface IStartupSource
{
    CoreResult<IReadOnlyList<StartupEntry>> List();
    CoreResult<bool> SetEnabled(StartupEntry entry, bool enabled);
}
```

Create `src/Toolkit.Core/IServiceSource.cs`:

```csharp
namespace Toolkit.Core;

public interface IServiceSource
{
    CoreResult<IReadOnlyList<ServiceEntry>> List();
    CoreResult<bool> SetStartType(string serviceName, string startType);
}
```

Create `src/Toolkit.Core/StartupService.cs`:

```csharp
namespace Toolkit.Core;

public static class StartupService
{
    public static CoreResult<IReadOnlyList<StartupEntry>> ListStartup(IStartupSource source)
    {
        var listed = source.List();
        if (!listed.Ok)
            return CoreResult<IReadOnlyList<StartupEntry>>.Fail("The startup list could not be read.");

        var rows = (listed.Value ?? []).ToList();
        rows.Sort(CompareStartup);
        return CoreResult<IReadOnlyList<StartupEntry>>.Success(rows);
    }

    public static CoreResult<IReadOnlyList<ServiceEntry>> ListServices(IServiceSource source)
    {
        var listed = source.List();
        if (!listed.Ok)
            return CoreResult<IReadOnlyList<ServiceEntry>>.Fail("The service list could not be read.");

        var rows = new List<ServiceEntry>();
        foreach (var item in listed.Value ?? [])
        {
            var display = string.IsNullOrWhiteSpace(item.DisplayName) ? item.ServiceName : item.DisplayName;
            var enabled = item.StartType is "Automatic" or "Manual" or "Boot" or "System";
            rows.Add(item with { DisplayName = display, Enabled = enabled });
        }

        rows.Sort(CompareServices);
        return CoreResult<IReadOnlyList<ServiceEntry>>.Success(rows);
    }

    public static IReadOnlyList<StartupEntry> FilterStartup(IReadOnlyList<StartupEntry> items, string filter)
    {
        if (filter.Length == 0)
            return items;
        return items.Where(item => item.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static IReadOnlyList<ServiceEntry> FilterServices(IReadOnlyList<ServiceEntry> items, string filter)
    {
        if (filter.Length == 0)
            return items;
        return items.Where(item => item.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static CoreResult<bool> EnableStartup(IStartupSource source, StartupEntry entry)
    {
        if (entry.Enabled)
            return CoreResult<bool>.Fail("Already enabled.");
        return source.SetEnabled(entry, true);
    }

    public static CoreResult<bool> DisableStartup(IStartupSource source, StartupEntry entry)
    {
        if (!entry.Enabled)
            return CoreResult<bool>.Fail("Already disabled.");
        return source.SetEnabled(entry, false);
    }

    public static CoreResult<bool> EnableService(IServiceSource source, ServiceEntry entry)
    {
        if (entry.Enabled)
            return CoreResult<bool>.Fail("Already enabled.");
        return source.SetStartType(entry.ServiceName, "Manual");
    }

    public static CoreResult<bool> DisableService(IServiceSource source, ServiceEntry entry)
    {
        if (!entry.Enabled)
            return CoreResult<bool>.Fail("Already disabled.");
        return source.SetStartType(entry.ServiceName, "Disabled");
    }

    private static int CompareStartup(StartupEntry left, StartupEntry right)
    {
        var name = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
        if (name != 0)
            return name;
        var place = PlaceRank(left.Place).CompareTo(PlaceRank(right.Place));
        if (place != 0)
            return place;
        return string.Compare(left.Name, right.Name, StringComparison.Ordinal);
    }

    private static int CompareServices(ServiceEntry left, ServiceEntry right)
    {
        var display = string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase);
        if (display != 0)
            return display;
        return string.Compare(left.ServiceName, right.ServiceName, StringComparison.Ordinal);
    }

    private static int PlaceRank(string place) => place switch
    {
        "User Run" => 0,
        "Machine Run" => 1,
        "User Startup" => 2,
        "Machine Startup" => 3,
        _ => 4
    };
}
```

In `SettingsDocument`, add the property after `LastProcessFilter`:

```csharp
public string LastProcessFilter { get; set; } = "";
public string LastStartupFilter { get; set; } = "";
```

In `FromJson`, add the null default after the `LastProcessFilter` line:

```csharp
document.LastProcessFilter ??= "";
document.LastStartupFilter ??= "";
```

CamelCase serialization already writes the JSON name `lastStartupFilter`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core tests/Toolkit.Core.Tests
git commit -m "feat: add startup and service rules"
```

Do not stage the plan file.

---

### Task 2: Startup and Services view

**Files:**
- Create: `src/Toolkit.App/Tools/Startup/WindowsStartupSource.cs`
- Create: `src/Toolkit.App/Tools/Startup/WindowsServiceSource.cs`
- Create: `src/Toolkit.App/Tools/Startup/StartupToolModule.cs`
- Create: `src/Toolkit.App/Tools/Startup/StartupViewModel.cs`
- Create: `src/Toolkit.App/Tools/Startup/StartupView.xaml`
- Create: `src/Toolkit.App/Tools/Startup/StartupView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `StartupService`, `IStartupSource`, `IServiceSource`, `LastStartupFilter`
- Produces: sidebar module `startup` / `Startup and Services`

- [ ] **Step 1: Implement WindowsStartupSource**

```csharp
using Microsoft.Win32;
using Toolkit.Core;

namespace Toolkit.App.Tools.Startup;

public sealed class WindowsStartupSource : IStartupSource
{
    public CoreResult<IReadOnlyList<StartupEntry>> List()
    {
        try
        {
            var rows = new List<StartupEntry>();
            ReadRun(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "User Run", rows);
            ReadRun(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", "Machine Run", rows);
            ReadRun(Registry.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Machine Run", rows);
            ReadFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "User Startup", rows);
            ReadFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Machine Startup", rows);
            return CoreResult<IReadOnlyList<StartupEntry>>.Success(rows);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<StartupEntry>>.Fail("The startup list could not be read.");
        }
    }

    public CoreResult<bool> SetEnabled(StartupEntry entry, bool enabled)
    {
        try
        {
            var (root, path) = ApprovedKey(entry);
            using var key = root.CreateSubKey(path, true) ?? throw new InvalidOperationException("The startup item could not be changed.");
            var bytes = new byte[12];
            bytes[0] = enabled ? (byte)0x02 : (byte)0x03;
            key.SetValue(entry.Name, bytes, RegistryValueKind.Binary);
            return CoreResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return CoreResult<bool>.Fail(ex.Message);
        }
    }

    private static void ReadRun(RegistryKey root, string path, string place, List<StartupEntry> rows)
    {
        using var key = root.OpenSubKey(path);
        if (key is null)
            return;
        foreach (var name in key.GetValueNames())
        {
            var command = key.GetValue(name)?.ToString() ?? "";
            rows.Add(new StartupEntry(name, place, command, IsEnabled(root, ApprovedPath(place, path), name)));
        }
    }

    private static void ReadFolder(string folder, string place, List<StartupEntry> rows)
    {
        if (!Directory.Exists(folder))
            return;
        foreach (var file in Directory.GetFiles(folder))
        {
            var name = Path.GetFileName(file);
            if (string.Equals(name, "desktop.ini", StringComparison.OrdinalIgnoreCase))
                continue;
            var root = place == "User Startup" ? Registry.CurrentUser : Registry.LocalMachine;
            rows.Add(new StartupEntry(name, place, file, IsEnabled(root, ApprovedPath(place, ""), name)));
        }
    }

    private static bool IsEnabled(RegistryKey root, string path, string name)
    {
        using var key = root.OpenSubKey(path);
        if (key?.GetValue(name) is not byte[] bytes || bytes.Length == 0)
            return true;
        return bytes[0] != 0x03;
    }

    private static (RegistryKey Root, string Path) ApprovedKey(StartupEntry entry) =>
        entry.Place switch
        {
            "User Run" => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"),
            "Machine Run" when IsWow(entry) => (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32"),
            "Machine Run" => (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"),
            "User Startup" => (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"),
            "Machine Startup" => (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"),
            _ => throw new InvalidOperationException("The startup item could not be changed.")
        };

    private static string ApprovedPath(string place, string runPath) => place switch
    {
        "User Run" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
        "Machine Run" when runPath.Contains("WOW6432Node", StringComparison.OrdinalIgnoreCase) => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32",
        "Machine Run" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
        "User Startup" => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder",
        _ => @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"
    };

    private static bool IsWow(StartupEntry entry)
    {
        using var wow = Registry.LocalMachine.OpenSubKey(@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run");
        using var native = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        var wowCommand = wow?.GetValue(entry.Name)?.ToString();
        var nativeCommand = native?.GetValue(entry.Name)?.ToString();
        if (wowCommand is null)
            return false;
        if (nativeCommand is null)
            return true;
        return string.Equals(wowCommand, entry.Command, StringComparison.Ordinal)
            && !string.Equals(nativeCommand, entry.Command, StringComparison.Ordinal);
    }
}
```

A missing Run key or Startup folder is an empty list for that place. Any other read failure fails the whole startup list. `SetEnabled` returns the exception message. Do not delete the Run value or the shortcut.

If the same machine Run name exists in both the 64-bit and 32-bit keys, keep both rows. `SetEnabled` for a Machine Run row writes `Run32` when that name exists only in the 32-bit key, or when both keys have the name and only the 32-bit command equals `entry.Command`. Otherwise it writes `Run`. When both keys have the same name and the same command, the write goes to `Run`.

- [ ] **Step 2: Implement WindowsServiceSource**

```csharp
using Microsoft.Win32;
using Toolkit.Core;

namespace Toolkit.App.Tools.Startup;

public sealed class WindowsServiceSource : IServiceSource
{
    public CoreResult<IReadOnlyList<ServiceEntry>> List()
    {
        try
        {
            using var services = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services")
                ?? throw new InvalidOperationException("The service list could not be read.");
            var rows = new List<ServiceEntry>();
            foreach (var name in services.GetSubKeyNames())
            {
                using var key = services.OpenSubKey(name);
                if (key is null)
                    continue;
                var type = Convert.ToInt32(key.GetValue("Type") ?? 0);
                if ((type & 0x30) == 0)
                    continue;
                var start = Convert.ToInt32(key.GetValue("Start") ?? 3);
                var startType = start switch
                {
                    0 => "Boot",
                    1 => "System",
                    2 => "Automatic",
                    3 => "Manual",
                    4 => "Disabled",
                    _ => "Manual"
                };
                var display = key.GetValue("DisplayName")?.ToString() ?? "";
                var enabled = startType is "Automatic" or "Manual" or "Boot" or "System";
                rows.Add(new ServiceEntry(display, name, startType, enabled));
            }

            return CoreResult<IReadOnlyList<ServiceEntry>>.Success(rows);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<ServiceEntry>>.Fail("The service list could not be read.");
        }
    }

    public CoreResult<bool> SetStartType(string serviceName, string startType)
    {
        try
        {
            var start = startType switch
            {
                "Manual" => 3,
                "Disabled" => 4,
                _ => throw new InvalidOperationException("The service could not be changed.")
            };
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + serviceName, true)
                ?? throw new InvalidOperationException("The service could not be changed.");
            key.SetValue("Start", start, RegistryValueKind.DWord);
            return CoreResult<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return CoreResult<bool>.Fail(ex.Message);
        }
    }
}
```

Skip a service key that disappears while it is being read. Include a service only when `Type` has the Win32 own-process or share-process bit. Do not start or stop the service.

- [ ] **Step 3: Implement the view model and view**

Create `src/Toolkit.App/Tools/Startup/StartupViewModel.cs`:

```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Startup;

public sealed record StartupRow(StartupEntry Entry, string Text)
{
    public override string ToString() => Text;
}

public sealed record ServiceRow(ServiceEntry Entry, string Text)
{
    public override string ToString() => Text;
}

public sealed class StartupViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IStartupSource _startup;
    private readonly IServiceSource _services;
    private IReadOnlyList<StartupEntry> _startupAll = [];
    private IReadOnlyList<ServiceEntry> _serviceAll = [];
    private IReadOnlyList<StartupRow> _startupRows = [];
    private IReadOnlyList<ServiceRow> _serviceRows = [];
    private StartupRow? _selectedStartup;
    private ServiceRow? _selectedService;
    private string _filter;
    private int _busy;
    private bool _startupFailed;
    private bool _serviceFailed;

    public StartupViewModel(
        SettingsDocument settings,
        ISettingsStore store,
        IStartupSource startup,
        IServiceSource services)
    {
        _store = store;
        _startup = startup;
        _services = services;
        _filter = settings.LastStartupFilter;
        RefreshCommand = new RelayCommand(Refresh, OnError);
        Refresh();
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

    public IReadOnlyList<StartupRow> StartupRows { get => _startupRows; private set => Set(ref _startupRows, value); }
    public IReadOnlyList<ServiceRow> ServiceRows { get => _serviceRows; private set => Set(ref _serviceRows, value); }
    public StartupRow? SelectedStartup { get => _selectedStartup; set => Set(ref _selectedStartup, value); }
    public ServiceRow? SelectedService { get => _selectedService; set => Set(ref _selectedService, value); }
    public ICommand RefreshCommand { get; }

    public void EnableStartup() => ChangeStartup(enable: true);
    public void DisableStartup() => ChangeStartup(enable: false);
    public void EnableService() => ChangeService(enable: true);
    public void DisableService() => ChangeService(enable: false);

    private void Refresh()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        Status = "";
        LoadBoth(doneStatus: null);
    }

    private void ChangeStartup(bool enable)
    {
        var selected = SelectedStartup;
        if (selected is null)
        {
            Status = "Select an item.";
            return;
        }

        if (enable && selected.Entry.Enabled)
        {
            Status = "Already enabled.";
            return;
        }

        if (!enable && !selected.Entry.Enabled)
        {
            Status = "Already disabled.";
            return;
        }

        if (!Confirm(enable))
            return;

        var entry = selected.Entry;
        Task.Run(() =>
        {
            CoreResult<bool> changed;
            try
            {
                changed = enable
                    ? StartupService.EnableStartup(_startup, entry)
                    : StartupService.DisableStartup(_startup, entry);
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
                return;
            }

            if (!changed.Ok)
            {
                Post(() =>
                {
                    try
                    {
                        Status = changed.Error!;
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _busy, 0);
                    }
                });
                return;
            }

            LoadBoth(enable ? "Enabled." : "Disabled.");
        });
    }

    private void ChangeService(bool enable)
    {
        var selected = SelectedService;
        if (selected is null)
        {
            Status = "Select an item.";
            return;
        }

        if (enable && selected.Entry.Enabled)
        {
            Status = "Already enabled.";
            return;
        }

        if (!enable && !selected.Entry.Enabled)
        {
            Status = "Already disabled.";
            return;
        }

        if (!Confirm(enable))
            return;

        var entry = selected.Entry;
        Task.Run(() =>
        {
            CoreResult<bool> changed;
            try
            {
                changed = enable
                    ? StartupService.EnableService(_services, entry)
                    : StartupService.DisableService(_services, entry);
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
                return;
            }

            if (!changed.Ok)
            {
                Post(() =>
                {
                    try
                    {
                        Status = changed.Error!;
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _busy, 0);
                    }
                });
                return;
            }

            LoadBoth(enable ? "Enabled." : "Disabled.");
        });
    }

    private bool Confirm(bool enable)
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return false;

        MessageBoxResult answer;
        try
        {
            answer = MessageBox.Show(
                enable ? "Enable this item?" : "Disable this item?",
                "Startup and Services",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
        }
        catch
        {
            Interlocked.Exchange(ref _busy, 0);
            throw;
        }

        if (answer != MessageBoxResult.Yes)
        {
            Interlocked.Exchange(ref _busy, 0);
            return false;
        }

        return true;
    }

    private void LoadBoth(string? doneStatus)
    {
        Task.Run(() =>
        {
            CoreResult<IReadOnlyList<StartupEntry>> startupResult;
            CoreResult<IReadOnlyList<ServiceEntry>> serviceResult;
            try
            {
                startupResult = StartupService.ListStartup(_startup);
                serviceResult = StartupService.ListServices(_services);
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
                return;
            }

            Post(() => ApplyLists(startupResult, serviceResult, doneStatus));
        });
    }

    private void ApplyLists(
        CoreResult<IReadOnlyList<StartupEntry>> startupResult,
        CoreResult<IReadOnlyList<ServiceEntry>> serviceResult,
        string? doneStatus)
    {
        try
        {
            _startupFailed = !startupResult.Ok;
            _serviceFailed = !serviceResult.Ok;
            _startupAll = startupResult.Ok ? startupResult.Value! : [];
            _serviceAll = serviceResult.Ok ? serviceResult.Value! : [];
            ShowFiltered();
            if (!_startupFailed && !_serviceFailed)
            {
                if (doneStatus is not null)
                    Status = doneStatus;
                RememberFilter();
            }
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void ShowFiltered()
    {
        var startup = StartupService.FilterStartup(_startupAll, Filter);
        var services = StartupService.FilterServices(_serviceAll, Filter);
        StartupRows = startup.Select(ToStartupRow).ToList();
        ServiceRows = services.Select(ToServiceRow).ToList();
        SelectedStartup = null;
        SelectedService = null;
        if (_startupFailed && _serviceFailed)
        {
            Status = "The startup list could not be read. The service list could not be read.";
            return;
        }

        if (_startupFailed)
        {
            Status = "The startup list could not be read.";
            return;
        }

        if (_serviceFailed)
        {
            Status = "The service list could not be read.";
            return;
        }

        Status = $"{startup.Count.ToString(CultureInfo.InvariantCulture)} startup items, {services.Count.ToString(CultureInfo.InvariantCulture)} services.";
    }

    private void RememberFilter()
    {
        _store.Current.LastStartupFilter = Filter;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private static StartupRow ToStartupRow(StartupEntry entry)
    {
        var state = entry.Enabled ? "Enabled" : "Disabled";
        return new StartupRow(entry, $"{entry.Name}  {entry.Place}  {entry.Command}  {state}");
    }

    private static ServiceRow ToServiceRow(ServiceEntry entry)
    {
        var state = entry.Enabled ? "Enabled" : "Disabled";
        return new ServiceRow(entry, $"{entry.DisplayName}  {entry.ServiceName}  {entry.StartType}  {state}");
    }

    private static void Post(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

A filter change filters the last lists and does not call Windows. When either list failed, `ShowFiltered` keeps that read error on the status line. A failed change returns before `LoadBoth`, so the current lists stay. `RememberFilter` runs only when both lists succeed, and again when the filter changes. A save failure replaces the status with `Settings could not be saved.`

Create `src/Toolkit.App/Tools/Startup/StartupView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Startup;

public partial class StartupView : UserControl
{
    public StartupView(StartupViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }

    private StartupViewModel Model => (StartupViewModel)DataContext;

    private void EnableStartup_Click(object sender, RoutedEventArgs e) => Model.EnableStartup();
    private void DisableStartup_Click(object sender, RoutedEventArgs e) => Model.DisableStartup();
    private void EnableService_Click(object sender, RoutedEventArgs e) => Model.EnableService();
    private void DisableService_Click(object sender, RoutedEventArgs e) => Model.DisableService();
}
```

Create `src/Toolkit.App/Tools/Startup/StartupToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Startup;

public sealed class StartupToolModule : IToolModule
{
    public string Id => "startup";
    public string Title => "Startup and Services";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new StartupView(new StartupViewModel(settings, store, new WindowsStartupSource(), new WindowsServiceSource()));
}
```

`StartupView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Startup.StartupView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="Filter" VerticalAlignment="Center" />
      <TextBox Width="360" Margin="8,0,8,0" Text="{Binding Filter, UpdateSourceTrigger=PropertyChanged}" />
      <Button Content="Refresh" Command="{Binding RefreshCommand}" />
    </StackPanel>
    <Grid>
      <Grid.RowDefinitions>
        <RowDefinition Height="*" />
        <RowDefinition Height="*" />
      </Grid.RowDefinitions>
      <DockPanel>
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
          <TextBlock Text="Startup" VerticalAlignment="Center" />
          <Button Content="Enable" Margin="8,0,0,0" Click="EnableStartup_Click" />
          <Button Content="Disable" Margin="8,0,0,0" Click="DisableStartup_Click" />
        </StackPanel>
        <ListBox ItemsSource="{Binding StartupRows}" SelectedItem="{Binding SelectedStartup}" DisplayMemberPath="Text" />
      </DockPanel>
      <DockPanel Grid.Row="1" Margin="0,8,0,0">
        <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
          <TextBlock Text="Services" VerticalAlignment="Center" />
          <Button Content="Enable" Margin="8,0,0,0" Click="EnableService_Click" />
          <Button Content="Disable" Margin="8,0,0,0" Click="DisableService_Click" />
        </StackPanel>
        <ListBox ItemsSource="{Binding ServiceRows}" SelectedItem="{Binding SelectedService}" DisplayMemberPath="Text" />
      </DockPanel>
    </Grid>
  </DockPanel>
</UserControl>
```

The filter box has no default button, so Enter does not enable or disable an item.

In `MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Startup;` and register the module after Duplicate Finder:

```csharp
            new DuplicateFinderToolModule(),
            new StartupToolModule()
```

- [ ] **Step 4: Build and test**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`
Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/Startup src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the startup and services view"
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

- Select Startup and Services.
- Confirm both lists load.
- Filter to a name that is on this PC and confirm both lists narrow.
- Select one enabled startup item that belongs to the current user, choose Disable, and decline. The item stays enabled.
- Disable again and confirm. The status is `Disabled.` and the row shows Disabled.
- Enable it again and confirm. The status is `Enabled.`
- Close, launch again, and confirm Startup and Services is selected and the filter is restored.
- Do not disable a machine startup item or a service during that check.
- Do not commit `toolkit-settings.json`.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix with message `fix: correct the startup and services manual check`.
