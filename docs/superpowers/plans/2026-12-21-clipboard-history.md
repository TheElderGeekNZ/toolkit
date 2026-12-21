# Clipboard History Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that records plain-text clipboard copies while Toolkit is open, lists them, searches them, pins them, and copies one item back.

**Architecture:** `ClipboardCatalog` in `Toolkit.Core` owns add, search, pin, cap, and duplicate rules. `WindowsClipboardSource` in `Toolkit.App` is the only type that uses the Windows clipboard. `MainWindow` owns one catalog and one watcher for the process lifetime. The view shows the shared catalog and remembers pinned items only.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Windows.Clipboard`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns the catalog rules. `Toolkit.App` owns the clipboard watcher and the view.
- There is no new package. The assembly version stays `0.1.0`.
- Tests use an in-memory catalog. They never read or write the real clipboard, and they never call `WindowsClipboardSource`.
- `WindowsClipboardSource` is the only type that uses the Windows clipboard.
- Capture runs while Toolkit is open, including when another tool is selected. Capture stops when Toolkit closes. There is no tray icon and no background watcher after exit.
- A copy is stored as typed. It is not trimmed. An empty string is skipped. A string whose length is greater than `32 * 1024` is skipped. Length is `string.Length`.
- Duplicate text is an ordinal exact match. A repeat copy moves the existing item to the front of its pin group, updates its copied time, and keeps its pin state. It does not add a second row.
- Unpinned items are capped at the newest 50. Pinned items do not count toward that cap. After an unpin, if more than 50 items are unpinned, the oldest unpinned item is dropped.
- Search is not trimmed. An empty search keeps every row. Matching is a contains check on the full stored text, using `StringComparison.OrdinalIgnoreCase`.
- Settings remember pinned items only. Unpinned items last for the current session.
- There are no categories.
- Sidebar entry `clipboard` / Clipboard History, after Process Manager.
- List or search success: `{n} items.`
- No selection: `Select an item.`
- Copy success: `Copied.`
- Pin success: `Pinned.`
- Unpin success: `Unpinned.`
- Delete success: `Deleted.`
- Clear Unpinned success: `Cleared unpinned.`
- Clipboard read failure: `The clipboard could not be read.`
- Clipboard write failure: `The clipboard could not be written.`
- Empty copy, or a copy longer than `32 * 1024`: list and status stay unchanged.
- Success that cannot be saved: `Settings could not be saved.`
- Work on branch `cursor/clipboard-history-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/ClipboardItem.cs`
- Create: `src/Toolkit.Core/ClipboardCatalog.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `PinnedClipboardItems`
- Create: `tests/Toolkit.Core.Tests/ClipboardCatalogTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/IClipboardSource.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/WindowsClipboardSource.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardWatcher.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardToolModule.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardViewModel.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardView.xaml`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — own the catalog and watcher, register after Process Manager

The WPF folder is `Tools/Clipboard` and the namespace is `Toolkit.App.Tools.Clipboard`. `WindowsClipboardSource` must use the fully qualified `System.Windows.Clipboard` type so the name does not bind to the tool namespace.

---

### Task 1: Settings and ClipboardCatalog

**Files:**
- Create: `src/Toolkit.Core/ClipboardItem.cs`
- Create: `src/Toolkit.Core/ClipboardCatalog.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/ClipboardCatalogTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `ClipboardItem`, `ClipboardCatalog`, `SettingsDocument.PinnedClipboardItems`

- [ ] **Step 1: Write the failing tests**

Add to `SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Pinned_clipboard_items_round_trip_and_null_loads_empty()
{
    var document = new SettingsDocument
    {
        PinnedClipboardItems =
        [
            new ClipboardItem { Text = "alpha", Pinned = true, CopiedAt = DateTimeOffset.UnixEpoch }
        ]
    };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"pinnedClipboardItems":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal("alpha", loaded.Value!.PinnedClipboardItems[0].Text);
    Assert.True(missing.Ok);
    Assert.Empty(missing.Value!.PinnedClipboardItems);
}
```

Create `tests/Toolkit.Core.Tests/ClipboardCatalogTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ClipboardCatalogTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.UnixEpoch;

    private static ClipboardCatalog Catalog() => new(null);

    [Fact]
    public void Add_lists_newest_first()
    {
        var catalog = Catalog();
        catalog.Add("alpha", T0);
        catalog.Add("beta", T0.AddSeconds(1));

        Assert.Equal(["beta", "alpha"], catalog.Search("").Select(item => item.Text));
    }

    [Fact]
    public void Add_moves_duplicate_to_front()
    {
        var catalog = Catalog();
        catalog.Add("alpha", T0);
        catalog.Add("beta", T0.AddSeconds(1));
        catalog.Add("alpha", T0.AddSeconds(2));

        Assert.Equal(["alpha", "beta"], catalog.Search("").Select(item => item.Text));
        Assert.Equal(2, catalog.Items.Count);
    }

    [Fact]
    public void Add_skips_empty_and_oversize()
    {
        var catalog = Catalog();
        catalog.Add("", T0);
        catalog.Add(new string('a', 32 * 1024 + 1), T0);
        catalog.Add(new string('b', 32 * 1024), T0);

        Assert.Single(catalog.Items);
        Assert.Equal(32 * 1024, catalog.Items[0].Text.Length);
    }

    [Fact]
    public void Add_caps_unpinned_at_fifty()
    {
        var catalog = Catalog();
        for (var i = 0; i < 51; i++)
            catalog.Add("item-" + i, T0.AddSeconds(i));

        Assert.Equal(50, catalog.Items.Count);
        Assert.DoesNotContain(catalog.Items, item => item.Text == "item-0");
        Assert.Contains(catalog.Items, item => item.Text == "item-50");
    }

    [Fact]
    public void Pin_survives_unpinned_cap()
    {
        var catalog = Catalog();
        catalog.Add("keep", T0);
        Assert.True(catalog.TogglePin("keep").Ok);
        for (var i = 0; i < 51; i++)
            catalog.Add("item-" + i, T0.AddSeconds(i + 1));

        Assert.Contains(catalog.Items, item => item.Text == "keep" && item.Pinned);
        Assert.Equal(51, catalog.Items.Count);
    }

    [Fact]
    public void Search_matches_contains_ignore_case()
    {
        var catalog = Catalog();
        catalog.Add("Toolkit", T0);
        catalog.Add("MyToolkitHost", T0.AddSeconds(1));
        catalog.Add("notepad", T0.AddSeconds(2));

        Assert.Equal(["MyToolkitHost", "Toolkit"], catalog.Search("tool").Select(item => item.Text));
        Assert.Equal(3, catalog.Search("").Count);
    }

    [Fact]
    public void Pin_lists_before_unpinned_and_unpin_returns()
    {
        var catalog = Catalog();
        catalog.Add("alpha", T0);
        catalog.Add("beta", T0.AddSeconds(1));
        Assert.True(catalog.TogglePin("alpha").Ok);

        Assert.Equal(["alpha", "beta"], catalog.Search("").Select(item => item.Text));
        Assert.True(catalog.Items.Single(item => item.Text == "alpha").Pinned);

        Assert.True(catalog.TogglePin("alpha").Ok);
        Assert.False(catalog.Items.Single(item => item.Text == "alpha").Pinned);
        Assert.Equal(["beta", "alpha"], catalog.Search("").Select(item => item.Text));
        Assert.False(catalog.TogglePin("missing").Ok);
        Assert.Equal("Select an item.", catalog.TogglePin("missing").Error);
    }

    [Fact]
    public void Unpin_drops_oldest_when_unpinned_exceeds_fifty()
    {
        var catalog = Catalog();
        catalog.Add("oldest", T0);
        Assert.True(catalog.TogglePin("oldest").Ok);
        for (var i = 0; i < 50; i++)
            catalog.Add("item-" + i, T0.AddSeconds(i + 1));
        Assert.True(catalog.TogglePin("oldest").Ok);

        Assert.Equal(50, catalog.Items.Count(item => !item.Pinned));
        Assert.DoesNotContain(catalog.Items, item => item.Text == "oldest");
        Assert.Contains(catalog.Items, item => item.Text == "item-0");
    }

    [Fact]
    public void Delete_and_clear_unpinned()
    {
        var catalog = Catalog();
        catalog.Add("alpha", T0);
        catalog.Add("beta", T0.AddSeconds(1));
        Assert.True(catalog.TogglePin("alpha").Ok);
        Assert.True(catalog.Delete("beta").Ok);
        catalog.Add("gamma", T0.AddSeconds(2));
        catalog.ClearUnpinned();

        Assert.Equal(["alpha"], catalog.Search("").Select(item => item.Text));
        Assert.False(catalog.Delete("missing").Ok);
        Assert.Equal("Select an item.", catalog.Delete("missing").Error);
    }

    [Fact]
    public void Constructor_restores_only_given_pins()
    {
        var catalog = new ClipboardCatalog(
        [
            new ClipboardItem { Text = "pin", Pinned = false, CopiedAt = T0 },
            new ClipboardItem { Text = "", Pinned = true, CopiedAt = T0 },
            new ClipboardItem { Text = "pin", Pinned = true, CopiedAt = T0.AddSeconds(1) }
        ]);

        Assert.Single(catalog.Items);
        Assert.Equal("pin", catalog.Items[0].Text);
        Assert.True(catalog.Items[0].Pinned);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "FullyQualifiedName~ClipboardCatalog|FullyQualifiedName~Pinned_clipboard" -v q`

Expected: FAIL (types or property missing).

- [ ] **Step 3: Implement**

Add `PinnedClipboardItems` after `LastProcessFilter` on `SettingsDocument`, default `new()`, coalesce null in `FromJson`, remove null entries, and set `Text ??= ""`.

Create:

```csharp
namespace Toolkit.Core;

public sealed class ClipboardItem
{
    public string Text { get; set; } = "";
    public bool Pinned { get; set; }
    public DateTimeOffset CopiedAt { get; set; }
}
```

```csharp
namespace Toolkit.Core;

public sealed class ClipboardCatalog
{
    public const int MaxTextLength = 32 * 1024;
    public const int MaxUnpinned = 50;

    private readonly List<ClipboardItem> _items = [];

    public ClipboardCatalog(IEnumerable<ClipboardItem>? pinned)
    {
        if (pinned is null)
            return;

        foreach (var item in pinned)
        {
            if (item is null)
                continue;
            var text = item.Text ?? "";
            if (text.Length == 0 || text.Length > MaxTextLength)
                continue;
            if (_items.Any(existing => existing.Text == text))
                continue;
            _items.Add(new ClipboardItem
            {
                Text = text,
                Pinned = true,
                CopiedAt = item.CopiedAt
            });
        }
    }

    public IReadOnlyList<ClipboardItem> Items => Search("");

    public void Add(string text, DateTimeOffset copiedAt)
    {
        if (text.Length == 0 || text.Length > MaxTextLength)
            return;

        var existing = _items.Find(item => item.Text == text);
        if (existing is not null)
        {
            existing.CopiedAt = copiedAt;
            return;
        }

        _items.Add(new ClipboardItem
        {
            Text = text,
            Pinned = false,
            CopiedAt = copiedAt
        });
        DropOldestUnpinned();
    }

    public IReadOnlyList<ClipboardItem> Search(string search)
    {
        IEnumerable<ClipboardItem> rows = _items;
        if (search.Length > 0)
            rows = rows.Where(item => item.Text.Contains(search, StringComparison.OrdinalIgnoreCase));

        return rows
            .OrderByDescending(item => item.Pinned)
            .ThenByDescending(item => item.CopiedAt)
            .ThenBy(item => item.Text, StringComparer.Ordinal)
            .ToList();
    }

    public CoreResult<bool> TogglePin(string text)
    {
        var item = _items.Find(row => row.Text == text);
        if (item is null)
            return CoreResult<bool>.Fail("Select an item.");

        item.Pinned = !item.Pinned;
        if (!item.Pinned)
            DropOldestUnpinned();
        return CoreResult<bool>.Success(true);
    }

    public CoreResult<bool> Delete(string text)
    {
        var removed = _items.RemoveAll(item => item.Text == text);
        if (removed == 0)
            return CoreResult<bool>.Fail("Select an item.");
        return CoreResult<bool>.Success(true);
    }

    public void ClearUnpinned() =>
        _items.RemoveAll(item => !item.Pinned);

    public IReadOnlyList<ClipboardItem> PinnedItems() =>
        Search("").Where(item => item.Pinned).ToList();

    private void DropOldestUnpinned()
    {
        while (_items.Count(item => !item.Pinned) > MaxUnpinned)
        {
            var oldest = _items
                .Where(item => !item.Pinned)
                .OrderBy(item => item.CopiedAt)
                .ThenByDescending(item => item.Text, StringComparer.Ordinal)
                .First();
            _items.Remove(oldest);
        }
    }
}
```

`Items` returns visible order so tests can use `Search("")` or `Items`. Duplicate add updates `CopiedAt`; visible order then puts that item first in its pin group.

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
git commit -m "feat: add clipboard catalog"
```

Do not stage the plan file.

---

### Task 2: Clipboard view

**Files:**
- Create: `src/Toolkit.App/Tools/Clipboard/IClipboardSource.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/WindowsClipboardSource.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardWatcher.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardToolModule.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardViewModel.cs`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardView.xaml`
- Create: `src/Toolkit.App/Tools/Clipboard/ClipboardView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `ClipboardCatalog`, `ClipboardItem`, `PinnedClipboardItems`
- Produces: sidebar module `clipboard` / `Clipboard History`

- [ ] **Step 1: Implement the clipboard source and watcher**

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.Clipboard;

public interface IClipboardSource
{
    CoreResult<string> ReadText();
    CoreResult<bool> WriteText(string text);
}
```

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.Clipboard;

public sealed class WindowsClipboardSource : IClipboardSource
{
    public CoreResult<string> ReadText()
    {
        try
        {
            if (!System.Windows.Clipboard.ContainsText())
                return CoreResult<string>.Success("");
            return CoreResult<string>.Success(System.Windows.Clipboard.GetText());
        }
        catch (Exception)
        {
            return CoreResult<string>.Fail("The clipboard could not be read.");
        }
    }

    public CoreResult<bool> WriteText(string text)
    {
        try
        {
            System.Windows.Clipboard.SetText(text);
            return CoreResult<bool>.Success(true);
        }
        catch (Exception)
        {
            return CoreResult<bool>.Fail("The clipboard could not be written.");
        }
    }
}
```

Create `ClipboardWatcher.cs`:

```csharp
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Toolkit.Core;

namespace Toolkit.App.Tools.Clipboard;

public sealed class ClipboardWatcher
{
    private const int WmClipboardUpdate = 0x031D;

    private readonly ClipboardCatalog _catalog;
    private readonly IClipboardSource _source;
    private readonly Action<bool> _onChanged;
    private HwndSource? _hwndSource;
    private IntPtr _hwnd;

    public ClipboardWatcher(ClipboardCatalog catalog, IClipboardSource source, Action<bool> onChanged)
    {
        _catalog = catalog;
        _source = source;
        _onChanged = onChanged;
    }

    public void Start(IntPtr hwnd)
    {
        if (_hwndSource is not null)
            return;

        _hwnd = hwnd;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(Hook);
        AddClipboardFormatListener(hwnd);
    }

    public void Stop()
    {
        if (_hwnd != IntPtr.Zero)
            RemoveClipboardFormatListener(_hwnd);
        _hwndSource?.RemoveHook(Hook);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmClipboardUpdate)
            return IntPtr.Zero;

        var read = _source.ReadText();
        if (!read.Ok)
        {
            _onChanged(false);
            return IntPtr.Zero;
        }

        _catalog.Add(read.Value ?? "", DateTimeOffset.UtcNow);
        _onChanged(true);
        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
}
```

`onChanged(false)` means the read failed. `onChanged(true)` means the catalog may have changed. Do not poll on a timer. Failures do not escape as exceptions.

- [ ] **Step 2: Implement the view model and view**

`ClipboardViewModel`:
- Receives `ClipboardCatalog`, `ISettingsStore`, and `IClipboardSource`.
- Shows `Search("")` on open.
- `Search` changes call `ClipboardCatalog.Search` and do not read the clipboard.
- Row text: pinned rows are `Pinned  {preview}`, unpinned rows are `{preview}`. Preview is the stored text up to the first `\n`, with a trailing `\r` removed, then clipped to 80 characters.
- Copy, Pin, and Delete with no selected row set `Select an item.`
- Copy writes the selected full text. Success sets `Copied.` Failure sets `The clipboard could not be written.`
- Pin toggles the selected item, saves `PinnedClipboardItems` from `PinnedItems()`, and sets `Pinned.` or `Unpinned.`
- Delete removes the selected item. If it was pinned, save `PinnedClipboardItems`. Status `Deleted.`
- Clear Unpinned calls `ClearUnpinned` and sets `Cleared unpinned.`
- `RefreshFromCatalog(bool readOk)` is public so `MainWindow` can refresh the open view after a watch event. When `readOk` is false, set `The clipboard could not be read.` and leave the rows. When `readOk` is true, refresh the list and set `{n} items.`
- Save failure after a pin, unpin, or pin delete keeps the rows and sets `Settings could not be saved.`
- Enter in the search box does not copy an item.

`ClipboardView.xaml`: DockPanel with bottom status, top row for Search + Copy + Pin + Delete + Clear Unpinned, then a ListBox of rows with selection bound to the selected row. Match existing Margin `12` and horizontal stacks used by Process Manager. No new styles.

`ClipboardToolModule`: id `clipboard`, title `Clipboard History`, create view with the shared catalog, store, and source.

`MainWindow`:
- After loading settings, create `new ClipboardCatalog(store.Current.PinnedClipboardItems)` and `new WindowsClipboardSource()`.
- Create `ClipboardWatcher`. Start it on `Loaded` with the window handle. Stop it in `OnClosed` before `base.OnClosed`.
- Watcher `onChanged` calls `RefreshFromCatalog` on the open `ClipboardViewModel` when Clipboard History is showing.
- Register `new ClipboardToolModule(...)` after `new ProcessToolModule()`.
- Add `using Toolkit.App.Tools.Clipboard;`.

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
git add src/Toolkit.App/Tools/Clipboard src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the clipboard history view"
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

- Copy a unique text such as `toolkit-clipboard-check` from another app while Toolkit is open.
- Select Clipboard History and confirm that text is listed.
- Search `clipboard-check` and confirm the row stays.
- Pin it.
- Copy a second unique text and confirm the pin stays above the new unpinned row.
- Restart Toolkit, open Clipboard History, and confirm the pin is still listed and the unpinned text is gone.
- Do not commit `toolkit-settings.json`.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix with message `fix: correct the clipboard history manual check`.
