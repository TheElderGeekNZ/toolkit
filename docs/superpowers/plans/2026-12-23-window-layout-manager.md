# Window Layout Manager Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that lists visible desktop windows, saves a named layout of the windows you check, and restores those windows to the saved positions and sizes.

**Architecture:** `WindowLayoutService` in `Toolkit.Core` owns layout names, matching, and clamping. `WindowsWindowSource` in `Toolkit.App` is the only type that lists windows, reads screens, and moves a window. The view saves layouts in settings.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `user32.dll`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns layout names, matching, and clamping a rectangle onto the current screens. `Toolkit.App` owns the view, listing windows, and moving windows.
- There is no new package. The assembly version stays `0.1.0`.
- Tests match windows, clamp rectangles, and save or delete layouts. They never list or move a live window, and they never call `WindowsWindowSource`.
- The window list shows visible top-level windows that have a title. Toolkit's own windows are left out. Tool windows are left out.
- A saved window stores process name, exact title, left, top, width, and height. Maximized or minimized state is not stored. Save still records the current rectangle when the window is maximized or minimized.
- Restore matches process name ignoring case and title with an exact, case-sensitive comparison. If two open windows share that pair, the first match in the current list is used.
- A missing window is skipped. A window that is currently maximized or minimized is left as it is.
- Restore uses the saved rectangle. If that rectangle does not intersect any current screen, it is moved onto the nearest screen so the window stays reachable.
- Layout names are trimmed. An empty name is rejected. Saving a name that already exists, ignoring case, overwrites that layout and keeps the newly typed name.
- Settings remember the named layouts only.
- Launching apps, snap layouts, global hotkeys, and remembering Toolkit's own bounds are out of scope.
- Sidebar entry `window-layout` / Window Layout Manager, after Color Picker and Palette.
- Save with a trimmed empty name shows `A layout name is required.`
- Save with no window checked shows `Select at least one window.`
- Restore or Delete with no layout selected shows `Select a layout.`
- A failed window list shows `The windows could not be read.`
- A failed move shows `The windows could not be moved.` Restore stops at the first failed move.
- A failed settings save shows `Settings could not be saved.`
- A restore that skips every window still succeeds and shows no error.
- Work on branch `cursor/window-layout-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/ScreenRect.cs`
- Create: `src/Toolkit.Core/WindowSnapshot.cs`
- Create: `src/Toolkit.Core/SavedWindow.cs`
- Create: `src/Toolkit.Core/WindowLayout.cs`
- Create: `src/Toolkit.Core/WindowLayoutService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `WindowLayouts`
- Create: `tests/Toolkit.Core.Tests/WindowLayoutServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/IWindowSource.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowsWindowSource.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutRow.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutToolModule.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutViewModel.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutView.xaml`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Color Picker and Palette

The WPF folder is `Tools/WindowLayout` and the namespace is `Toolkit.App.Tools.WindowLayout`.

---

### Task 1: WindowLayoutService and WindowLayouts

**Files:**
- Create: `src/Toolkit.Core/ScreenRect.cs`
- Create: `src/Toolkit.Core/WindowSnapshot.cs`
- Create: `src/Toolkit.Core/SavedWindow.cs`
- Create: `src/Toolkit.Core/WindowLayout.cs`
- Create: `src/Toolkit.Core/WindowLayoutService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/WindowLayoutServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `ScreenRect`, `WindowSnapshot`, `SavedWindow`, `WindowLayout`, `WindowLayoutService.NormalizeName`, `WindowLayoutService.Save`, `WindowLayoutService.Delete`, `WindowLayoutService.Match`, `WindowLayoutService.Clamp`, `SettingsDocument.WindowLayouts`

- [ ] **Step 1: Write the failing tests**

Add this fact to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`, after `Color_history_round_trips_and_null_loads_empty`:

```csharp
[Fact]
public void Window_layouts_round_trip_and_null_loads_empty()
{
    var document = new SettingsDocument
    {
        WindowLayouts =
        [
            new WindowLayout
            {
                Name = "Desk",
                Windows =
                [
                    new SavedWindow
                    {
                        ProcessName = "notepad",
                        Title = "Untitled - Notepad",
                        Left = 10,
                        Top = 20,
                        Width = 300,
                        Height = 200
                    }
                ]
            }
        ]
    };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"windowLayouts":null}""");

    Assert.True(loaded.Ok);
    Assert.Single(loaded.Value!.WindowLayouts);
    Assert.Equal("Desk", loaded.Value.WindowLayouts[0].Name);
    Assert.Equal("notepad", loaded.Value.WindowLayouts[0].Windows[0].ProcessName);
    Assert.Equal("Untitled - Notepad", loaded.Value.WindowLayouts[0].Windows[0].Title);
    Assert.Equal(10, loaded.Value.WindowLayouts[0].Windows[0].Left);
    Assert.Equal(20, loaded.Value.WindowLayouts[0].Windows[0].Top);
    Assert.Equal(300, loaded.Value.WindowLayouts[0].Windows[0].Width);
    Assert.Equal(200, loaded.Value.WindowLayouts[0].Windows[0].Height);
    Assert.True(missing.Ok);
    Assert.Empty(missing.Value!.WindowLayouts);
}
```

Create `tests/Toolkit.Core.Tests/WindowLayoutServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class WindowLayoutServiceTests
{
    [Fact]
    public void Normalize_name_trims_and_rejects_blank()
    {
        var trimmed = WindowLayoutService.NormalizeName("  Desk  ");
        var blank = WindowLayoutService.NormalizeName("   ");

        Assert.True(trimmed.Ok);
        Assert.Equal("Desk", trimmed.Value);
        Assert.False(blank.Ok);
        Assert.Equal("A layout name is required.", blank.Error);
    }

    [Fact]
    public void Save_appends_and_overwrites_ignoring_case()
    {
        var first = WindowLayoutService.Save([], "Desk", [Window("notepad", "A", 1, 2, 3, 4)]);
        var second = WindowLayoutService.Save(first, "desk", [Window("calc", "B", 5, 6, 7, 8)]);

        Assert.Single(second);
        Assert.Equal("desk", second[0].Name);
        Assert.Equal("calc", second[0].Windows[0].ProcessName);
        Assert.Equal("B", second[0].Windows[0].Title);
    }

    [Fact]
    public void Delete_removes_a_layout_ignoring_case()
    {
        var layouts = WindowLayoutService.Save([], "Desk", [Window("notepad", "A", 1, 2, 3, 4)]);
        var deleted = WindowLayoutService.Delete(layouts, "DESK");
        var missing = WindowLayoutService.Delete(layouts, "Other");

        Assert.Empty(deleted);
        Assert.Single(missing);
    }

    [Fact]
    public void Match_requires_process_and_exact_title_and_returns_the_first_duplicate()
    {
        var saved = Window("Notepad", "Notes", 0, 0, 10, 10);
        var open = new[]
        {
            Snapshot("notepad", "Notes", 1),
            Snapshot("notepad", "Notes", 2),
            Snapshot("notepad", "notes", 3)
        };

        var match = WindowLayoutService.Match(saved, open);
        var wrongTitle = WindowLayoutService.Match(Window("notepad", "notes", 0, 0, 10, 10), [Snapshot("notepad", "Notes", 1)]);
        var missing = WindowLayoutService.Match(saved, [Snapshot("calc", "Notes", 1)]);

        Assert.NotNull(match);
        Assert.Equal(1, match!.Left);
        Assert.Null(wrongTitle);
        Assert.Null(missing);
    }

    [Fact]
    public void Clamp_keeps_an_on_screen_rectangle_and_moves_an_off_screen_rectangle()
    {
        var screen = new ScreenRect(0, 0, 100, 100);
        var onScreen = WindowLayoutService.Clamp(new ScreenRect(10, 10, 20, 20), [screen]);
        var offScreen = WindowLayoutService.Clamp(new ScreenRect(400, 400, 20, 20), [screen]);
        var empty = WindowLayoutService.Clamp(new ScreenRect(400, 400, 20, 20), []);

        Assert.Equal(new ScreenRect(10, 10, 20, 20), onScreen);
        Assert.Equal(new ScreenRect(80, 80, 20, 20), offScreen);
        Assert.Equal(new ScreenRect(400, 400, 20, 20), empty);
    }

    private static SavedWindow Window(string process, string title, int left, int top, int width, int height) =>
        new()
        {
            ProcessName = process,
            Title = title,
            Left = left,
            Top = top,
            Width = width,
            Height = height
        };

    private static WindowSnapshot Snapshot(string process, string title, int left) =>
        new(process, title, left, 0, 10, 10, false, false);
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "FullyQualifiedName~WindowLayout"`

Expected: FAIL because `WindowLayoutService` and `WindowLayouts` do not exist.

- [ ] **Step 3: Write the Core types and settings**

Create `src/Toolkit.Core/ScreenRect.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ScreenRect(int Left, int Top, int Width, int Height);
```

Create `src/Toolkit.Core/WindowSnapshot.cs`:

```csharp
namespace Toolkit.Core;

public sealed record WindowSnapshot(
    string ProcessName,
    string Title,
    int Left,
    int Top,
    int Width,
    int Height,
    bool Maximized,
    bool Minimized);
```

Create `src/Toolkit.Core/SavedWindow.cs`:

```csharp
namespace Toolkit.Core;

public sealed class SavedWindow
{
    public string ProcessName { get; set; } = "";
    public string Title { get; set; } = "";
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
```

Create `src/Toolkit.Core/WindowLayout.cs`:

```csharp
namespace Toolkit.Core;

public sealed class WindowLayout
{
    public string Name { get; set; } = "";
    public List<SavedWindow> Windows { get; set; } = new();
}
```

Create `src/Toolkit.Core/WindowLayoutService.cs`:

```csharp
namespace Toolkit.Core;

public static class WindowLayoutService
{
    public static CoreResult<string> NormalizeName(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            return CoreResult<string>.Fail("A layout name is required.");
        return CoreResult<string>.Success(trimmed);
    }

    public static IReadOnlyList<WindowLayout> Save(
        IReadOnlyList<WindowLayout> layouts,
        string name,
        IReadOnlyList<SavedWindow> windows)
    {
        var stored = name.Trim();
        var next = new List<WindowLayout>();
        var replaced = false;
        foreach (var layout in layouts)
        {
            if (!replaced && string.Equals(layout.Name, stored, StringComparison.OrdinalIgnoreCase))
            {
                next.Add(Copy(stored, windows));
                replaced = true;
            }
            else
            {
                next.Add(Copy(layout.Name, layout.Windows));
            }
        }

        if (!replaced)
            next.Add(Copy(stored, windows));
        return next;
    }

    public static IReadOnlyList<WindowLayout> Delete(IReadOnlyList<WindowLayout> layouts, string name)
    {
        var next = new List<WindowLayout>();
        foreach (var layout in layouts)
        {
            if (!string.Equals(layout.Name, name, StringComparison.OrdinalIgnoreCase))
                next.Add(Copy(layout.Name, layout.Windows));
        }

        return next;
    }

    public static WindowSnapshot? Match(SavedWindow saved, IReadOnlyList<WindowSnapshot> open)
    {
        foreach (var window in open)
        {
            if (string.Equals(window.ProcessName, saved.ProcessName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(window.Title, saved.Title, StringComparison.Ordinal))
                return window;
        }

        return null;
    }

    public static ScreenRect Clamp(ScreenRect window, IReadOnlyList<ScreenRect> screens)
    {
        var width = window.Width < 1 ? 1 : window.Width;
        var height = window.Height < 1 ? 1 : window.Height;
        var current = new ScreenRect(window.Left, window.Top, width, height);
        if (screens.Count == 0)
            return current;

        foreach (var screen in screens)
        {
            if (Intersects(current, screen))
                return current;
        }

        var nearest = screens[0];
        var best = Distance(current, nearest);
        for (var i = 1; i < screens.Count; i++)
        {
            var distance = Distance(current, screens[i]);
            if (distance < best)
            {
                best = distance;
                nearest = screens[i];
            }
        }

        var left = current.Left;
        var top = current.Top;
        if (width > nearest.Width)
            left = nearest.Left;
        else
        {
            if (left < nearest.Left)
                left = nearest.Left;
            if (left + width > nearest.Left + nearest.Width)
                left = nearest.Left + nearest.Width - width;
        }

        if (height > nearest.Height)
            top = nearest.Top;
        else
        {
            if (top < nearest.Top)
                top = nearest.Top;
            if (top + height > nearest.Top + nearest.Height)
                top = nearest.Top + nearest.Height - height;
        }

        return new ScreenRect(left, top, width, height);
    }

    private static bool Intersects(ScreenRect window, ScreenRect screen) =>
        window.Left < screen.Left + screen.Width &&
        window.Left + window.Width > screen.Left &&
        window.Top < screen.Top + screen.Height &&
        window.Top + window.Height > screen.Top;

    private static long Distance(ScreenRect window, ScreenRect screen)
    {
        var windowX = window.Left + window.Width / 2;
        var windowY = window.Top + window.Height / 2;
        var screenX = screen.Left + screen.Width / 2;
        var screenY = screen.Top + screen.Height / 2;
        var dx = (long)windowX - screenX;
        var dy = (long)windowY - screenY;
        return dx * dx + dy * dy;
    }

    private static WindowLayout Copy(string name, IReadOnlyList<SavedWindow> windows)
    {
        var copy = new WindowLayout { Name = name };
        foreach (var window in windows)
        {
            copy.Windows.Add(new SavedWindow
            {
                ProcessName = window.ProcessName,
                Title = window.Title,
                Left = window.Left,
                Top = window.Top,
                Width = window.Width,
                Height = window.Height
            });
        }

        return copy;
    }
}
```

In `src/Toolkit.Core/SettingsDocument.cs`, add this property after `ColorHistory`:

```csharp
public List<WindowLayout> WindowLayouts { get; set; } = new();
```

In `FromJson`, after the `ColorHistory` cleanup and before `PinnedClipboardItems`, add:

```csharp
document.WindowLayouts ??= new List<WindowLayout>();
var layouts = new List<WindowLayout>();
foreach (var layout in document.WindowLayouts)
{
    if (layout is null)
        continue;
    var name = (layout.Name ?? "").Trim();
    if (name.Length == 0)
        continue;
    if (layouts.Exists(existing => string.Equals(existing.Name, name, StringComparison.OrdinalIgnoreCase)))
        continue;
    layout.Windows ??= new List<SavedWindow>();
    var windows = new List<SavedWindow>();
    foreach (var window in layout.Windows)
    {
        if (window is null)
            continue;
        var process = window.ProcessName ?? "";
        var title = window.Title ?? "";
        if (process.Trim().Length == 0 || title.Trim().Length == 0 || window.Width < 1 || window.Height < 1)
            continue;
        windows.Add(new SavedWindow
        {
            ProcessName = process,
            Title = title,
            Left = window.Left,
            Top = window.Top,
            Width = window.Width,
            Height = window.Height
        });
    }

    if (windows.Count == 0)
        continue;
    layouts.Add(new WindowLayout { Name = name, Windows = windows });
}

document.WindowLayouts = layouts;
```

A blank process name or title is detected after trim. A kept process name and title stay exactly as stored.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test`

Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/Toolkit.Core/ScreenRect.cs src/Toolkit.Core/WindowSnapshot.cs src/Toolkit.Core/SavedWindow.cs src/Toolkit.Core/WindowLayout.cs src/Toolkit.Core/WindowLayoutService.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/WindowLayoutServiceTests.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: add window layout matching and clamping"
```

Set the author environment variables from Global Constraints on that commit.

---

### Task 2: Window source and layout view

**Files:**
- Create: `src/Toolkit.App/Tools/WindowLayout/IWindowSource.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowsWindowSource.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutRow.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutViewModel.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutView.xaml`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutView.xaml.cs`
- Create: `src/Toolkit.App/Tools/WindowLayout/WindowLayoutToolModule.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `ScreenRect`, `WindowSnapshot`, `SavedWindow`, `WindowLayout`, `WindowLayoutService`, `SettingsDocument.WindowLayouts`, `ISettingsStore`, `ViewModelBase`, `RelayCommand`
- Produces: sidebar tool `window-layout` / Window Layout Manager

- [ ] **Step 1: Write the window source**

Create `src/Toolkit.App/Tools/WindowLayout/IWindowSource.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public interface IWindowSource
{
    CoreResult<IReadOnlyList<WindowSnapshot>> List();
    CoreResult<IReadOnlyList<ScreenRect>> Screens();
    CoreResult<bool> Move(WindowSnapshot window, ScreenRect bounds);
}
```

Create `src/Toolkit.App/Tools/WindowLayout/WindowsWindowSource.cs`:

```csharp
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public sealed class WindowsWindowSource : IWindowSource
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    public CoreResult<IReadOnlyList<WindowSnapshot>> List()
    {
        try
        {
            var rows = new List<WindowSnapshot>();
            EnumWindows((hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd))
                    return true;
                if ((GetWindowLong(hwnd, GwlExStyle) & WsExToolWindow) != 0)
                    return true;
                GetWindowThreadProcessId(hwnd, out var pid);
                if (pid == (uint)Environment.ProcessId)
                    return true;
                var title = ReadTitle(hwnd);
                if (title.Length == 0)
                    return true;
                if (!GetWindowRect(hwnd, out var rect))
                    return true;
                var process = ReadProcess((int)pid);
                if (process.Length == 0)
                    return true;
                rows.Add(new WindowSnapshot(
                    process,
                    title,
                    rect.Left,
                    rect.Top,
                    rect.Right - rect.Left,
                    rect.Bottom - rect.Top,
                    IsZoomed(hwnd),
                    IsIconic(hwnd)));
                return true;
            }, IntPtr.Zero);
            return CoreResult<IReadOnlyList<WindowSnapshot>>.Success(rows);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<WindowSnapshot>>.Fail("The windows could not be read.");
        }
    }

    public CoreResult<IReadOnlyList<ScreenRect>> Screens()
    {
        try
        {
            var screens = new List<ScreenRect>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
            {
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref info))
                {
                    screens.Add(new ScreenRect(
                        info.Monitor.Left,
                        info.Monitor.Top,
                        info.Monitor.Right - info.Monitor.Left,
                        info.Monitor.Bottom - info.Monitor.Top));
                }

                return true;
            }, IntPtr.Zero);
            return CoreResult<IReadOnlyList<ScreenRect>>.Success(screens);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<ScreenRect>>.Fail("The windows could not be moved.");
        }
    }

    public CoreResult<bool> Move(WindowSnapshot window, ScreenRect bounds)
    {
        try
        {
            var hwnd = Find(window);
            if (hwnd == IntPtr.Zero)
                return CoreResult<bool>.Fail("The windows could not be moved.");
            if (!SetWindowPos(hwnd, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SwpNoZOrder | SwpNoActivate))
                return CoreResult<bool>.Fail("The windows could not be moved.");
            return CoreResult<bool>.Success(true);
        }
        catch (Exception)
        {
            return CoreResult<bool>.Fail("The windows could not be moved.");
        }
    }

    private static IntPtr Find(WindowSnapshot target)
    {
        var found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd))
                return true;
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == (uint)Environment.ProcessId)
                return true;
            var title = ReadTitle(hwnd);
            var process = ReadProcess((int)pid);
            if (string.Equals(process, target.ProcessName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(title, target.Title, StringComparison.Ordinal))
            {
                found = hwnd;
                return false;
            }

            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static string ReadTitle(IntPtr hwnd)
    {
        var length = GetWindowTextLength(hwnd);
        if (length <= 0)
            return "";
        var text = new StringBuilder(length + 1);
        return GetWindowText(hwnd, text, text.Capacity) > 0 ? text.ToString() : "";
    }

    private static string ReadProcess(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch (Exception)
        {
            return "";
        }
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
```

- [ ] **Step 2: Write the view model and view**

Create `src/Toolkit.App/Tools/WindowLayout/WindowLayoutRow.cs`:

```csharp
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public sealed class WindowLayoutRow : ViewModelBase
{
    private bool _selected;

    public WindowLayoutRow(WindowSnapshot snapshot)
    {
        Snapshot = snapshot;
    }

    public WindowSnapshot Snapshot { get; }
    public string ProcessName => Snapshot.ProcessName;
    public string Title => Snapshot.Title;
    public bool Selected { get => _selected; set => Set(ref _selected, value); }
}
```

Create `src/Toolkit.App/Tools/WindowLayout/WindowLayoutViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public sealed class WindowLayoutViewModel : ViewModelBase
{
    private readonly SettingsDocument _settings;
    private readonly ISettingsStore _store;
    private readonly IWindowSource _source;
    private string _name = "";
    private WindowLayout? _selectedLayout;

    public WindowLayoutViewModel(SettingsDocument settings, ISettingsStore store, IWindowSource source)
    {
        _settings = settings;
        _store = store;
        _source = source;
        Windows = [];
        Layouts = new ObservableCollection<WindowLayout>(settings.WindowLayouts);
        RefreshCommand = new RelayCommand(Refresh, OnError);
        SaveCommand = new RelayCommand(Save, OnError);
        RestoreCommand = new RelayCommand(Restore, OnError);
        DeleteCommand = new RelayCommand(Delete, OnError);
        Refresh();
    }

    public ObservableCollection<WindowLayoutRow> Windows { get; }
    public ObservableCollection<WindowLayout> Layouts { get; }
    public string Name { get => _name; set => Set(ref _name, value); }
    public WindowLayout? SelectedLayout { get => _selectedLayout; set => Set(ref _selectedLayout, value); }
    public ICommand RefreshCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand DeleteCommand { get; }

    private void Refresh()
    {
        var listed = _source.List();
        if (!listed.Ok)
        {
            Status = listed.Error!;
            return;
        }

        Windows.Clear();
        foreach (var window in listed.Value!)
            Windows.Add(new WindowLayoutRow(window));
        Status = "";
    }

    private void Save()
    {
        var normalized = WindowLayoutService.NormalizeName(Name);
        if (!normalized.Ok)
        {
            Status = normalized.Error!;
            return;
        }

        var windows = new List<SavedWindow>();
        foreach (var row in Windows)
        {
            if (!row.Selected)
                continue;
            windows.Add(new SavedWindow
            {
                ProcessName = row.Snapshot.ProcessName,
                Title = row.Snapshot.Title,
                Left = row.Snapshot.Left,
                Top = row.Snapshot.Top,
                Width = row.Snapshot.Width,
                Height = row.Snapshot.Height
            });
        }

        if (windows.Count == 0)
        {
            Status = "Select at least one window.";
            return;
        }

        var savedLayouts = WindowLayoutService.Save(_settings.WindowLayouts, normalized.Value!, windows);
        ReplaceLayouts(savedLayouts);
        Status = _store.Save() ? "" : "Settings could not be saved.";
    }

    private void Restore()
    {
        if (SelectedLayout is null)
        {
            Status = "Select a layout.";
            return;
        }

        var listed = _source.List();
        if (!listed.Ok)
        {
            Status = listed.Error!;
            return;
        }

        var screens = _source.Screens();
        if (!screens.Ok)
        {
            Status = "The windows could not be moved.";
            return;
        }

        foreach (var saved in SelectedLayout.Windows)
        {
            var match = WindowLayoutService.Match(saved, listed.Value!);
            if (match is null || match.Maximized || match.Minimized)
                continue;
            var bounds = WindowLayoutService.Clamp(
                new ScreenRect(saved.Left, saved.Top, saved.Width, saved.Height),
                screens.Value!);
            var moved = _source.Move(match, bounds);
            if (!moved.Ok)
            {
                Status = moved.Error!;
                return;
            }
        }

        Status = "";
        Refresh();
    }

    private void Delete()
    {
        if (SelectedLayout is null)
        {
            Status = "Select a layout.";
            return;
        }

        var remaining = WindowLayoutService.Delete(_settings.WindowLayouts, SelectedLayout.Name);
        ReplaceLayouts(remaining);
        SelectedLayout = null;
        Status = _store.Save() ? "" : "Settings could not be saved.";
    }

    private void ReplaceLayouts(IReadOnlyList<WindowLayout> layouts)
    {
        _settings.WindowLayouts = layouts.ToList();
        Layouts.Clear();
        foreach (var layout in layouts)
            Layouts.Add(layout);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/WindowLayout/WindowLayoutView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.WindowLayout.WindowLayoutView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <Grid>
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="*" />
        <ColumnDefinition Width="280" />
      </Grid.ColumnDefinitions>
      <DockPanel>
        <Button DockPanel.Dock="Top" Content="Refresh" Command="{Binding RefreshCommand}" HorizontalAlignment="Left" Margin="0,0,0,8" Padding="12,4" />
        <ListBox ItemsSource="{Binding Windows}">
          <ListBox.ItemTemplate>
            <DataTemplate>
              <CheckBox IsChecked="{Binding Selected}">
                <TextBlock>
                  <Run Text="{Binding ProcessName}" />
                  <Run Text=" — " />
                  <Run Text="{Binding Title}" />
                </TextBlock>
              </CheckBox>
            </DataTemplate>
          </ListBox.ItemTemplate>
        </ListBox>
      </DockPanel>
      <DockPanel Grid.Column="1" Margin="12,0,0,0">
        <StackPanel DockPanel.Dock="Top" Margin="0,0,0,8">
          <TextBox Text="{Binding Name, UpdateSourceTrigger=PropertyChanged}" />
          <StackPanel Orientation="Horizontal" Margin="0,8,0,0">
            <Button Content="Save" Command="{Binding SaveCommand}" Padding="12,4" />
            <Button Content="Restore" Command="{Binding RestoreCommand}" Margin="8,0,0,0" Padding="12,4" />
            <Button Content="Delete" Command="{Binding DeleteCommand}" Margin="8,0,0,0" Padding="12,4" />
          </StackPanel>
        </StackPanel>
        <ListBox ItemsSource="{Binding Layouts}" DisplayMemberPath="Name" SelectedItem="{Binding SelectedLayout}" />
      </DockPanel>
    </Grid>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/WindowLayout/WindowLayoutView.xaml.cs`:

```csharp
using System.Windows.Controls;

namespace Toolkit.App.Tools.WindowLayout;

public partial class WindowLayoutView : UserControl
{
    public WindowLayoutView(WindowLayoutViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
```

Create `src/Toolkit.App/Tools/WindowLayout/WindowLayoutToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public sealed class WindowLayoutToolModule : IToolModule
{
    public string Id => "window-layout";
    public string Title => "Window Layout Manager";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new WindowLayoutView(new WindowLayoutViewModel(settings, store, new WindowsWindowSource()));
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.WindowLayout;` and register `new WindowLayoutToolModule()` after `new ColorPickerToolModule()`.

- [ ] **Step 3: Build and test**

Run: `dotnet test`

Expected: PASS

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: success with 0 errors.

- [ ] **Step 4: Check the view by hand**

Run the app. Select Window Layout Manager. Confirm Toolkit is not in the window list. Check two other windows, save a layout, move those windows, restore the layout, and confirm they return. Minimize one saved window, restore again, and confirm that window stays minimized. Delete the layout and confirm it leaves the list. Leave the tool, come back, and confirm a remaining layout is restored. Do not commit `toolkit-settings.json`.

- [ ] **Step 5: Commit**

```bash
git add src/Toolkit.App/Tools/WindowLayout src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the window layout manager"
```

Set the author environment variables from Global Constraints on that commit.
