# Duplicate Finder Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that finds duplicate files under several folders and can copy, move, delete, or merge them.

**Architecture:** `DuplicateFinder.Group` in `Toolkit.Core` turns in-memory file records into duplicate groups. It never reads the disk. `WindowsDuplicateScan` walks folders, hashes non-empty files, and performs copy, move, and delete. The view keeps the folder list, runs the scan in the background, and asks before every file change.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Text.Json`, SHA-256. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns the grouping rules. `Toolkit.App` owns the view, the folder walk, the file hash, and copy, move, delete, and merge.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass file records in memory. They never create, read, hash, copy, move, or delete a real file.
- The user can add several folders. Each folder is scanned with every subfolder.
- A folder path is stored as returned by the browse dialog. It is not trimmed.
- A folder path is blank when its length is 0, or when every character is a space (`U+0020`). A tab is not a space.
- Two folder paths are the same when they compare equal with `StringComparison.OrdinalIgnoreCase`.
- Junctions and symbolic links are skipped. A directory link is not entered. A file link is not hashed. A skipped link does not increase the skip count.
- Hidden files and hidden folders are included.
- A non-empty file is hashed with SHA-256. The hash is lowercase hex. The app hashes the file bytes. Core does not read a file.
- Two non-empty files are duplicates when their sizes are equal and their hashes are equal with an ordinal comparison. File names do not have to match.
- An empty file has size 0. Empty files are not hashed. Two empty files are duplicates only when their file names compare equal with `StringComparison.OrdinalIgnoreCase`.
- A group is shown only when it contains two or more files.
- The scan runs in the background. The window stays usable.
- Nothing is preselected. The user chooses the file to keep or act on.
- Delete removes only the selected file, even when it is the last copy.
- Merge keeps the selected file and deletes the other files in that group.
- Copy and Move ask for a destination folder with Browse each time.
- Every copy, move, delete, and merge asks first.
- A destination that already contains that file name is not overwritten.
- The grouping rules never touch the disk.
- Sidebar entry `duplicates` / Duplicate Finder, after Code Snippets.
- Scan or Add with no usable folder: `Add a folder.`
- Add of a folder already in the list: `That folder is already in the list.`
- Remove with no folder selected: `Select a folder.`
- Copy, Move, Delete, or Merge with nothing selected: `Select a file.` The action does not ask.
- Merge when the group has only the selected file: `Nothing else to merge.` Merge does not ask.
- Destination already has that file name: `A file with that name already exists.`
- Scan finds groups: `Found 3 groups.` The number is the group count. The word stays `groups` when the count is 1.
- Scan finds none: `No duplicates.`
- Scan skipped unreadable items: the status adds ` Skipped 2.` The number is the skip count.
- A chosen folder could not be read: the status starts with `That folder could not be read.`
- Scan is running: `Scanning.`
- Delete succeeds: `Deleted.`
- Merge succeeds: `Merged.`
- Copy succeeds: `Copied.`
- Move succeeds: `Moved.`
- Folder list cannot be saved: `Settings could not be saved.`
- The confirm questions are `Delete this file?`, `Merge this group?`, `Copy this file?`, and `Move this file?` The title is `Duplicate Finder`. No leaves the list, the selection, and the status unchanged.
- Work on branch `cursor/duplicate-finder-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/DuplicateFile.cs`
- Create: `src/Toolkit.Core/DuplicateGroup.cs`
- Create: `src/Toolkit.Core/DuplicateFinder.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `DuplicateFolders`
- Create: `tests/Toolkit.Core.Tests/DuplicateFinderTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateScanResult.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/WindowsDuplicateScan.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateFinderToolModule.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateFinderViewModel.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateFinderView.xaml`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateFinderView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Code Snippets

The WPF folder is `Tools/Duplicates` and the namespace is `Toolkit.App.Tools.Duplicates`.

A file path uses the same blank rule as a folder path: length 0, or every character is a space.

---

### Task 1: Settings and DuplicateFinder

**Files:**
- Create: `src/Toolkit.Core/DuplicateFile.cs`
- Create: `src/Toolkit.Core/DuplicateGroup.cs`
- Create: `src/Toolkit.Core/DuplicateFinder.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/DuplicateFinderTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `DuplicateFile`, `DuplicateGroup`, `DuplicateFinder.Group`, `SettingsDocument.DuplicateFolders`

- [ ] **Step 1: Write the failing tests**

Add to `SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Duplicate_folders_round_trip_and_nulls_load_empty()
{
    var document = new SettingsDocument
    {
        DuplicateFolders = ["C:\\a", "C:\\b"]
    };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"duplicateFolders":null}""");
    var nullEntry = SettingsDocument.FromJson("""{"duplicateFolders":[null,"   ","C:\\a","\t"]}""");

    Assert.True(loaded.Ok);
    Assert.Equal(["C:\\a", "C:\\b"], loaded.Value!.DuplicateFolders);
    Assert.True(missing.Ok);
    Assert.Empty(missing.Value!.DuplicateFolders);
    Assert.True(nullEntry.Ok);
    Assert.Equal(["C:\\a", "\t"], nullEntry.Value!.DuplicateFolders);
}
```

Create `tests/Toolkit.Core.Tests/DuplicateFinderTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class DuplicateFinderTests
{
    private static DuplicateFile File(string path, string name, long size, string hash) =>
        new(path, name, size, hash);

    [Fact]
    public void Non_empty_files_group_by_size_and_hash()
    {
        var groups = DuplicateFinder.Group(
        [
            File(@"C:\b\same.txt", "same.txt", 4, "aa"),
            File(@"C:\a\other.txt", "other.txt", 4, "aa"),
            File(@"C:\a\diff.txt", "diff.txt", 4, "bb"),
            File(@"C:\a\size.txt", "size.txt", 5, "aa"),
            File(@"C:\a\alone.txt", "alone.txt", 9, "cc")
        ]);

        Assert.Single(groups);
        Assert.Equal([@"C:\a\other.txt", @"C:\b\same.txt"], groups[0].Files.Select(file => file.Path));
        Assert.Equal("other.txt", groups[0].Files[0].Name);
    }

    [Fact]
    public void Empty_files_group_only_when_the_names_match()
    {
        var groups = DuplicateFinder.Group(
        [
            File(@"C:\b\notes.txt", "notes.txt", 0, ""),
            File(@"C:\a\Notes.TXT", "Notes.TXT", 0, "ignored"),
            File(@"C:\a\other.txt", "other.txt", 0, ""),
            File(@"C:\a\notes.txt", "notes.txt", 3, "aa")
        ]);

        Assert.Single(groups);
        Assert.Equal([@"C:\a\Notes.TXT", @"C:\b\notes.txt"], groups[0].Files.Select(file => file.Path));
    }

    [Fact]
    public void Nulls_blanks_and_negative_sizes_are_dropped_and_groups_are_ordered()
    {
        var groups = DuplicateFinder.Group(
        [
            null!,
            File("   ", "blank", 8, "zz"),
            File(@"C:\small\b.txt", "b.txt", 2, "bb"),
            File(@"C:\small\a.txt", "a.txt", 2, "bb"),
            File(@"C:\big\b.txt", "b.txt", 9, "aa"),
            File(@"C:\big\a.txt", "a.txt", 9, "aa"),
            File(@"C:\neg.txt", "neg.txt", -1, "aa"),
            new DuplicateFile(null!, null!, 4, null!)
        ]);

        Assert.Empty(DuplicateFinder.Group(null));
        Assert.Equal(2, groups.Count);
        Assert.Equal(9, groups[0].Files[0].Size);
        Assert.Equal([@"C:\big\a.txt", @"C:\big\b.txt"], groups[0].Files.Select(file => file.Path));
        Assert.Equal(2, groups[1].Files[0].Size);
        Assert.Equal([@"C:\small\a.txt", @"C:\small\b.txt"], groups[1].Files.Select(file => file.Path));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj -v q`

Expected: FAIL because `DuplicateFinder` and `DuplicateFile` are missing.

- [ ] **Step 3: Write the implementation**

Create `src/Toolkit.Core/DuplicateFile.cs`:

```csharp
namespace Toolkit.Core;

public sealed record DuplicateFile(string Path, string Name, long Size, string Hash);
```

Create `src/Toolkit.Core/DuplicateGroup.cs`:

```csharp
namespace Toolkit.Core;

public sealed record DuplicateGroup(IReadOnlyList<DuplicateFile> Files);
```

Create `src/Toolkit.Core/DuplicateFinder.cs`:

```csharp
namespace Toolkit.Core;

public static class DuplicateFinder
{
    public static IReadOnlyList<DuplicateGroup> Group(IReadOnlyList<DuplicateFile>? files)
    {
        var cleaned = new List<DuplicateFile>();
        if (files is not null)
        {
            foreach (var file in files)
            {
                if (file is null)
                    continue;

                var path = file.Path ?? "";
                if (IsBlank(path) || file.Size < 0)
                    continue;

                cleaned.Add(new DuplicateFile(path, file.Name ?? "", file.Size, file.Hash ?? ""));
            }
        }

        var content = new Dictionary<(long Size, string Hash), List<DuplicateFile>>();
        var empty = new Dictionary<string, List<DuplicateFile>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in cleaned)
        {
            if (file.Size == 0)
            {
                if (!empty.TryGetValue(file.Name, out var list))
                {
                    list = [];
                    empty[file.Name] = list;
                }
                list.Add(file);
            }
            else
            {
                var key = (file.Size, file.Hash);
                if (!content.TryGetValue(key, out var list))
                {
                    list = [];
                    content[key] = list;
                }
                list.Add(file);
            }
        }

        var groups = new List<List<DuplicateFile>>();
        foreach (var list in content.Values.Concat(empty.Values))
        {
            if (list.Count < 2)
                continue;
            list.Sort((left, right) => string.Compare(left.Path, right.Path, StringComparison.Ordinal));
            groups.Add(list);
        }

        groups.Sort((left, right) =>
        {
            var size = right[0].Size.CompareTo(left[0].Size);
            if (size != 0)
                return size;
            return string.Compare(left[0].Path, right[0].Path, StringComparison.Ordinal);
        });

        return groups.Select(list => new DuplicateGroup(list)).ToList();
    }

    private static bool IsBlank(string path) => path.All(ch => ch == ' ');
}
```

In `SettingsDocument`, add after `CodeSnippets`:

```csharp
public List<string> DuplicateFolders { get; set; } = new();
```

In `FromJson`, after the code snippets null coalescing block:

```csharp
document.DuplicateFolders ??= new List<string>();
document.DuplicateFolders.RemoveAll(folder => folder is null || folder.All(ch => ch == ' '));
```

`FromJson` does not drop a duplicate folder. The view does that when the user adds a folder. A path that is one tab is kept.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/DuplicateFile.cs src/Toolkit.Core/DuplicateGroup.cs src/Toolkit.Core/DuplicateFinder.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/DuplicateFinderTests.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: add duplicate file grouping"
```

Do not stage the plan file.

---

### Task 2: Duplicate Finder view

**Files:**
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateScanResult.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/WindowsDuplicateScan.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateFinderToolModule.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateFinderViewModel.cs`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateFinderView.xaml`
- Create: `src/Toolkit.App/Tools/Duplicates/DuplicateFinderView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `DuplicateFinder.Group`, `DuplicateFile`, `DuplicateGroup`, `SettingsDocument.DuplicateFolders`, `ISettingsStore`
- Produces: sidebar module `duplicates` / `Duplicate Finder`

- [ ] **Step 1: Implement the scan, the view model, and the view**

Create `src/Toolkit.App/Tools/Duplicates/DuplicateScanResult.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.Duplicates;

public sealed record DuplicateScanResult(
    IReadOnlyList<DuplicateFile> Files,
    int Skipped,
    bool FolderUnreadable);
```

Create `src/Toolkit.App/Tools/Duplicates/WindowsDuplicateScan.cs`:

```csharp
using System.Security.Cryptography;
using Toolkit.Core;

namespace Toolkit.App.Tools.Duplicates;

public sealed class WindowsDuplicateScan
{
    public DuplicateScanResult Scan(IReadOnlyList<string> folders)
    {
        var files = new List<DuplicateFile>();
        var skipped = 0;
        var unreadable = false;
        foreach (var folder in folders)
        {
            if (!Walk(folder, files, ref skipped, chosen: true))
                unreadable = true;
        }

        return new DuplicateScanResult(files, skipped, unreadable);
    }

    public void Copy(string source, string destinationFolder)
    {
        var destination = Path.Combine(destinationFolder, Path.GetFileName(source));
        if (File.Exists(destination))
            throw new IOException("A file with that name already exists.");
        File.Copy(source, destination);
    }

    public void Move(string source, string destinationFolder)
    {
        var destination = Path.Combine(destinationFolder, Path.GetFileName(source));
        if (File.Exists(destination))
            throw new IOException("A file with that name already exists.");
        File.Move(source, destination);
    }

    public void Delete(string path) => File.Delete(path);

    private static bool Walk(string directory, List<DuplicateFile> files, ref int skipped, bool chosen)
    {
        if (chosen)
        {
            try
            {
                if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
                    return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        string[] entries;
        try
        {
            entries = Directory.GetFileSystemEntries(directory);
        }
        catch (Exception)
        {
            if (chosen)
                return false;
            skipped++;
            return true;
        }

        foreach (var entry in entries)
        {
            try
            {
                var attributes = File.GetAttributes(entry);
                if (attributes.HasFlag(FileAttributes.ReparsePoint))
                    continue;
                if (attributes.HasFlag(FileAttributes.Directory))
                {
                    Walk(entry, files, ref skipped, chosen: false);
                    continue;
                }

                var info = new FileInfo(entry);
                var size = info.Length;
                var hash = "";
                if (size > 0)
                {
                    using var stream = File.OpenRead(entry);
                    hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
                }

                files.Add(new DuplicateFile(entry, info.Name, size, hash));
            }
            catch (Exception)
            {
                skipped++;
            }
        }

        return true;
    }
}
```

Create `src/Toolkit.App/Tools/Duplicates/DuplicateFinderViewModel.cs`:

```csharp
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Duplicates;

public sealed record DuplicateRow(string Label, string? Path, bool IsFile);

public sealed class DuplicateFinderViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly WindowsDuplicateScan _scan;
    private IReadOnlyList<string> _folders;
    private string? _selectedFolder;
    private IReadOnlyList<DuplicateRow> _rows = [];
    private DuplicateRow? _selectedRow;
    private string? _selectedPath;
    private IReadOnlyList<DuplicateGroup> _groups = [];
    private int _scanning;

    public DuplicateFinderViewModel(SettingsDocument settings, ISettingsStore store, WindowsDuplicateScan scan)
    {
        _store = store;
        _scan = scan;
        _folders = settings.DuplicateFolders.ToList();
        ScanCommand = new RelayCommand(Scan, OnError);
    }

    public IReadOnlyList<string> Folders { get => _folders; private set => Set(ref _folders, value); }
    public string? SelectedFolder { get => _selectedFolder; set => Set(ref _selectedFolder, value); }
    public IReadOnlyList<DuplicateRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ICommand ScanCommand { get; }

    public DuplicateRow? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (!Set(ref _selectedRow, value))
                return;
            _selectedPath = value is { IsFile: true } ? value.Path : null;
        }
    }

    public void AddFolder(string folder)
    {
        if (folder.All(ch => ch == ' '))
        {
            Status = "Add a folder.";
            return;
        }

        if (Folders.Any(existing => string.Equals(existing, folder, StringComparison.OrdinalIgnoreCase)))
        {
            Status = "That folder is already in the list.";
            return;
        }

        Folders = Folders.Append(folder).ToList();
        SaveFolders();
        if (Status != "Settings could not be saved.")
            Status = "";
    }

    public void RemoveFolder()
    {
        if (SelectedFolder is null)
        {
            Status = "Select a folder.";
            return;
        }

        var selected = SelectedFolder;
        Folders = Folders.Where(folder => !string.Equals(folder, selected, StringComparison.Ordinal)).ToList();
        SelectedFolder = null;
        SaveFolders();
    }

    public string? PrepareDelete()
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return null;
        }

        return "Delete this file?";
    }

    public void Delete()
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return;
        }

        _scan.Delete(_selectedPath);
        RemovePaths([_selectedPath]);
        Status = "Deleted.";
    }

    public string? PrepareMerge()
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return null;
        }

        var group = FindGroup(_selectedPath);
        if (group is null || group.Files.Count < 2)
        {
            Status = "Nothing else to merge.";
            return null;
        }

        return "Merge this group?";
    }

    public void Merge()
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return;
        }

        var group = FindGroup(_selectedPath);
        if (group is null || group.Files.Count < 2)
        {
            Status = "Nothing else to merge.";
            return;
        }

        var deleted = new List<string>();
        try
        {
            foreach (var file in group.Files)
            {
                if (string.Equals(file.Path, _selectedPath, StringComparison.Ordinal))
                    continue;
                _scan.Delete(file.Path);
                deleted.Add(file.Path);
            }

            RemovePaths(deleted);
            Status = "Merged.";
        }
        catch (Exception ex)
        {
            RemovePaths(deleted);
            Status = ex.Message;
        }
    }

    public string? PrepareCopy() => PrepareFile("Copy this file?");

    public string? PrepareMove() => PrepareFile("Move this file?");

    public void CopyTo(string destinationFolder)
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return;
        }

        try
        {
            _scan.Copy(_selectedPath, destinationFolder);
            Status = "Copied.";
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    public void MoveTo(string destinationFolder)
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return;
        }

        var source = _selectedPath;
        try
        {
            _scan.Move(source, destinationFolder);
            var destination = Path.Combine(destinationFolder, Path.GetFileName(source));
            ReplacePath(source, destination);
            Status = "Moved.";
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    private string? PrepareFile(string question)
    {
        if (_selectedPath is null)
        {
            Status = "Select a file.";
            return null;
        }

        return question;
    }

    private void Scan()
    {
        if (Folders.Count == 0)
        {
            Status = "Add a folder.";
            return;
        }

        if (Interlocked.CompareExchange(ref _scanning, 1, 0) != 0)
            return;

        Status = "Scanning.";
        var folders = Folders.ToList();
        Task.Run(() =>
        {
            try
            {
                var result = _scan.Scan(folders);
                Post(() => FinishScan(result));
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    Status = ex.Message;
                    Interlocked.Exchange(ref _scanning, 0);
                });
            }
        });
    }

    private void FinishScan(DuplicateScanResult result)
    {
        _groups = DuplicateFinder.Group(result.Files);
        Rows = RowsFor(_groups);
        SelectedRow = null;
        _selectedPath = null;
        Status = ScanStatus(_groups.Count, result.Skipped, result.FolderUnreadable);
        Interlocked.Exchange(ref _scanning, 0);
    }

    private static string ScanStatus(int groups, int skipped, bool folderUnreadable)
    {
        var parts = new List<string>();
        if (folderUnreadable)
            parts.Add("That folder could not be read.");
        parts.Add(groups == 0 ? "No duplicates." : $"Found {groups} groups.");
        if (skipped > 0)
            parts.Add($"Skipped {skipped}.");
        return string.Join(" ", parts);
    }

    private void RemovePaths(IReadOnlyList<string> paths)
    {
        var remaining = _groups
            .SelectMany(group => group.Files)
            .Where(file => !paths.Contains(file.Path))
            .ToList();
        _groups = DuplicateFinder.Group(remaining);
        Rows = RowsFor(_groups);
        SelectedRow = null;
        _selectedPath = null;
    }

    private void ReplacePath(string source, string destination)
    {
        var files = _groups
            .SelectMany(group => group.Files)
            .Select(file => string.Equals(file.Path, source, StringComparison.Ordinal)
                ? file with { Path = destination }
                : file)
            .ToList();
        _groups = DuplicateFinder.Group(files);
        Rows = RowsFor(_groups);
        SelectedRow = Rows.FirstOrDefault(row => row.IsFile && string.Equals(row.Path, destination, StringComparison.Ordinal));
        _selectedPath = SelectedRow?.Path;
    }

    private DuplicateGroup? FindGroup(string path) =>
        _groups.FirstOrDefault(group => group.Files.Any(file => string.Equals(file.Path, path, StringComparison.Ordinal)));

    private static IReadOnlyList<DuplicateRow> RowsFor(IReadOnlyList<DuplicateGroup> groups)
    {
        var rows = new List<DuplicateRow>();
        foreach (var group in groups)
        {
            rows.Add(new DuplicateRow($"{group.Files.Count} files, {group.Files[0].Size} bytes", null, false));
            foreach (var file in group.Files)
                rows.Add(new DuplicateRow($"{file.Path}  {file.Size}", file.Path, true));
        }

        return rows;
    }

    private void SaveFolders()
    {
        _store.Current.DuplicateFolders = Folders.ToList();
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private static void Post(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/Duplicates/DuplicateFinderView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Duplicates.DuplicateFinderView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top">
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <Button Content="Add" Click="Add_Click" />
        <Button Content="Remove" Margin="8,0,0,0" Click="Remove_Click" />
        <Button Content="Scan" Margin="8,0,0,0" Command="{Binding ScanCommand}" />
      </StackPanel>
      <ListBox Height="80" Margin="0,0,0,8" ItemsSource="{Binding Folders}" SelectedItem="{Binding SelectedFolder}" />
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <Button Content="Copy" Click="Copy_Click" />
        <Button Content="Move" Margin="8,0,0,0" Click="Move_Click" />
        <Button Content="Delete" Margin="8,0,0,0" Click="Delete_Click" />
        <Button Content="Merge" Margin="8,0,0,0" Click="Merge_Click" />
      </StackPanel>
    </StackPanel>
    <ListBox ItemsSource="{Binding Rows}" SelectedItem="{Binding SelectedRow}" DisplayMemberPath="Label" />
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Duplicates/DuplicateFinderView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Toolkit.App.Tools.Duplicates;

public partial class DuplicateFinderView : UserControl
{
    private readonly DuplicateFinderViewModel _model;

    public DuplicateFinderView(DuplicateFinderViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return;
        _model.AddFolder(dialog.FolderName);
    }

    private void Remove_Click(object sender, RoutedEventArgs e) => _model.RemoveFolder();

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (!Ask(_model.PrepareDelete()))
            return;
        _model.Delete();
    }

    private void Merge_Click(object sender, RoutedEventArgs e)
    {
        if (!Ask(_model.PrepareMerge()))
            return;
        _model.Merge();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (!Ask(_model.PrepareCopy()))
            return;
        var destination = Browse();
        if (destination is null)
            return;
        _model.CopyTo(destination);
    }

    private void Move_Click(object sender, RoutedEventArgs e)
    {
        if (!Ask(_model.PrepareMove()))
            return;
        var destination = Browse();
        if (destination is null)
            return;
        _model.MoveTo(destination);
    }

    private bool Ask(string? question)
    {
        if (question is null)
            return false;
        var answer = MessageBox.Show(
            Window.GetWindow(this),
            question,
            "Duplicate Finder",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        return answer == MessageBoxResult.Yes;
    }

    private string? Browse()
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return null;
        return dialog.FolderName;
    }
}
```

Create `src/Toolkit.App/Tools/Duplicates/DuplicateFinderToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Duplicates;

public sealed class DuplicateFinderToolModule : IToolModule
{
    public string Id => "duplicates";
    public string Title => "Duplicate Finder";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new DuplicateFinderView(new DuplicateFinderViewModel(settings, store, new WindowsDuplicateScan()));
}
```

`MainWindow`: add `using Toolkit.App.Tools.Duplicates;` and register `new DuplicateFinderToolModule()` after `new CodeSnippetsToolModule()`.

The folder list has no Enter binding. A second Scan while `Scanning.` is showing is ignored.

`AddFolder` after a successful save sets the status to empty. If the save fails, the status stays `Settings could not be saved.`

`RemoveFolder` removes the selected folder with an ordinal comparison, so `C:\A` does not remove `c:\a`.

- [ ] **Step 2: Build and test**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`
Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 3: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/Duplicates src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the duplicate finder view"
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

- Create two folders that each contain `same.txt` with the same contents, and one unique file.
- Select Duplicate Finder.
- Add both folders and Scan. The status is `Found 1 groups.` The group shows both `same.txt` paths.
- Select one `same.txt`, choose Delete, and decline. Both files stay.
- Delete again and confirm. The status is `Deleted.` and the group is gone.
- Restore the second copy, Scan again, select one `same.txt`, and Merge. Confirm. The status is `Merged.` and the other copy is gone.
- Restore the second copy, Scan again, select one `same.txt`, and Copy to a third folder. Confirm. The status is `Copied.` and both original files stay.
- Move the copied file to another folder. Confirm. The status is `Moved.`
- Close, launch again, and confirm Duplicate Finder is selected with the two folders in the list. The group list is empty.
- Do not commit `toolkit-settings.json`.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix with message `fix: correct the duplicate finder manual check`.
