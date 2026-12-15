# Quick notes

Date: 2026-12-15
Status: Draft

## Purpose

Add one tool that stores notes, shows their titles, and lets the user add, edit, and delete them.

This is F023 from the backlog. The first version stays inside the toolkit. It does not render markdown, float above other windows, or search.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the note catalog. `Toolkit.App` owns the view.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass notes in memory. They never create a file.
- A title is stored as typed. It is not trimmed.
- A title is blank when its length is 0, or when every character is a space (`U+0020`). A tab or a newline is not a space.
- A body is stored as typed. It is not trimmed. It may be empty, and it may contain more than one line. It is not rendered.
- A match is an exact ordinal comparison. `Work` does not match `work` or `Work `.
- Two notes cannot share a title. `Work` and `work` are different titles.
- The title is the identity of a note. An edit remembers the original title.
- The catalog never touches the disk.
- There is no search and no floating window.

## Scope

In:

- Sidebar entry `notes` / Quick Notes, after Text Expander.
- A list of titles, a title, a multi-line body, Add, Save, and Delete.
- Remembering the note list in `toolkit-settings.json`.

Out:

- A floating window.
- Search.
- Rendered markdown.
- Rich text, checklists, or attachments.
- A separate notes file.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed class Note
{
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
}

public sealed class NoteCatalog
{
    public NoteCatalog(IReadOnlyList<Note> notes);
    public IReadOnlyList<Note> Notes { get; }
    public string? Find(string title);
    public CoreResult<IReadOnlyList<Note>> Add(string title, string body);
    public CoreResult<IReadOnlyList<Note>> Replace(string originalTitle, string title, string body);
    public CoreResult<IReadOnlyList<Note>> Remove(string originalTitle);
}
```

`Find` returns the body, or null when nothing matches. A body that is only spaces is not empty. If the loaded list already contains two equal titles, `Find` returns the earlier body. `Add` appends. `Replace` keeps the note's place in the list. `Remove` drops that note and leaves the others in order. `Add`, `Replace`, and `Remove` return a new list and leave the previous list unchanged. `Add` and `Replace` still reject a title that another note already uses.

`SettingsDocument` gains `Notes`, a `List<Note>` that defaults to empty. The JSON name is `notes`. Each item uses `title` and `body`. A null list loads as empty. A null entry is dropped. A null title or body loads as `""`.

`Toolkit.App` adds `QuickNotesToolModule`, `QuickNotesViewModel`, and `QuickNotesView`. The module id is `notes` and the title is `Quick Notes`. The view has a list of titles and an editor with the title, a multi-line body, Add, Save, and Delete. Enter in the body inserts a newline. Enter in the title does not add or save.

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

## Data flow

Opening the tool loads the saved notes. The editor is empty. Nothing is selected. A successful open leaves the status line empty. The list shows the titles in saved order and does not show the bodies.

Selecting a title fills the editor and remembers that title as the original. It does not save.

Typing in the title or the body does not write and does not change which note is selected.

Add uses the editor fields. It does not remove the selected note. A successful add appends the note, saves the list, refreshes the list, and clears the editor and the remembered title.

Save uses the remembered original title. It replaces that note with the editor fields and keeps its place. A successful save refreshes the list and clears the editor and the remembered title. Saving the same title and body is a success.

Delete uses the remembered original title, not the text currently in the title box. The view asks `Delete this note?` with the title `Quick Notes`. No leaves the list, the editor, and the status unchanged. Yes removes that note, saves, refreshes the list, and clears the editor and the remembered title.

A catalog failure leaves the list and the saved notes unchanged. A catalog success that cannot be written to disk still shows the new list, and the status is `Settings could not be saved.`

## Error handling

Expected catalog failures return a `CoreResult` and do not throw. The window stays open.

A duplicate message quotes the title as typed, inside single quotes. A title that itself contains a single quote is not escaped.

| Condition | Status |
| --- | --- |
| Title is empty or only spaces | `Enter a title.` |
| Title matches another note | `The title 'Work' already exists.` The quotes contain the title as typed. |
| Save or Delete with nothing selected | `Select a note.` Delete does not ask. |
| The original title is no longer in the list | `That note is gone.` |
| Add succeeds | `Added.` |
| Save succeeds | `Saved.` |
| Delete succeeds | `Deleted.` |
| Success that cannot be saved | `Settings could not be saved.` |

When a catalog change is applied in memory and `Save` returns false, the status becomes `Settings could not be saved.` The list on screen already shows the change.

## Testing

`tests/Toolkit.Core.Tests/NoteCatalogTests.cs` covers the catalog. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers the note list. There is no app test project. The view model is not unit tested.

- `Work` with body `hello` is found as `hello`.
- A body of two lines is returned with the newline.
- `work` does not match `Work`.
- `Work ` does not match `Work`.
- `Work` and `work` can both be stored.
- Adding `""` or `"   "` fails with `Enter a title.` The list is unchanged.
- Replacing `Work` with a blank title fails with `Enter a title.` The list is unchanged.
- A title that is one tab can be stored.
- An empty body can be stored, and finding that title returns `""`.
- A body of one space is stored and found as that space.
- Adding `Work` twice fails with `The title 'Work' already exists.` The list still has one note.
- Adding `it's` twice fails the second time with `The title 'it's' already exists.`
- Adding `a` and then `b` keeps that order.
- Replacing `a` with `c` keeps that note in its original place.
- Replacing `a` with `b`, when `b` already exists, fails and leaves the list unchanged.
- Replacing a title that is not in the list fails with `That note is gone.`
- Removing `a` from `a`, `b` leaves `b`.
- Removing a title that is not in the list fails with `That note is gone.`
- If the loaded list already contains two notes titled `Work`, `Find` returns the earlier body.
- The note list round-trips. A null list loads as empty. A null title or body loads as `""`. A null entry is dropped.

The view is checked by hand. Add title `Work` and a two-line body. The list shows `Work` and the status is `Added.` Select `Work`, change the body, and Save. The status is `Saved.` Add `Work` again. The status is `The title 'Work' already exists.` and the list still has one title. Close, launch again, and Quick Notes is selected with `Work` in the list. The editor is empty. Select `Work`, choose Delete, and decline. The note stays. Delete again and confirm. The list is empty and the status is `Deleted.` Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
