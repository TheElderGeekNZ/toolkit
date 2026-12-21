# Clipboard History

Date: 2026-12-21
Status: Draft

## Purpose

Add one tool that records plain-text clipboard copies while Toolkit is open, lists them, searches them, pins them, and copies one item back.

This is F001 from the backlog. The first version stores text only. It does not keep images, file drops, or categories.

## Decisions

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
- Images, file drops, a global hotkey, and a tray icon are out of scope.

## Scope

In:

- Sidebar entry `clipboard` / Clipboard History, after Process Manager.
- Search, Copy, Pin, Delete, Clear Unpinned, an item list, and the status line.
- Remembering pinned items in `toolkit-settings.json`.
- Watching the clipboard from Toolkit open until Toolkit close.
- Live search as the user types.

Out:

- Images and copied file paths.
- Categories.
- Watching the clipboard after Toolkit closes.
- A tray icon or startup entry.
- Remembering the last search.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed class ClipboardItem
{
    public string Text { get; set; } = "";
    public bool Pinned { get; set; }
    public DateTimeOffset CopiedAt { get; set; }
}

public sealed class ClipboardCatalog
{
    public ClipboardCatalog(IEnumerable<ClipboardItem>? pinned);
    public IReadOnlyList<ClipboardItem> Items { get; }
    public void Add(string text, DateTimeOffset copiedAt);
    public IReadOnlyList<ClipboardItem> Search(string search);
    public CoreResult<bool> TogglePin(string text);
    public CoreResult<bool> Delete(string text);
    public void ClearUnpinned();
    public IReadOnlyList<ClipboardItem> PinnedItems();
}
```

`Add` skips empty text and text longer than `32 * 1024` by leaving the catalog unchanged. Otherwise it stores the text as typed. If an item with the same ordinal text already exists, that item moves to the front of the pinned group or the unpinned group, its `CopiedAt` becomes `copiedAt`, and its pin state stays. If the text is new, a new unpinned item is inserted at the front of the unpinned group. After a new unpinned insert, if more than 50 items are unpinned, the oldest unpinned item is dropped. Oldest means the smallest `CopiedAt`. When two times compare equal, the ordinal text order decides which is older: the later ordinal text is older.

`Search` returns the visible rows whose `Text` contains `search`, using `StringComparison.OrdinalIgnoreCase`. The search is not trimmed. An empty search returns every row. Visible order is pinned items first, then unpinned items. Within each group, the newest `CopiedAt` comes first. When two times compare equal, the ordinal text order decides.

`TogglePin` fails with `Select an item.` when no item has that ordinal text. Otherwise it flips `Pinned`. Pinning does not change `CopiedAt`. After an unpin, if more than 50 items are unpinned, the oldest unpinned item is dropped, using the same oldest rule as `Add`.

`Delete` fails with `Select an item.` when no item has that ordinal text. Otherwise it removes that item.

`ClearUnpinned` removes every unpinned item and leaves pinned items.

`PinnedItems` returns the pinned items in visible order, for saving.

The constructor loads pinned items only. A null constructor argument loads as no pins. A null, empty, or oversize text is dropped. Duplicate ordinal texts keep the first loaded item. Loaded items are marked pinned.

`SettingsDocument` gains `PinnedClipboardItems`. It defaults to an empty list. The JSON name is `pinnedClipboardItems`. A null loads as an empty list. Null entries are removed. `FromJson` does not apply the catalog size or duplicate rules; the catalog constructor does that when the tool starts.

`Toolkit.App` adds `IClipboardSource` in the App project, because only the App talks to Windows:

```csharp
public interface IClipboardSource
{
    CoreResult<string> ReadText();
    CoreResult<bool> WriteText(string text);
}
```

`WindowsClipboardSource` implements `IClipboardSource`. `ReadText` returns the current Unicode text. If the clipboard has no text, it returns success with `""`. If the clipboard cannot be read, it returns `The clipboard could not be read.` `WriteText` writes Unicode text. If the clipboard cannot be written, it returns `The clipboard could not be written.` Failures do not escape as exceptions.

`Toolkit.App` also adds `ClipboardWatcher`, `ClipboardToolModule`, `ClipboardViewModel`, and `ClipboardView`. The module id is `clipboard` and the title is `Clipboard History`. The watcher starts when the main window opens and stops when the main window closes. On each clipboard change it reads text through `WindowsClipboardSource` and calls `ClipboardCatalog.Add`. A failed read does not change the catalog. A skipped empty or oversize copy does not change the catalog or the status.

The view has Search, Copy, Pin, Delete, Clear Unpinned, the item list, and the status line. Enter in the search box does not copy an item.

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

## Data flow

Toolkit creates one `ClipboardCatalog` from `PinnedClipboardItems` when the main window opens, then starts `ClipboardWatcher`. The catalog lives for the process lifetime. Opening Clipboard History shows the current catalog. Leaving the tool does not stop the watcher.

Each row shows a one-line preview. The preview is the stored text up to the first `\n`, with a trailing `\r` removed, then clipped to 80 characters. A pinned row starts with `Pinned  `. The stored text itself is not clipped, except that copies longer than `32 * 1024` are never stored.

Search filters as the user types. Changing the search does not read the clipboard again.

Copy with no selected row sets `Select an item.` Copy with a selected row writes that item's full text through `WindowsClipboardSource`. A successful write sets `Copied.` The watcher then sees the same text and moves the existing row.

Pin with no selected row sets `Select an item.` Pin with a selected row toggles the pin, saves `PinnedClipboardItems`, and sets `Pinned.` or `Unpinned.`

Delete with no selected row sets `Select an item.` Delete with a selected row removes it. If the deleted item was pinned, the pin list is saved. The status is `Deleted.`

Clear Unpinned removes every unpinned item, leaves pins, and sets `Cleared unpinned.` It does not save, because unpinned items are not stored.

A successful catalog change that is visible in the open tool refreshes the list and sets `{n} items.` for the visible rows, unless a more specific success status from Copy, Pin, Delete, or Clear Unpinned applies.

A pin, unpin, or pin delete that cannot be saved still updates the list. The status becomes `Settings could not be saved.`

A failed clipboard read during watch leaves the catalog unchanged. If Clipboard History is open, the status becomes `The clipboard could not be read.`

A failed clipboard write leaves the list unchanged and sets `The clipboard could not be written.`

## Error handling

Expected failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes is shown as that exception's message.

| Condition | Result |
| --- | --- |
| List or search success | `{n} items.` |
| Copy, Pin, or Delete with no selection | `Select an item.` |
| Copy succeeds | `Copied.` |
| Pin succeeds | `Pinned.` |
| Unpin succeeds | `Unpinned.` |
| Delete succeeds | `Deleted.` |
| Clear Unpinned succeeds | `Cleared unpinned.` |
| Empty copy, or a copy longer than `32 * 1024` | List and status stay unchanged |
| The clipboard cannot be read | `The clipboard could not be read.` |
| The clipboard cannot be written | `The clipboard could not be written.` |
| Success that cannot be saved | `Settings could not be saved.` |

## Testing

`tests/Toolkit.Core.Tests/ClipboardCatalogTests.cs` covers `ClipboardCatalog`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `PinnedClipboardItems`. There is no app test project. The view model is not unit tested. Tests never call `WindowsClipboardSource`.

- Adding `alpha` then `beta` lists `beta` before `alpha`.
- Adding `alpha` again moves `alpha` to the front and keeps one row.
- Adding `""` leaves the catalog unchanged.
- Adding a string of length `32 * 1024 + 1` leaves the catalog unchanged.
- Adding a string of length `32 * 1024` stores it.
- After 51 distinct unpinned adds, the catalog holds the newest 50 unpinned items.
- A pinned item survives 51 later unpinned adds.
- Search `"tool"` keeps `Toolkit` and `MyToolkitHost` and drops `notepad`. Search `""` keeps every row.
- Pinning `alpha` lists it before unpinned items. Unpinning returns it to the unpinned group.
- Unpinning when 50 items are already unpinned drops the oldest unpinned item.
- Delete removes the named item. Clear Unpinned leaves pins.
- The constructor restores only the pinned items it is given.
- `PinnedClipboardItems` round-trips. A null loads as an empty list.

The view is checked by hand. Copy a unique text such as `toolkit-clipboard-check` from another app while Toolkit is open. Select Clipboard History and confirm that text is listed. Search `clipboard-check` and confirm the row stays. Pin it. Copy a second unique text and confirm the pin stays above the new unpinned row. Restart Toolkit, open Clipboard History, and confirm the pin is still listed and the unpinned text is gone. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
