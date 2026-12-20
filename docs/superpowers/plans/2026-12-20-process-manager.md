# Process Manager Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that lists running processes, filters them by name, and ends one selected process after a confirm.

**Architecture:** `ProcessService` in `Toolkit.Core` lists, sorts, filters, and refuses to end Toolkit's own PID. `WindowsProcessSource` in `Toolkit.App` is the only type that uses `System.Diagnostics.Process`. The view loads and ends processes on a background thread and remembers the last filter.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Diagnostics.Process`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns listing rules, filtering, sorting, and the self-kill check. `Toolkit.App` owns the view and the real process list and kill.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass a fake process source. They never list or kill a live process, and they never call `WindowsProcessSource`.
- `WindowsProcessSource` is the only type that uses `System.Diagnostics.Process`.
- The filter is not trimmed. An empty filter keeps every row. Matching is a case-insensitive contains check on the process name.
- Memory is the working set in bytes. The row shows whole megabytes, rounded down: `workingSetBytes / (1024 * 1024)`.
- Rows are ordered by name ignoring case. When two names compare equal ignoring case, the smaller PID comes first. When that also ties, the ordinal name order decides.
- End Process refuses Toolkit's own PID and does not call the source. Any other selected PID is passed to the source.
- Settings remember the last filter only.
- List, Refresh, and End Process run off the UI thread, using the same busy-flag pattern as Ping. Filtering uses the last successful list and does not call Windows again.
- There is no timer and no automatic refresh.
- Sidebar entry `process` / Process Manager, after Ping.
- List or filter success: `{n} processes.`
- No selection: `Select a process.`
- Toolkit selected: `Toolkit cannot end itself.`
- List failure: `The process list could not be read.`
- End failure: `The process could not be ended.`
- End success: `Ended {name} ({pid}).`
- Success that cannot be saved: `Settings could not be saved.`
- Work on branch `cursor/process-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/ProcessEntry.cs`
- Create: `src/Toolkit.Core/IProcessSource.cs`
- Create: `src/Toolkit.Core/ProcessService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `LastProcessFilter`
- Create: `tests/Toolkit.Core.Tests/ProcessServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Process/WindowsProcessSource.cs`
- Create: `src/Toolkit.App/Tools/Process/ProcessToolModule.cs`
- Create: `src/Toolkit.App/Tools/Process/ProcessViewModel.cs`
- Create: `src/Toolkit.App/Tools/Process/ProcessView.xaml`
- Create: `src/Toolkit.App/Tools/Process/ProcessView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Ping

The WPF folder is `Tools/Process` and the namespace is `Toolkit.App.Tools.Process`. `WindowsProcessSource` must use the fully qualified `System.Diagnostics.Process` type so the name does not bind to the tool namespace.

---

### Task 1: Settings and ProcessService

**Files:**
- Create the Core types listed above
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/ProcessServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `ProcessEntry`, `IProcessSource.List`, `IProcessSource.End`, `ProcessService.List`, `ProcessService.Filter`, `ProcessService.End`, `SettingsDocument.LastProcessFilter`

- [ ] **Step 1: Write the failing tests**

Add to `SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Last_process_filter_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastProcessFilter = "Toolkit" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastProcessFilter":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal("Toolkit", loaded.Value!.LastProcessFilter);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastProcessFilter);
}
```

Create `tests/Toolkit.Core.Tests/ProcessServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ProcessServiceTests
{
    private sealed class FakeSource : IProcessSource
    {
        public List<int> Ended { get; } = [];
        public CoreResult<IReadOnlyList<ProcessEntry>> ListResult { get; set; } =
            CoreResult<IReadOnlyList<ProcessEntry>>.Success([]);
        public CoreResult<bool> EndResult { get; set; } = CoreResult<bool>.Success(true);

        public CoreResult<IReadOnlyList<ProcessEntry>> List() => ListResult;

        public CoreResult<bool> End(int pid)
        {
            Ended.Add(pid);
            return EndResult;
        }
    }

    private static ProcessEntry Entry(string name, int pid, long bytes = 0) =>
        new(name, pid, bytes);

    [Fact]
    public void List_sorts_by_name_ignore_case_then_pid()
    {
        var source = new FakeSource
        {
            ListResult = CoreResult<IReadOnlyList<ProcessEntry>>.Success(
            [
                Entry("notepad", 30),
                Entry("Toolkit", 20),
                Entry("chrome", 10),
                Entry("toolkit", 5)
            ])
        };

        var result = ProcessService.List(source);

        Assert.True(result.Ok);
        Assert.Equal(["chrome", "toolkit", "Toolkit", "notepad"], result.Value!.Select(row => row.Name));
        Assert.Equal([10, 5, 20, 30], result.Value!.Select(row => row.Pid));
    }

    [Fact]
    public void Filter_matches_name_contains_ignore_case()
    {
        var rows = new[]
        {
            Entry("Toolkit", 1),
            Entry("MyToolkitHost", 2),
            Entry("notepad", 3)
        };

        var filtered = ProcessService.Filter(rows, "tool");
        var all = ProcessService.Filter(rows, "");

        Assert.Equal(["Toolkit", "MyToolkitHost"], filtered.Select(row => row.Name));
        Assert.Equal(3, all.Count);
    }

    [Fact]
    public void List_failure_uses_fixed_message()
    {
        var source = new FakeSource
        {
            ListResult = CoreResult<IReadOnlyList<ProcessEntry>>.Fail("ignored")
        };

        var result = ProcessService.List(source);

        Assert.False(result.Ok);
        Assert.Equal("The process list could not be read.", result.Error);
    }

    [Fact]
    public void End_refuses_own_pid_without_calling_source()
    {
        var source = new FakeSource();

        var result = ProcessService.End(source, 44, 44);

        Assert.False(result.Ok);
        Assert.Equal("Toolkit cannot end itself.", result.Error);
        Assert.Empty(source.Ended);
    }

    [Fact]
    public void End_success_records_pid()
    {
        var source = new FakeSource();

        var result = ProcessService.End(source, 77, 44);

        Assert.True(result.Ok);
        Assert.Equal([77], source.Ended);
    }

    [Fact]
    public void End_failure_uses_fixed_message()
    {
        var source = new FakeSource
        {
            EndResult = CoreResult<bool>.Fail("ignored")
        };

        var result = ProcessService.End(source, 77, 44);

        Assert.False(result.Ok);
        Assert.Equal("The process could not be ended.", result.Error);
        Assert.Equal([77], source.Ended);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "FullyQualifiedName~ProcessService|FullyQualifiedName~Last_process_filter" -v q`

Expected: FAIL (types or property missing).

- [ ] **Step 3: Implement**

Add `LastProcessFilter` after `LastPingHost` on `SettingsDocument`, default `""`, coalesce null in `FromJson` with `document.LastProcessFilter ??= "";`.

Create the Core files:

```csharp
namespace Toolkit.Core;

public sealed record ProcessEntry(
    string Name,
    int Pid,
    long WorkingSetBytes);
```

```csharp
namespace Toolkit.Core;

public interface IProcessSource
{
    CoreResult<IReadOnlyList<ProcessEntry>> List();
    CoreResult<bool> End(int pid);
}
```

```csharp
namespace Toolkit.Core;

public static class ProcessService
{
    public static CoreResult<IReadOnlyList<ProcessEntry>> List(IProcessSource source)
    {
        var list = source.List();
        if (!list.Ok)
            return CoreResult<IReadOnlyList<ProcessEntry>>.Fail("The process list could not be read.");

        var sorted = list.Value!
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Pid)
            .ThenBy(row => row.Name, StringComparer.Ordinal)
            .ToList();
        return CoreResult<IReadOnlyList<ProcessEntry>>.Success(sorted);
    }

    public static IReadOnlyList<ProcessEntry> Filter(IReadOnlyList<ProcessEntry> processes, string filter)
    {
        if (filter.Length == 0)
            return processes;

        return processes
            .Where(row => row.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public static CoreResult<bool> End(IProcessSource source, int pid, int selfPid)
    {
        if (pid == selfPid)
            return CoreResult<bool>.Fail("Toolkit cannot end itself.");

        var end = source.End(pid);
        if (!end.Ok)
            return CoreResult<bool>.Fail("The process could not be ended.");

        return CoreResult<bool>.Success(true);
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
git commit -m "feat: add process service"
```

Do not stage the plan file.

---

### Task 2: Process view

**Files:**
- Create: `src/Toolkit.App/Tools/Process/WindowsProcessSource.cs`
- Create: `src/Toolkit.App/Tools/Process/ProcessToolModule.cs`
- Create: `src/Toolkit.App/Tools/Process/ProcessViewModel.cs`
- Create: `src/Toolkit.App/Tools/Process/ProcessView.xaml`
- Create: `src/Toolkit.App/Tools/Process/ProcessView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `ProcessService.List`, `ProcessService.Filter`, `ProcessService.End`, `IProcessSource`, `LastProcessFilter`
- Produces: sidebar module `process` / `Process Manager`

- [ ] **Step 1: Implement WindowsProcessSource**

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.Process;

public sealed class WindowsProcessSource : IProcessSource
{
    public CoreResult<IReadOnlyList<ProcessEntry>> List()
    {
        System.Diagnostics.Process[] processes;
        try
        {
            processes = System.Diagnostics.Process.GetProcesses();
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<ProcessEntry>>.Fail("The process list could not be read.");
        }

        var rows = new List<ProcessEntry>();
        foreach (var process in processes)
        {
            try
            {
                rows.Add(new ProcessEntry(process.ProcessName, process.Id, process.WorkingSet64));
            }
            catch (Exception)
            {
            }
            finally
            {
                process.Dispose();
            }
        }

        return CoreResult<IReadOnlyList<ProcessEntry>>.Success(rows);
    }

    public CoreResult<bool> End(int pid)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            process.Kill();
            return CoreResult<bool>.Success(true);
        }
        catch (Exception)
        {
            return CoreResult<bool>.Fail("The process could not be ended.");
        }
    }
}
```

Do not let exceptions escape `List` or `End`. Skip a process that exits while it is being read.

- [ ] **Step 2: Implement the view model and view**

Mirror `PingViewModel` busy-flag and `Post` dispatcher pattern.

`ProcessViewModel`:
- Restore `LastProcessFilter` on open. Then load the list.
- Keep the last successful unfiltered list. `Filter` changes call `ProcessService.Filter` on that list and do not call Windows.
- `RefreshCommand` and `EndCommand` share one busy flag. Refresh clears `Status`, then `Task.Run` for `ProcessService.List`.
- End Process with no selected row sets `Select a process.` and does not confirm.
- End Process with a selected row shows `MessageBox` Yes/No with text `End {name} ({pid})?`. No leaves the list and status unchanged. Yes runs `ProcessService.End(_source, pid, Environment.ProcessId)` on a background thread.
- A successful end reloads the list, keeps the current filter, and sets status `Ended {name} ({pid}).`
- Row text: `{Name}  {Pid}  {WorkingSetBytes / (1024 * 1024)} MB` with invariant digits and no thousands separator.
- Success status: `{n} processes.` for the visible rows.
- Successful list or filter change saves `LastProcessFilter`.
- Failure of list: clear rows, show the error, do not change the saved filter.
- Failure of end: keep the rows, show the error, do not change the saved filter.
- Save failure after a successful list or filter: keep the rows, status `Settings could not be saved.`
- Enter in the filter box does not end a process.
- Pass Toolkit's PID with `Environment.ProcessId`.

`ProcessView.xaml`: DockPanel with bottom status, top row for Filter + Refresh + End Process, then a ListBox of rows with selection bound to the selected row. Match existing Margin `12` and horizontal stacks used by Ping. No new styles.

`ProcessToolModule`: id `process`, title `Process Manager`, create view with `new WindowsProcessSource()`.

Register `new ProcessToolModule()` after `new PingToolModule()` in `MainWindow.xaml.cs`. Add `using Toolkit.App.Tools.Process;`.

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
git add src/Toolkit.App/Tools/Process src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the process manager view"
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

- Select Process Manager.
- Confirm the list is not empty.
- Filter to `Toolkit` and confirm Toolkit is listed.
- Select Toolkit, click End Process, confirm, and check that the status is `Toolkit cannot end itself.`
- Close and reopen the tool (or restart the app) and confirm the filter is still `Toolkit`.
- Do not end any other process during that check.
- Do not commit `toolkit-settings.json`.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix with message `fix: correct the process manager manual check`.
