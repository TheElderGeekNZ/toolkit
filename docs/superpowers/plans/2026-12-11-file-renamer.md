# File Renamer Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that previews a prefix, suffix, and starting number for every file in one folder, then renames those files only after the user confirms.

**Architecture:** `FileRenamePlan` in `Toolkit.Core` turns file names into preview rows and never touches the disk. `WindowsFolderRename` in `Toolkit.App` is the only type that lists a folder or renames a file. The view restores the last pattern, previews on request, and asks before Rename.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.IO`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns the rename plan. `Toolkit.App` owns the view and the folder access.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass file names in memory. They never create, read, or rename a file.
- `WindowsFolderRename` is the only type that lists a folder or renames a file. Tests do not call it.
- The prefix and suffix are inserted as typed. They are not trimmed.
- A blank starting number, or a number that is only spaces, adds no number. Any other number is digits only. The width is the number of digits typed, so `01` is followed by `02`. When the next value needs another digit, it grows, so `99` is followed by `100`.
- The extension is the text after the last dot, including the dot. A name that starts with a dot and has no other dot, such as `.gitignore`, has no extension.
- The new name is the prefix, then the number, then the original name without its extension, then the suffix, then the extension. When a number is present, a hyphen is inserted between the number and the original name. A blank number adds no hyphen.
- Files are ordered by name, ignoring case. When that comparison ties, the ordinal name order decides.
- Regex and subfolders stay out.
- Sidebar entry `rename` / File Renamer, after DNS Lookup.
- `LastRenameFolder`, `LastRenamePrefix`, `LastRenameSuffix`, and `LastRenameNumber` each default to `""`. The JSON names are `lastRenameFolder`, `lastRenamePrefix`, `lastRenameSuffix`, and `lastRenameNumber`. A null loads as `""`. The preview is not saved.
- Blank folder, or a folder that is only spaces: `Choose a folder.`
- The folder cannot be read: `The folder could not be read.`
- Starting number is not blank and is not a usable integer: `Enter a starting number.`
- Invalid new name: `The name 'CON.txt' is not valid.` The quotes contain the proposed name.
- Two files would share a new name: `Two files would have the name 'pre-A.txt'.` The quotes contain the earlier proposed name.
- New name matches a directory or another occupied name: `The name 'pre-a.txt' already exists.` The quotes contain the proposed name.
- No files: `No files.` One file: `1 file.` More than one: `N files.`
- Rename with no preview: `Preview the new names first.`
- Every name unchanged: `The names are unchanged.`
- The folder no longer matches the preview: `The folder changed. Preview it again.`
- Success that cannot be saved: `Settings could not be saved.`
- The question is `Rename 1 file?` or `Rename N files?` No leaves the list and the status unchanged.
- A successful rename clears the preview so the old names do not stay on screen. The status is `Renamed 1 file.` or `Renamed N files.` The spec does not name this success status. Use these two strings.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks.

## File structure

- Modify: `src/Toolkit.Core/SettingsDocument.cs` — the four rename settings.
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` — round-trip and nulls.
- Create: `src/Toolkit.Core/FileRenamePlan.cs` — `RenameRow` and `FileRenamePlan`.
- Create: `tests/Toolkit.Core.Tests/FileRenamePlanTests.cs` — planner cases.
- Create: `src/Toolkit.App/Tools/Rename/WindowsFolderRename.cs` — list and apply.
- Create: `src/Toolkit.App/Tools/Rename/FileRenamerToolModule.cs`
- Create: `src/Toolkit.App/Tools/Rename/FileRenamerViewModel.cs`
- Create: `src/Toolkit.App/Tools/Rename/FileRenamerView.xaml`
- Create: `src/Toolkit.App/Tools/Rename/FileRenamerView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register the module after DNS Lookup.

---

### Task 1: Rename settings

**Files:**
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Test: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `SettingsDocument.FromJson` and `ToJson`.
- Produces: `LastRenameFolder`, `LastRenamePrefix`, `LastRenameSuffix`, and `LastRenameNumber` (`string`, default `""`). `FromJson` changes a null for each to `""`.

- [ ] **Step 1: Write the failing test**

Add this test to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Rename_settings_round_trip_and_nulls_load_empty()
{
    var document = new SettingsDocument
    {
        LastRenameFolder = @"C:\photos",
        LastRenamePrefix = "trip-",
        LastRenameSuffix = "-final",
        LastRenameNumber = "01"
    };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson(
        """{"lastRenameFolder":null,"lastRenamePrefix":null,"lastRenameSuffix":null,"lastRenameNumber":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal(@"C:\photos", loaded.Value!.LastRenameFolder);
    Assert.Equal("trip-", loaded.Value.LastRenamePrefix);
    Assert.Equal("-final", loaded.Value.LastRenameSuffix);
    Assert.Equal("01", loaded.Value.LastRenameNumber);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastRenameFolder);
    Assert.Equal("", missing.Value.LastRenamePrefix);
    Assert.Equal("", missing.Value.LastRenameSuffix);
    Assert.Equal("", missing.Value.LastRenameNumber);
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter Rename_settings_round_trip_and_nulls_load_empty -v q`

Expected: FAIL because `LastRenameFolder` is not defined.

- [ ] **Step 3: Write the implementation**

In `src/Toolkit.Core/SettingsDocument.cs`, add these properties after `LastDnsName`:

```csharp
public string LastRenameFolder { get; set; } = "";
public string LastRenamePrefix { get; set; } = "";
public string LastRenameSuffix { get; set; } = "";
public string LastRenameNumber { get; set; } = "";
```

In `FromJson`, after `document.LastDnsName ??= "";`, add:

```csharp
document.LastRenameFolder ??= "";
document.LastRenamePrefix ??= "";
document.LastRenameSuffix ??= "";
document.LastRenameNumber ??= "";
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter Rename_settings_round_trip_and_nulls_load_empty -v q`

Expected: PASS

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: remember the last rename pattern"
```

---

### Task 2: Rename plan

**Files:**
- Create: `src/Toolkit.Core/FileRenamePlan.cs`
- Test: `tests/Toolkit.Core.Tests/FileRenamePlanTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`.
- Produces: `RenameRow(string Current, string Proposed)` and `FileRenamePlan.Preview(IReadOnlyList<string> fileNames, string prefix, string suffix, string number, IReadOnlyList<string> occupiedNames)`.

- [ ] **Step 1: Write the failing test**

Create `tests/Toolkit.Core.Tests/FileRenamePlanTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class FileRenamePlanTests
{
    [Fact]
    public void Prefix_and_padded_number_keep_the_extension()
    {
        var result = FileRenamePlan.Preview(["holiday.jpg"], "trip-", "", "01", []);

        Assert.True(result.Ok);
        var row = Assert.Single(result.Value!);
        Assert.Equal("holiday.jpg", row.Current);
        Assert.Equal("trip-01-holiday.jpg", row.Proposed);
    }

    [Fact]
    public void Names_sort_ignore_case_and_numbers_increase()
    {
        var result = FileRenamePlan.Preview(["b.txt", "a.txt"], "", "", "01", []);

        Assert.Equal(["01-a.txt", "02-b.txt"], result.Value!.Select(row => row.Proposed));
    }

    [Fact]
    public void Blank_number_adds_no_number()
    {
        Assert.Equal("pre-a.txt", FileRenamePlan.Preview(["a.txt"], "pre-", "", "", []).Value!.Single().Proposed);
        Assert.Equal("pre-a.txt", FileRenamePlan.Preview(["a.txt"], "pre-", "", "   ", []).Value!.Single().Proposed);
    }

    [Fact]
    public void Number_grows_past_its_width()
    {
        var result = FileRenamePlan.Preview(["a.txt", "b.txt"], "", "", "99", []);

        Assert.Equal(["99-a.txt", "100-b.txt"], result.Value!.Select(row => row.Proposed));
    }

    [Fact]
    public void Number_past_int_max_is_rejected()
    {
        var result = FileRenamePlan.Preview(["a.txt", "b.txt"], "", "", "2147483647", []);

        Assert.Equal("Enter a starting number.", result.Error);
    }

    [Fact]
    public void Dotfile_has_no_extension_and_last_dot_is_the_extension()
    {
        Assert.Equal("x-.gitignore", FileRenamePlan.Preview([".gitignore"], "x-", "", "", []).Value!.Single().Proposed);
        Assert.Equal("pre-archive.tar.gz", FileRenamePlan.Preview(["archive.tar.gz"], "pre-", "", "", []).Value!.Single().Proposed);
    }

    [Fact]
    public void Same_name_ignoring_case_collides_on_the_earlier_row()
    {
        var result = FileRenamePlan.Preview(["a.txt", "A.txt"], "pre-", "", "", []);

        Assert.Equal("Two files would have the name 'pre-A.txt'.", result.Error);
    }

    [Fact]
    public void Non_digit_number_is_rejected()
    {
        Assert.Equal("Enter a starting number.", FileRenamePlan.Preview(["a.txt"], "", "", "1a", []).Error);
    }

    [Fact]
    public void Invalid_characters_and_reserved_names_are_rejected()
    {
        Assert.Equal("The name '?a.txt' is not valid.", FileRenamePlan.Preview(["a.txt"], "?", "", "", []).Error);
        Assert.Equal("The name 'holiday.' is not valid.", FileRenamePlan.Preview(["holiday"], "", ".", "", []).Error);
        Assert.Equal("The name 'CON.txt' is not valid.", FileRenamePlan.Preview(["CON.txt"], "", "", "", []).Error);
        Assert.Equal("The name '\na.txt' is not valid.", FileRenamePlan.Preview(["a.txt"], "\n", "", "", []).Error);
        Assert.Equal("file.CON", FileRenamePlan.Preview(["file.CON"], "", "", "", []).Value!.Single().Proposed);
    }

    [Fact]
    public void Occupied_name_blocks_a_different_proposed_name()
    {
        var blocked = FileRenamePlan.Preview(["a.txt"], "pre-", "", "", ["PRE-A.TXT"]);
        var itself = FileRenamePlan.Preview(["a.txt"], "", "", "", ["a.txt"]);

        Assert.Equal("The name 'pre-a.txt' already exists.", blocked.Error);
        Assert.Equal("a.txt", itself.Value!.Single().Proposed);
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter FileRenamePlanTests -v q`

Expected: FAIL because `FileRenamePlan` is not defined.

- [ ] **Step 3: Write the implementation**

Create `src/Toolkit.Core/FileRenamePlan.cs`:

```csharp
using System.Globalization;

namespace Toolkit.Core;

public sealed record RenameRow(string Current, string Proposed);

public static class FileRenamePlan
{
    public static CoreResult<IReadOnlyList<RenameRow>> Preview(
        IReadOnlyList<string> fileNames,
        string prefix,
        string suffix,
        string number,
        IReadOnlyList<string> occupiedNames)
    {
        int? start = null;
        var width = 0;
        if (!string.IsNullOrWhiteSpace(number))
        {
            if (number.Any(ch => !char.IsDigit(ch))
                || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
                return CoreResult<IReadOnlyList<RenameRow>>.Fail("Enter a starting number.");
            start = parsed;
            width = number.Length;
        }

        var ordered = fileNames
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(name => name, StringComparer.Ordinal)
            .ToList();
        var rows = new List<RenameRow>();
        for (var index = 0; index < ordered.Count; index++)
        {
            var digits = "";
            if (start is int value)
            {
                var next = (long)value + index;
                if (next > int.MaxValue)
                    return CoreResult<IReadOnlyList<RenameRow>>.Fail("Enter a starting number.");
                digits = ((int)next).ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
            }

            var current = ordered[index];
            var (stem, extension) = Split(current);
            var proposed = prefix + digits + (digits.Length > 0 ? "-" : "") + stem + suffix + extension;
            if (IsInvalid(proposed))
                return CoreResult<IReadOnlyList<RenameRow>>.Fail($"The name '{proposed}' is not valid.");

            var earlier = rows.FirstOrDefault(row => string.Equals(row.Proposed, proposed, StringComparison.OrdinalIgnoreCase));
            if (earlier is not null)
                return CoreResult<IReadOnlyList<RenameRow>>.Fail($"Two files would have the name '{earlier.Proposed}'.");
            if (!string.Equals(current, proposed, StringComparison.OrdinalIgnoreCase)
                && occupiedNames.Any(name => string.Equals(name, proposed, StringComparison.OrdinalIgnoreCase)))
                return CoreResult<IReadOnlyList<RenameRow>>.Fail($"The name '{proposed}' already exists.");

            rows.Add(new RenameRow(current, proposed));
        }

        return CoreResult<IReadOnlyList<RenameRow>>.Success(rows);
    }

    private static (string Stem, string Extension) Split(string name)
    {
        if (name.StartsWith('.') && name.IndexOf('.', 1) < 0)
            return (name, "");
        var dot = name.LastIndexOf('.');
        if (dot <= 0)
            return (name, "");
        return (name[..dot], name[dot..]);
    }

    private static bool IsInvalid(string proposed)
    {
        if (proposed.Length == 0 || proposed is "." or "..")
            return true;
        if (proposed[^1] is ' ' or '.')
            return true;
        if (proposed.Any(ch => ch < ' ' || ch is '\\' or '/' or ':' or '*' or '?' or '"' or '<' or '>' or '|'))
            return true;
        var stem = Split(proposed).Stem;
        if (stem.Equals("CON", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("PRN", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("AUX", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("NUL", StringComparison.OrdinalIgnoreCase))
            return true;
        return stem.Length == 4
            && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
                || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase))
            && stem[3] is >= '1' and <= '9';
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter FileRenamePlanTests -v q`

Expected: PASS

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/FileRenamePlan.cs tests/Toolkit.Core.Tests/FileRenamePlanTests.cs
git commit -m "feat: plan file renames"
```

---

### Task 3: File renamer view

**Files:**
- Create: `src/Toolkit.App/Tools/Rename/WindowsFolderRename.cs`
- Create: `src/Toolkit.App/Tools/Rename/FileRenamerToolModule.cs`
- Create: `src/Toolkit.App/Tools/Rename/FileRenamerViewModel.cs`
- Create: `src/Toolkit.App/Tools/Rename/FileRenamerView.xaml`
- Create: `src/Toolkit.App/Tools/Rename/FileRenamerView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `FileRenamePlan.Preview`, `RenameRow`, `LastRenameFolder`, `LastRenamePrefix`, `LastRenameSuffix`, `LastRenameNumber`, `ISettingsStore`, and `ViewModelBase`.
- Produces: module id `rename`, title `File Renamer`, appended after `DnsToolModule`.

- [ ] **Step 1: Add the folder type, module, and view**

Create `src/Toolkit.App/Tools/Rename/WindowsFolderRename.cs`:

```csharp
namespace Toolkit.App.Tools.Rename;

public sealed class WindowsFolderRename
{
    public IReadOnlyList<string> ListFiles(string folder)
    {
        return Directory.EnumerateFiles(folder)
            .Select(path => Path.GetFileName(path))
            .ToList();
    }

    public IReadOnlyList<string> ListOccupied(string folder)
    {
        var files = new HashSet<string>(ListFiles(folder), StringComparer.Ordinal);
        return Directory.EnumerateFileSystemEntries(folder)
            .Select(path => Path.GetFileName(path))
            .Where(name => !files.Contains(name))
            .ToList();
    }

    public void Apply(string folder, IReadOnlyList<Toolkit.Core.RenameRow> rows)
    {
        var pending = rows
            .Where(row => !string.Equals(row.Current, row.Proposed, StringComparison.Ordinal))
            .ToList();
        var parked = new List<(string Temp, string Proposed)>();
        while (pending.Count > 0)
        {
            var direct = pending.FirstOrDefault(row => !NeedsDetour(row, pending));
            if (direct is null)
            {
                var row = pending[0];
                var temp = TemporaryName(folder, rows, parked);
                Move(folder, row.Current, temp);
                parked.Add((temp, row.Proposed));
                pending.Remove(row);
                continue;
            }

            Move(folder, direct.Current, direct.Proposed);
            pending.Remove(direct);
        }

        foreach (var (temp, proposed) in parked)
            Move(folder, temp, proposed);
    }

    private static bool NeedsDetour(Toolkit.Core.RenameRow candidate, List<Toolkit.Core.RenameRow> pending)
    {
        if (string.Equals(candidate.Current, candidate.Proposed, StringComparison.OrdinalIgnoreCase))
            return true;
        return pending.Any(row => !ReferenceEquals(row, candidate)
            && string.Equals(row.Current, candidate.Proposed, StringComparison.OrdinalIgnoreCase));
    }

    private static string TemporaryName(
        string folder,
        IReadOnlyList<Toolkit.Core.RenameRow> rows,
        List<(string Temp, string Proposed)> parked)
    {
        var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            blocked.Add(row.Current);
            blocked.Add(row.Proposed);
        }

        foreach (var (temp, _) in parked)
            blocked.Add(temp);

        for (var index = 0; index < 1000; index++)
        {
            var name = ".toolkit-rename-" + Guid.NewGuid().ToString("N");
            if (blocked.Contains(name))
                continue;
            var path = Path.Combine(folder, name);
            if (File.Exists(path) || Directory.Exists(path))
                continue;
            return name;
        }

        throw new IOException("A temporary name could not be chosen.");
    }

    private static void Move(string folder, string from, string to)
    {
        File.Move(Path.Combine(folder, from), Path.Combine(folder, to));
    }
}
```

`NeedsDetour` is true for a case-only change, because Windows treats `a.txt` and `A.txt` as the same file, and for a proposed name that is still the current name of another pending row. The case-only row is parked on a temporary name and moved to its final name after the loop. A chain such as `a` to `b` and `b` to `c` moves `b` first. A swap parks one side, moves the other onto the freed name, then moves the parked file to its final name.

Create `src/Toolkit.App/Tools/Rename/FileRenamerToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Rename;

public sealed class FileRenamerToolModule : IToolModule
{
    public string Id => "rename";
    public string Title => "File Renamer";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new FileRenamerView(new FileRenamerViewModel(settings, store, new WindowsFolderRename()));
}
```

Create `src/Toolkit.App/Tools/Rename/FileRenamerViewModel.cs`:

```csharp
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Rename;

public sealed class FileRenamerViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly WindowsFolderRename _folders;
    private readonly List<RenameRow> _preview = [];
    private string _folder;
    private string _prefix;
    private string _suffix;
    private string _number;
    private IReadOnlyList<RenameRow> _rows = [];
    private bool _hasPreview;
    private bool _hold;

    public FileRenamerViewModel(SettingsDocument settings, ISettingsStore store, WindowsFolderRename folders)
    {
        _store = store;
        _folders = folders;
        _folder = settings.LastRenameFolder;
        _prefix = settings.LastRenamePrefix;
        _suffix = settings.LastRenameSuffix;
        _number = settings.LastRenameNumber;
        PreviewCommand = new RelayCommand(Preview, OnError);
    }

    public string Folder { get => _folder; set => Edit(ref _folder, value); }
    public string Prefix { get => _prefix; set => Edit(ref _prefix, value); }
    public string Suffix { get => _suffix; set => Edit(ref _suffix, value); }
    public string Number { get => _number; set => Edit(ref _number, value); }
    public IReadOnlyList<RenameRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ICommand PreviewCommand { get; }

    public string? PrepareRename()
    {
        if (!_hasPreview)
        {
            Status = "Preview the new names first.";
            return null;
        }

        if (_preview.Count == 0)
        {
            Status = "No files.";
            return null;
        }

        var changing = _preview.Count(row => !string.Equals(row.Current, row.Proposed, StringComparison.Ordinal));
        if (changing == 0)
        {
            Status = "The names are unchanged.";
            return null;
        }

        return changing == 1 ? "Rename 1 file?" : $"Rename {changing} files?";
    }

    public void Rename()
    {
        if (!_hasPreview)
        {
            Status = "Preview the new names first.";
            return;
        }

        if (!TryList(Folder, out var files, out var occupied))
            return;
        var expected = _preview.Select(row => row.Current).OrderBy(name => name, StringComparer.Ordinal);
        var actual = files.OrderBy(name => name, StringComparer.Ordinal);
        var blocked = _preview.Any(row =>
            occupied.Any(name => string.Equals(name, row.Proposed, StringComparison.OrdinalIgnoreCase)));
        if (!expected.SequenceEqual(actual, StringComparer.Ordinal) || blocked)
        {
            Status = "The folder changed. Preview it again.";
            return;
        }

        try
        {
            _folders.Apply(Folder, _preview);
        }
        catch (Exception ex)
        {
            Status = ex.Message;
            ClearPreview();
            return;
        }

        var changed = _preview.Count(row => !string.Equals(row.Current, row.Proposed, StringComparison.Ordinal));
        ClearPreview();
        Status = changed == 1 ? "Renamed 1 file." : $"Renamed {changed} files.";
    }

    private void Preview()
    {
        var folder = Folder.Trim();
        if (folder.Length == 0)
        {
            Status = "Choose a folder.";
            return;
        }

        if (!TryList(folder, out var files, out var occupied))
            return;
        var plan = FileRenamePlan.Preview(files, Prefix, Suffix, Number, occupied);
        if (!plan.Ok)
        {
            Status = plan.Error!;
            return;
        }

        _hold = true;
        Folder = folder;
        _hold = false;
        _preview.Clear();
        _preview.AddRange(plan.Value!);
        _hasPreview = true;
        Rows = plan.Value!.ToList();
        _store.Current.LastRenameFolder = folder;
        _store.Current.LastRenamePrefix = Prefix;
        _store.Current.LastRenameSuffix = Suffix;
        _store.Current.LastRenameNumber = Number;
        Status = Rows.Count switch
        {
            0 => "No files.",
            1 => "1 file.",
            _ => $"{Rows.Count} files."
        };
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private bool TryList(string folder, out IReadOnlyList<string> files, out IReadOnlyList<string> occupied)
    {
        files = [];
        occupied = [];
        try
        {
            files = _folders.ListFiles(folder);
            occupied = _folders.ListOccupied(folder);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Status = "The folder could not be read.";
            return false;
        }
    }

    private void Edit(ref string field, string value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (!Set(ref field, value, name) || _hold)
            return;
        ClearPreview();
    }

    private void ClearPreview()
    {
        _hasPreview = false;
        _preview.Clear();
        Rows = [];
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/Rename/FileRenamerView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Rename.FileRenamerView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top">
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <TextBlock Text="Folder" VerticalAlignment="Center" />
        <TextBox Width="360" Margin="8,0,8,0" Text="{Binding Folder, UpdateSourceTrigger=PropertyChanged}">
          <TextBox.InputBindings>
            <KeyBinding Key="Enter" Command="{Binding PreviewCommand}" />
          </TextBox.InputBindings>
        </TextBox>
        <Button Content="Browse" Click="Browse_Click" />
      </StackPanel>
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <TextBlock Text="Prefix" VerticalAlignment="Center" />
        <TextBox Width="120" Margin="8,0,8,0" Text="{Binding Prefix, UpdateSourceTrigger=PropertyChanged}">
          <TextBox.InputBindings>
            <KeyBinding Key="Enter" Command="{Binding PreviewCommand}" />
          </TextBox.InputBindings>
        </TextBox>
        <TextBlock Text="Suffix" VerticalAlignment="Center" />
        <TextBox Width="120" Margin="8,0,8,0" Text="{Binding Suffix, UpdateSourceTrigger=PropertyChanged}">
          <TextBox.InputBindings>
            <KeyBinding Key="Enter" Command="{Binding PreviewCommand}" />
          </TextBox.InputBindings>
        </TextBox>
        <TextBlock Text="Number" VerticalAlignment="Center" />
        <TextBox Width="80" Margin="8,0,8,0" Text="{Binding Number, UpdateSourceTrigger=PropertyChanged}">
          <TextBox.InputBindings>
            <KeyBinding Key="Enter" Command="{Binding PreviewCommand}" />
          </TextBox.InputBindings>
        </TextBox>
        <Button Content="Preview" Command="{Binding PreviewCommand}" />
        <Button Content="Rename" Margin="8,0,0,0" Click="Rename_Click" />
      </StackPanel>
    </StackPanel>
    <ListBox ItemsSource="{Binding Rows}">
      <ListBox.ItemTemplate>
        <DataTemplate>
          <TextBlock>
            <Run Text="{Binding Current, Mode=OneWay}" />
            <Run Text=" → " />
            <Run Text="{Binding Proposed, Mode=OneWay}" />
          </TextBlock>
        </DataTemplate>
      </ListBox.ItemTemplate>
    </ListBox>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Rename/FileRenamerView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Toolkit.App.Tools.Rename;

public partial class FileRenamerView : UserControl
{
    private readonly FileRenamerViewModel _model;

    public FileRenamerView(FileRenamerViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
            return;
        _model.Folder = dialog.FolderName;
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        var question = _model.PrepareRename();
        if (question is null)
            return;

        var answer = MessageBox.Show(
            Window.GetWindow(this),
            question,
            "File Renamer",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Rename();
    }
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Rename;` and append the module after `DnsToolModule`:

```csharp
_modules =
[
    new HashToolModule(),
    new FormatterToolModule(),
    new SubnetToolModule(),
    new TimestampToolModule(),
    new RegexToolModule(),
    new EnvironmentToolModule(),
    new DnsToolModule(),
    new FileRenamerToolModule()
];
```

- [ ] **Step 2: Build and test**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: Build succeeded.

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 3: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/Rename src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the file renamer view"
```

Do not stage the plan file. This task does not include it.

---

### Task 4: Manual check

**Files:**
- Check the running app. Do not add a project or package.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 2: Check the window**

Create a temporary folder and two files, `holiday.jpg` and `notes.txt`. Run `dotnet run --project src/Toolkit.App`. Drive the real window. Record the observed text. Delete the temporary folder when the check is finished, including when a check fails.

- The sidebar order ends with File Renamer, after DNS Lookup.
- Choose that folder. Set the prefix to `trip-`, leave the suffix empty, and set the number to `01`. Preview. The list shows `holiday.jpg → trip-01-holiday.jpg` and `notes.txt → trip-02-notes.txt`. The status is `2 files.` The files on disk are still `holiday.jpg` and `notes.txt`.
- Rename. The question is `Rename 2 files?` Decline. The files stay unchanged, and the list stays.
- Rename again and confirm. The files on disk are `trip-01-holiday.jpg` and `trip-02-notes.txt`. The list is empty. The status is `Renamed 2 files.`
- Close the app and run it again. File Renamer is selected. The folder, prefix `trip-`, empty suffix, and number `01` are restored. The list is empty.

Close the window when the checks are done. `toolkit-settings.json` beside the debug executable may record the last tool and the rename fields. Do not commit that file. Delete the temporary folder.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix:

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core src/Toolkit.App/Tools/Rename src/Toolkit.App/MainWindow.xaml.cs tests/Toolkit.Core.Tests
git commit -m "fix: correct the file renamer manual check"
```
