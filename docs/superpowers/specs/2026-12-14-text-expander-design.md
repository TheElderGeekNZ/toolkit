# Text expander

Date: 2026-12-14
Status: Draft

## Purpose

Add one tool that stores text snippets, shows the expansion for a shortcut typed in the tool, and copies that expansion.

This is F005 from the backlog. The first version stays inside the toolkit. It does not expand text in other programs.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the snippet catalog. `Toolkit.App` owns the view and the clipboard.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass snippets in memory. They never read or write the clipboard, and they never create a file.
- A shortcut is stored as typed. It is not trimmed.
- A shortcut is blank when its length is 0, or when every character is a space (`U+0020`). A tab or a newline is not a space.
- An expansion is stored as typed. It is not trimmed. It may be empty, and it may contain more than one line.
- A match is an exact ordinal comparison. `sig` does not match `Sig` or `sig `.
- Two snippets cannot share a shortcut. `sig` and `Sig` are different shortcuts.
- The shortcut is the identity of a snippet. An edit remembers the original shortcut.
- The catalog never touches the clipboard or the disk.
- There is no global keyboard hook.

## Scope

In:

- Sidebar entry `snippets` / Text Expander, after File Renamer.
- A lookup shortcut, the matching expansion, and Copy.
- An editor that adds, replaces, and deletes snippets.
- Remembering the snippet list in `toolkit-settings.json`.

Out:

- Expanding a shortcut typed in another program.
- A global hotkey.
- Rich text, variables, or dates inside an expansion.
- Search across expansions.
- A separate snippets file.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed class Snippet
{
    public string Shortcut { get; set; } = "";
    public string Expansion { get; set; } = "";
}

public sealed class SnippetCatalog
{
    public SnippetCatalog(IReadOnlyList<Snippet> snippets);
    public IReadOnlyList<Snippet> Snippets { get; }
    public string? Find(string typed);
    public CoreResult<IReadOnlyList<Snippet>> Add(string shortcut, string expansion);
    public CoreResult<IReadOnlyList<Snippet>> Replace(string originalShortcut, string shortcut, string expansion);
    public CoreResult<IReadOnlyList<Snippet>> Remove(string originalShortcut);
}
```

`Find` returns the expansion, or null when nothing matches. An expansion that is only spaces is not empty. If the loaded list already contains two equal shortcuts, `Find` returns the earlier expansion. `Add` appends. `Replace` keeps the snippet's place in the list. `Remove` drops that snippet and leaves the others in order. `Add`, `Replace`, and `Remove` return a new list and leave the previous list unchanged. `Add` and `Replace` still reject a shortcut that another snippet already uses.

`SettingsDocument` gains `Snippets`, a `List<Snippet>` that defaults to empty. The JSON name is `snippets`. Each item uses `shortcut` and `expansion`. A null list loads as empty. A null entry is dropped. A null shortcut or expansion loads as `""`.

`Toolkit.App` adds `TextExpanderToolModule`, `TextExpanderViewModel`, and `TextExpanderView`. The module id is `snippets` and the title is `Text Expander`. The view has a lookup shortcut, a read-only multi-line expansion, Copy, a list of saved shortcuts, and an editor with the shortcut, a multi-line expansion, Add, Save, and Delete. Enter in the lookup box runs Copy. Enter in the editor expansion inserts a newline. Enter in the editor shortcut does not add or save.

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

## Data flow

Opening the tool loads the saved snippets. The lookup box, the shown expansion, and the editor are empty. Nothing is selected, and the clipboard is not used. A successful open leaves the status line empty. The list shows the shortcuts in saved order and does not show the expansions.

Typing in the lookup box updates the shown expansion on each change. A match shows that expansion. Anything else clears the shown expansion. The lookup text is not trimmed. Changing the lookup box does not change the editor, and it does not save.

Copy uses the current lookup text. Enter in the lookup box does the same thing. A match whose expansion is not empty is placed on the clipboard. Copy does not save.

Selecting a shortcut fills the editor and remembers that shortcut as the original. It does not change the lookup box or the shown expansion.

Add uses the editor fields. It does not remove the selected snippet. A successful add appends the snippet, saves the list, refreshes the list, and clears the editor and the remembered shortcut.

Save uses the remembered original shortcut. It replaces that snippet with the editor fields and keeps its place. A successful save refreshes the list and clears the editor and the remembered shortcut. Saving the same shortcut and expansion is a success.

Delete uses the remembered original shortcut, not the text currently in the editor. The view asks `Delete this snippet?` with the title `Text Expander`. No leaves the list, the editor, and the status unchanged. Yes removes that snippet, saves, refreshes the list, and clears the editor and the remembered shortcut.

A catalog failure leaves the list and the saved snippets unchanged. A catalog success that cannot be written to disk still shows the new list, and the status is `Settings could not be saved.`

## Error handling

Expected catalog failures return a `CoreResult` and do not throw. The window stays open.

A duplicate message quotes the shortcut as typed, inside single quotes. A shortcut that itself contains a single quote is not escaped.

| Condition | Status |
| --- | --- |
| Shortcut is empty or only spaces | `Enter a shortcut.` |
| Shortcut matches another snippet | `The shortcut 'addr' already exists.` The quotes contain the shortcut as typed. |
| Save or Delete with nothing selected | `Select a snippet.` Delete does not ask. |
| The original shortcut is no longer in the list | `That snippet is gone.` |
| Copy finds no match | `No matching snippet.` The clipboard is unchanged. |
| Copy finds an empty expansion | `The expansion is empty.` The clipboard is unchanged. |
| Copy succeeds | `Copied.` |
| Add succeeds | `Added.` |
| Save succeeds | `Saved.` |
| Delete succeeds | `Deleted.` |
| Success that cannot be saved | `Settings could not be saved.` |

When a catalog change is applied in memory and `Save` returns false, the status becomes `Settings could not be saved.` The list on screen already shows the change.

A clipboard call that throws shows the exception message.

## Testing

`tests/Toolkit.Core.Tests/SnippetCatalogTests.cs` covers the catalog. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers the snippet list. There is no app test project. The view model and the clipboard are not unit tested.

- `sig` with expansion `hello` is found as `hello`.
- An expansion of two lines is returned with the newline.
- `Sig` does not match `sig`.
- `sig ` does not match `sig`.
- An empty lookup matches nothing.
- `sig` and `Sig` can both be stored.
- Adding `""` or `"   "` fails with `Enter a shortcut.` The list is unchanged.
- Replacing `a` with a blank shortcut fails with `Enter a shortcut.` The list is unchanged.
- An empty expansion can be stored, and finding that shortcut returns `""`.
- Adding `sig` twice fails with `The shortcut 'sig' already exists.` The list still has one snippet.
- Adding `a` and then `b` keeps that order.
- Replacing `a` with `c` keeps that snippet in its original place.
- Replacing `a` with `b`, when `b` already exists, fails and leaves the list unchanged.
- Replacing a shortcut that is not in the list fails with `That snippet is gone.`
- Removing `a` from `a`, `b` leaves `b`.
- Removing a shortcut that is not in the list fails with `That snippet is gone.`
- The snippet list round-trips. A null list loads as empty. A null shortcut or expansion loads as `""`. A null entry is dropped.

The view is checked by hand. Add shortcut `sig` and a two-line expansion. Type `sig`, confirm both lines are shown, and Copy. The status is `Copied.` Type `Sig` and the shown expansion clears. Copy. The status is `No matching snippet.` Add `sig` again. The status is `The shortcut 'sig' already exists.` and the list still has one shortcut. Close, launch again, and Text Expander is selected with `sig` in the list. The lookup box and the editor are empty. Select `sig`, choose Delete, and decline. The snippet stays. Delete again and confirm. The list is empty and the status is `Deleted.` Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
