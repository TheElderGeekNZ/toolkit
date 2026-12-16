# Disk Analyzer Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that shows what is using space in one folder.

**Architecture:** `FolderUsage` in `Toolkit.Core` summarizes an in-memory listing: direct children, folder totals, skipped unreadable folders, and links that are not opened. `WindowsFolderListing` in `Toolkit.App` is the only type that reads the disk. The view picks a folder, scans, and shows name, kind, and size.

**Tech Stack:** C# on .NET 10, WPF, xUnit. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns the size rules. `Toolkit.App` owns the view and the disk access.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass an in-memory listing. They never create a file, and they never call `WindowsFolderListing`.
- `WindowsFolderListing` is the only type that reads a directory. It includes hidden files and hidden directories.
- A folder path is blank when its length is 0, or when every character is a space (`U+0020`). A tab is not a space. The path is not trimmed.
- The rows are the direct children of the chosen folder. A nested file adds to its folder's size and does not get its own row.
- A file's size is its length in bytes. A normal folder's size is the sum of everything under it. A link's size is the length reported for that link, and the link is not opened.
- `WindowsFolderListing` reports length 0 for a directory and for a link.
- A link is a reparse point. A directory link is shown as `Link`, not `Folder`.
- An unreadable folder under the chosen folder counts as one skip and adds nothing for the missing part.
- If the chosen folder itself cannot be read, the scan fails with `That folder could not be read.`
- Rows are ordered by size, largest first, then `OrdinalIgnoreCase`, then `Ordinal`.
- The scan runs on the UI thread.
- Nothing in this tool deletes, moves, or renames a file.
- Sidebar entry `disk` / Disk Analyzer, after Quick Notes.
- Blank path: `Choose a folder.`
- Overflow: `That folder is too large.`
- Success: `Skipped 0 folders.`, `Skipped 1 folder.`, or `Skipped N folders.`
- Success that cannot be saved: `Settings could not be saved.`
- Work on branch `disk-analyzer` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/FolderChild.cs`, `IFolderListing.cs`, `UsageRow.cs`, `UsageReport.cs`, `FolderUsage.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `LastDiskFolder`
- Create: `tests/Toolkit.Core.Tests/FolderUsageTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Disk/WindowsFolderListing.cs`
- Create: `src/Toolkit.App/Tools/Disk/DiskAnalyzerToolModule.cs`
- Create: `src/Toolkit.App/Tools/Disk/DiskAnalyzerViewModel.cs`
- Create: `src/Toolkit.App/Tools/Disk/DiskAnalyzerView.xaml`
- Create: `src/Toolkit.App/Tools/Disk/DiskAnalyzerView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Quick Notes

---

### Task 1: Settings and FolderUsage

**Files:**
- Create the Core types listed above
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/FolderUsageTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

- [ ] **Step 1: Write the failing tests**

Add to `SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Last_disk_folder_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastDiskFolder = @"C:\data" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastDiskFolder":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal(@"C:\data", loaded.Value!.LastDiskFolder);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastDiskFolder);
}
```

Create `FolderUsageTests.cs` with an in-memory listing that records each directory it was asked to list, and cover every case in the spec Testing section. Use `Value!` before indexers.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "FullyQualifiedName~FolderUsage|FullyQualifiedName~Last_disk_folder" -v q`

Expected: FAIL (types or property missing).

- [ ] **Step 3: Implement**

Add `LastDiskFolder` after `LastRenameNumber`, coalesce null in `FromJson`.

Implement `FolderUsage.Summarize`:
- Blank path → `Choose a folder.` without calling `List`
- Root `List` failure → `That folder could not be read.`
- Direct children become rows; recurse only into non-link directories
- Link size is `Length`; do not call `List` for a link
- Nested `List` failure → size 0 for that folder, `Skipped++`
- Checked addition; overflow → `That folder is too large.`
- Sort: size descending, then `StringComparer.OrdinalIgnoreCase`, then `StringComparer.Ordinal`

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
git commit -m "feat: summarize folder usage"
```

Do not stage the plan file.

---

### Task 2: Disk analyzer view

**Files:**
- Create: `src/Toolkit.App/Tools/Disk/*`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

- [ ] **Step 1: Implement WindowsFolderListing**

Enumerate immediate children with `Directory.EnumerateFileSystemEntries`. Include hidden entries. `IsLink` when `FileAttributes.ReparsePoint` is set. `Length` is the file length for a normal file, else 0. Map `UnauthorizedAccessException`, `IOException`, and `SecurityException` to a failed `CoreResult`.

- [ ] **Step 2: Implement the view model and view**

Mirror `FileRenamerViewModel` without rename:
- Restore `LastDiskFolder` on open. Rows empty. Status empty.
- `ChooseFolder` sets the folder and always clears rows and status.
- Folder setter clears rows and status only when the text changes.
- `Scan` runs `FolderUsage.Summarize` with `WindowsFolderListing`.
- Success: show rows, set status from `Skipped`, save `LastDiskFolder`.
- Failure: clear rows, show the error, do not change the saved folder.
- Save failure after success: keep rows, status `Settings could not be saved.`
- Enter in the folder box runs Scan. Browse uses `OpenFolderDialog` and `ChooseFolder`.

Register `new DiskAnalyzerToolModule()` after `QuickNotesToolModule`. Module id `disk`, title `Disk Analyzer`.

List columns: name, kind, size as decimal digits with no thousands separator.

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
git add src/Toolkit.App/Tools/Disk src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the disk analyzer view"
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

- Select Disk Analyzer.
- Create a temporary folder that contains `note.txt` with the five bytes `hello`, and a subfolder `pics` that contains `a.txt` with the three bytes `abc`.
- Scan that folder. The list shows `note.txt`, `File`, `5`, then `pics`, `Folder`, `3`. The status is `Skipped 0 folders.`
- Do not delete either file with the tool. Delete the temporary folder when the check is finished.
- Do not commit `toolkit-settings.json`.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix with message `fix: correct the disk analyzer manual check`.
