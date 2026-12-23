# Window Layout Manager

Date: 2026-12-23
Status: Draft

## Purpose

Add one tool that lists visible desktop windows, saves a named layout of the windows you choose, and later restores those windows to the saved positions and sizes.

This is F004 from the backlog. The first version moves windows that are already open. It does not launch apps, snap windows, or remember Toolkit's own window.

## Decisions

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

## Scope

In:

- Sidebar entry `window-layout` / Window Layout Manager, after Color Picker and Palette.
- A window list with checkboxes, Refresh, a layout name box, Save, a saved-layout list, Restore, and Delete.
- Saving, overwriting, restoring, and deleting named layouts.
- Skipping missing, maximized, or minimized windows on restore.
- Clamping an off-screen rectangle onto the nearest visible screen.

Out:

- Launching a missing app.
- Snap-to-half or snap-to-quarter.
- Restoring maximized or minimized state.
- Moving Toolkit's own window.
- A global hotkey.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record ScreenRect(int Left, int Top, int Width, int Height);

public sealed record WindowSnapshot(
    string ProcessName,
    string Title,
    int Left,
    int Top,
    int Width,
    int Height,
    bool Maximized,
    bool Minimized);

public sealed class SavedWindow
{
    public string ProcessName { get; set; } = "";
    public string Title { get; set; } = "";
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}

public sealed class WindowLayout
{
    public string Name { get; set; } = "";
    public List<SavedWindow> Windows { get; set; } = new();
}

public static class WindowLayoutService
{
    public static CoreResult<string> NormalizeName(string name);
    public static IReadOnlyList<WindowLayout> Save(
        IReadOnlyList<WindowLayout> layouts,
        string name,
        IReadOnlyList<SavedWindow> windows);
    public static IReadOnlyList<WindowLayout> Delete(
        IReadOnlyList<WindowLayout> layouts,
        string name);
    public static WindowSnapshot? Match(
        SavedWindow saved,
        IReadOnlyList<WindowSnapshot> open);
    public static ScreenRect Clamp(ScreenRect window, IReadOnlyList<ScreenRect> screens);
}
```

`NormalizeName` trims the name. An empty result returns `A layout name is required.`

`Save` replaces a layout whose name matches ignoring case, or appends a new layout. The stored name is the trimmed name that was just saved. The window list is stored in the order given.

`Delete` removes the layout whose name matches ignoring case. A missing name leaves the list unchanged.

`Match` returns the first open window whose process name equals the saved process name ignoring case and whose title equals the saved title with an ordinal comparison. No match returns null.

`Clamp` first raises a width or height below 1 to 1. It keeps the rectangle when it intersects any screen. Intersection means the rectangles overlap by at least one pixel. When `screens` is empty, the rectangle is unchanged. When there is no intersection, the nearest screen is the one whose center is closest to the window center, using squared distance. The window is then shifted so it lies inside that screen when it fits. If the window is wider or taller than the screen, that edge is aligned to the screen's left or top. Width and height stay as saved after the minimum of 1.

`SettingsDocument` adds `WindowLayouts` as a list of `WindowLayout`. A missing or null list loads as empty. `FromJson` drops a null layout, a layout whose name is empty after trim, and a layout with no remaining windows. It drops a null window, a window with an empty process name or title after trim, and a window whose width or height is below 1. Duplicate layout names, ignoring case, keep the first copy.

`Toolkit.App` adds `IWindowSource` in the app, not in Core:

```csharp
public interface IWindowSource
{
    CoreResult<IReadOnlyList<WindowSnapshot>> List();
    CoreResult<IReadOnlyList<ScreenRect>> Screens();
    CoreResult<bool> Move(WindowSnapshot window, ScreenRect bounds);
}
```

`WindowsWindowSource` implements that interface. `List` enumerates visible top-level windows, skips windows with an empty title, skips tool windows, and skips windows that belong to the Toolkit process. Each row stores process name without `.exe`, the exact title, the current rectangle, and whether the window is maximized or minimized. `Screens` returns the current monitor rectangles. `Move` sets the window position and size and does not change maximized or minimized state.

`Toolkit.App` also adds `WindowLayoutToolModule`, `WindowLayoutViewModel`, and `WindowLayoutView` in `Toolkit.App.Tools.WindowLayout`. The module id is `window-layout` and the title is `Window Layout Manager`.

The sidebar order is:

| Order | Title | Id |
| --- | --- | --- |
| 1 | Hash & Encoding | `hash-encoding` |
| 2 | Formatter | `formatter` |
| 3 | Subnet Calculator | `subnet` |
| 4 | Timestamp Converter | `timestamp` |
| 5 | Regex Tester | `regex` |
| 6 | Environment Variables | `environment` |
| 7 | DNS Lookup | `dns` |
| 8 | File Renamer | `rename` |
| 9 | Text Expander | `snippets` |
| 10 | Quick Notes | `notes` |
| 11 | Disk Analyzer | `disk` |
| 12 | HTTP Client | `http` |
| 13 | Port Scanner | `scan` |
| 14 | Ping | `ping` |
| 15 | Process Manager | `process` |
| 16 | Clipboard History | `clipboard` |
| 17 | Code Snippets | `code-snippets` |
| 18 | Duplicate Finder | `duplicates` |
| 19 | Startup and Services | `startup` |
| 20 | System Resource Dashboard | `resources` |
| 21 | Bandwidth and Connection Monitor | `connections` |
| 22 | Color Picker and Palette | `color-picker` |
| 23 | Window Layout Manager | `window-layout` |

## Data flow

Opening the tool loads the saved layouts and lists the current windows. Every window starts unchecked. Refresh lists the windows again and clears the checks.

Save reads the name box and the checked windows. It stores each checked window's process name, title, left, top, width, and height, writes the layout list, and saves settings.

Restore uses the selected layout. For each saved window it finds a match in a fresh window list. A missing match is skipped. A maximized or minimized match is skipped. Any other match is clamped against the current screens and moved.

Delete removes the selected layout and saves settings.

## Error handling

Expected failures return a `CoreResult` or a status string and do not throw. The window stays open.

| Condition | Result |
| --- | --- |
| Save with a trimmed empty name | `A layout name is required.` |
| Save with no window checked | `Select at least one window.` |
| Restore or Delete with no layout selected | `Select a layout.` |
| A saved window is not open | That window is skipped. |
| A matched window is maximized or minimized | That window is left as it is. |
| The window list cannot be read | `The windows could not be read.` |
| A window cannot be moved | `The windows could not be moved.` Restore stops at the first failed move. |
| Layouts cannot be saved | `Settings could not be saved.` |

A restore that skips every window still succeeds and shows no error.

## Testing

`tests/Toolkit.Core.Tests/WindowLayoutServiceTests.cs` covers `WindowLayoutService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `WindowLayouts`. There is no app test project. The view model and `WindowsWindowSource` are not unit tested. Tests never list or move a live window.

- `NormalizeName` trims a name and rejects a blank name.
- `Save` appends a new layout and overwrites a name that matches ignoring case.
- `Delete` removes a layout by name ignoring case.
- `Match` requires the same process name ignoring case and the exact title, and returns the first duplicate.
- `Clamp` leaves an on-screen rectangle unchanged and moves an off-screen rectangle onto the nearest screen.
- `WindowLayouts` round-trips, and a null list loads as empty.

The view is checked by hand. Select Window Layout Manager. Confirm Toolkit is not in the window list. Check two other windows, save a layout, move those windows, restore the layout, and confirm they return. Minimize one saved window, restore again, and confirm that window stays minimized. Delete the layout and confirm it leaves the list. Leave the tool, come back, and confirm a remaining layout is restored. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
