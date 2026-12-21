# Code snippets

Date: 2026-12-21
Status: Draft

## Purpose

Add one tool that stores code snippets, searches them, and copies one body to the clipboard.

This is F014 from the backlog. The first version stays inside the toolkit. It does not use a global hotkey, and it does not share the Text Expander list.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the code snippet catalog. `Toolkit.App` owns the view and the clipboard.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass snippets in memory. They never read or write the clipboard, and they never create a file.
- A title is stored as typed. It is not trimmed.
- A title is blank when its length is 0, or when every character is a space (`U+0020`). A tab or a newline is not a space.
- A language is stored as typed. It is not trimmed. It may be empty.
- A body is stored as typed. It is not trimmed. It may be empty, and it may contain more than one line.
- A title match is an exact ordinal comparison. `Work` does not match `work` or `Work `.
- Two snippets cannot share a title. `Work` and `work` are different titles.
- The title is the identity of a snippet. An edit remembers the original title.
- Search is not trimmed. An empty search keeps every snippet. Matching is a contains check on the title, the language, or the body, using `StringComparison.OrdinalIgnoreCase`.
- The catalog never touches the clipboard or the disk.
- There is no global hotkey.
- Text Expander is unchanged.

## Scope

In:

- Sidebar entry `code-snippets` / Code Snippets, after Clipboard History.
- Search, Copy, a list of titles, and an editor with the title, the language, a multi-line body, Add, Save, and Delete.
- Remembering the snippet list in `toolkit-settings.json`.
- Live search as the user types.

Out:

- A global hotkey.
- Pasting into another program.
- Sharing snippets with Text Expander.
- A fixed language list or a separate language filter.
- Remembering the last search.
- Syntax highlighting.
- A separate snippets file.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed class CodeSnippet
{
    public string Title { get; set; } = "";
    public string Language { get; set; } = "";
    public string Body { get; set; } = "";
}

public sealed class CodeSnippetCatalog
{
    public CodeSnippetCatalog(IReadOnlyList<CodeSnippet> snippets);
    public IReadOnlyList<CodeSnippet> Snippets { get; }
    public CodeSnippet? Find(string title);
    public IReadOnlyList<CodeSnippet> Search(string search);
    public CoreResult<IReadOnlyList<CodeSnippet>> Add(string title, string language, string body);
    public CoreResult<IReadOnlyList<CodeSnippet>> Replace(string originalTitle, string title, string language, string body);
    public CoreResult<IReadOnlyList<CodeSnippet>> Remove(string originalTitle);
}
```

The constructor copies the loaded list. A null constructor argument loads as no snippets. A null entry is dropped. A null title, language, or body loads as `""`. A blank title is dropped. If the loaded list already contains two equal titles, the earlier snippet is kept.

`Find` returns a copy of the snippet, or null when nothing matches.

`Search` returns copies of the snippets whose title, language, or body contains `search`, using `StringComparison.OrdinalIgnoreCase`. The search is not trimmed. An empty search returns every snippet. The result keeps saved order.

`Add` fails with `Enter a title.` when the title is blank. It fails with `The title 'Work' already exists.` when another snippet already uses that ordinal title. The quotes contain the title as typed. A title that itself contains a single quote is not escaped. Otherwise it appends the snippet. Language and body may be empty.

`Replace` fails with `Enter a title.` when the new title is blank. It fails with `That snippet is gone.` when no snippet has the original ordinal title. It fails with `The title 'Work' already exists.` when another snippet already uses the new title. Otherwise it replaces that snippet and keeps its place in the list. Replacing a snippet with the same title, language, and body is a success.

`Remove` fails with `That snippet is gone.` when no snippet has that ordinal title. Otherwise it drops that snippet and leaves the others in order.

`Add`, `Replace`, and `Remove` return a new list and leave the previous list unchanged.

`SettingsDocument` gains `CodeSnippets`, a `List<CodeSnippet>` that defaults to empty. The JSON name is `codeSnippets`. Each item uses `title`, `language`, and `body`. A null list loads as empty. A null entry is dropped. A null title, language, or body loads as `""`. `FromJson` does not apply the catalog blank-title or duplicate rules; the catalog constructor does that when the tool starts.

`Toolkit.App` adds `CodeSnippetsToolModule`, `CodeSnippetsViewModel`, and `CodeSnippetsView` in `Toolkit.App.Tools.CodeSnippets`. The module id is `code-snippets` and the title is `Code Snippets`. The view has Search, Copy, a list of titles, and an editor with the title, the language, a multi-line body, Add, Save, and Delete. Enter in the search box does not copy. Enter in the title or the language does not add or save. Enter in the body inserts a newline.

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

## Data flow

Opening the tool loads the saved snippets. The search box and the editor are empty. Nothing is selected, and the clipboard is not used. A successful open leaves the status line empty. The list shows the titles in saved order and does not show the language or the body.

Search filters as the user types. Changing the search does not save. The visible list shows the matching titles in saved order. If the selected title is still visible, it stays selected. If the selected title is filtered out, the list selection is cleared. The editor and the remembered original title stay. Search leaves the status unchanged.

Selecting a title fills the editor with that snippet's title, language, and body, and remembers that title as the original. It does not save.

Typing in the title, the language, or the body does not write and does not change which snippet is selected.

Copy uses the remembered original title, not the text currently in the editor. Copy with nothing remembered sets `Select a snippet.` Copy with a remembered title writes that snippet's saved body through `System.Windows.Clipboard.SetText`, including an empty body. A successful write sets `Copied.` Copy does not save. If the clipboard cannot be written, the status is that exception's message.

Add uses the editor fields. It does not remove the selected snippet. A successful add appends the snippet, saves the list, refreshes the list from the current search, and clears the editor, the list selection, and the remembered title.

Save uses the remembered original title. Save with nothing remembered sets `Select a snippet.` It replaces that snippet with the editor fields and keeps its place. A successful save refreshes the list from the current search and clears the editor, the list selection, and the remembered title.

Delete uses the remembered original title, not the text currently in the title box. Delete with nothing remembered sets `Select a snippet.` and does not ask. Otherwise the view asks `Delete this snippet?` with the title `Code Snippets`. No leaves the list, the editor, and the status unchanged. Yes removes that snippet, saves, refreshes the list from the current search, and clears the editor, the list selection, and the remembered title.

A catalog failure leaves the list and the saved snippets unchanged. A catalog success that cannot be written to disk still shows the new list, and the status is `Settings could not be saved.`

## Error handling

Expected catalog failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes is shown as that exception's message.

| Condition | Status |
| --- | --- |
| Title is empty or only spaces | `Enter a title.` |
| Title matches another snippet | `The title 'Work' already exists.` The quotes contain the title as typed. |
| Copy, Save, or Delete with nothing remembered | `Select a snippet.` Delete does not ask. |
| The original title is no longer in the list | `That snippet is gone.` |
| Add succeeds | `Added.` |
| Save succeeds | `Saved.` |
| Delete succeeds | `Deleted.` |
| Copy succeeds | `Copied.` |
| Success that cannot be saved | `Settings could not be saved.` |

When a catalog change is applied in memory and `Save` returns false, the status becomes `Settings could not be saved.` The list on screen already shows the change.

## Testing

`tests/Toolkit.Core.Tests/CodeSnippetCatalogTests.cs` covers the catalog. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers the code snippet list. There is no app test project. The view model is not unit tested. Tests never write the clipboard.

- `Work` with language `C#` and body `hello` is found as those three values.
- A body of two lines is returned with the newline.
- `work` does not match `Work`.
- `Work ` does not match `Work`.
- `Work` and `work` can both be stored.
- Adding `""` or `"   "` fails with `Enter a title.` The list is unchanged.
- Replacing `Work` with a blank title fails with `Enter a title.` The list is unchanged.
- A title that is one tab can be stored.
- An empty language and an empty body can be stored.
- A language of one space is stored as that space.
- Adding `Work` twice fails with `The title 'Work' already exists.` The list still has one snippet.
- Adding `it's` twice fails the second time with `The title 'it's' already exists.`
- Adding `a` and then `b` keeps that order.
- Replacing `a` with `c` keeps that snippet in its original place.
- Replacing `a` with `b`, when `b` already exists, fails and leaves the list unchanged.
- Replacing a title that is not in the list fails with `That snippet is gone.`
- Removing `a` from `a`, `b` leaves `b`.
- Removing a title that is not in the list fails with `That snippet is gone.`
- If the loaded list already contains two snippets titled `Work`, `Find` returns the earlier snippet, and the constructor keeps one.
- Search `"tool"` keeps a title `Toolkit`, a language `MyToolkitHost`, and a body `notepad Toolkit`, and drops a snippet that matches none of those. Search `""` keeps every snippet. Search `" tool"` does not match `Toolkit`.
- The code snippet list round-trips. A null list loads as empty. A null title, language, or body loads as `""`. A null entry is dropped.

The view is checked by hand. Add title `Work`, language `C#`, and a two-line body. The list shows `Work` and the status is `Added.` Search `C#` and confirm `Work` stays. Select `Work` and Copy. The status is `Copied.` Change the body and Save. The status is `Saved.` Add `Work` again. The status is `The title 'Work' already exists.` and the list still has one title. Close, launch again, and Code Snippets is selected with `Work` in the list. The editor is empty. Select `Work`, choose Delete, and decline. The snippet stays. Delete again and confirm. The list is empty and the status is `Deleted.` Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
