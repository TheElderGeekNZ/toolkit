# Disk analyzer

Date: 2026-12-16
Status: Draft

## Purpose

Add one tool that shows what is using space in one folder.

This is F008 from the backlog. The first version lists the folders and files directly inside the chosen folder. A folder's size is everything under it. Nothing is deleted.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the size rules. `Toolkit.App` owns the view and the disk access.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass an in-memory listing. They never create a file, and they never call `WindowsFolderListing`.
- `WindowsFolderListing` is the only type that reads a directory. It includes hidden files and hidden directories.
- A folder path is blank when its length is 0, or when every character is a space (`U+0020`). A tab is not a space. The path is not trimmed.
- The rows are the direct children of the chosen folder. A nested file adds to its folder's size and does not get its own row.
- A file's size is its length in bytes. A normal folder's size is the sum of everything under it. A link's size is the length reported for that link, and the link is not opened.
- `WindowsFolderListing` reports length 0 for a directory and for a link. It does not read a link's target, so a link's size is 0.
- A link is a reparse point. Junctions and symbolic links are links. A directory link is shown as `Link`, not `Folder`.
- An unreadable folder under the chosen folder counts as one skip and adds nothing for the part that could not be read. The scan continues.
- If the chosen folder itself cannot be read, the scan fails.
- Rows are ordered by size, largest first. When two sizes are equal, the names are ordered ignoring case. When that comparison ties, the ordinal name order decides.
- The scan runs on the UI thread. A large folder can freeze the window. This slice does not move the scan off the UI thread.
- Nothing in this tool deletes, moves, or renames a file.

## Scope

In:

- Sidebar entry `disk` / Disk Analyzer, after Quick Notes.
- One folder, Browse, Scan, and a list of name, kind, and size.
- Remembering the last folder.

Out:

- Deleting, moving, or renaming files.
- A whole-drive scan that starts without a chosen folder.
- A flat list of every nested file.
- Opening junctions or symbolic links.
- A progress bar or a background scan.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record FolderChild(string Name, bool IsDirectory, bool IsLink, long Length);

public interface IFolderListing
{
    CoreResult<IReadOnlyList<FolderChild>> List(string directory);
}

public sealed record UsageRow(string Name, string Kind, long Size);

public sealed record UsageReport(IReadOnlyList<UsageRow> Rows, int Skipped);

public static class FolderUsage
{
    public static CoreResult<UsageReport> Summarize(IFolderListing listing, string folder);
}
```

`List` returns the immediate children of that one directory. Each name is the child's name, not a full path. `Length` is zero or greater. `FolderUsage` builds a child directory path with `Path.Combine(directory, child.Name)`.

`Kind` is `Folder`, `File`, or `Link`. `IsLink` selects `Link` even when `IsDirectory` is true. A directory that is not a link is `Folder`. Anything else is `File`.

`Summarize` calls `List` for the chosen folder and for each normal directory under it. It does not call `List` for a file or a link. A failed `List` under the chosen folder increases `Skipped` by one. The failed folder still occupies its row when it is a direct child, and its missing contents add 0. A failed `List` of the chosen folder fails the scan. The listing's own error text is not shown.

Sizes are added with checked arithmetic. If a sum overflows `long`, the scan fails.

`SettingsDocument` gains `LastDiskFolder`. It defaults to `""`. The JSON name is `lastDiskFolder`. A null loads as `""`.

`Toolkit.App` adds `WindowsFolderListing`:

```csharp
public sealed class WindowsFolderListing : IFolderListing
{
    public CoreResult<IReadOnlyList<FolderChild>> List(string directory);
}
```

`List` includes hidden files and hidden directories. It sets `IsLink` when the entry has `FileAttributes.ReparsePoint`. It sets `Length` from the file length for a normal file, and 0 for a directory or a link. `UnauthorizedAccessException`, `IOException`, and `SecurityException` become a failed `CoreResult`. They do not escape `List`.

`Toolkit.App` also adds `DiskAnalyzerToolModule`, `DiskAnalyzerViewModel`, and `DiskAnalyzerView`. The module id is `disk` and the title is `Disk Analyzer`. The view has the folder, a Browse button, Scan, the result list, and the status line. The list shows the name, the kind, and the size. The size is the decimal digits of the byte count, with no thousands separator and no unit suffix. Enter in the folder box runs Scan.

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

## Data flow

Opening the tool restores the saved folder. The list is empty, nothing is read from disk, and the status line is empty.

Browse sets the folder and clears the list and the status. It does this even when the chosen folder is the same path. It does not scan and it does not save. Canceling Browse leaves the path, the list, and the status unchanged.

Changing the folder text clears the list and the status only when the text changes.

Scan runs `FolderUsage.Summarize` through `WindowsFolderListing`. A successful scan shows the rows, sets the status from `Skipped`, saves `LastDiskFolder`, and leaves the rows on screen. A failed scan clears the list, shows the error, and does not change the saved folder.

A successful scan that cannot be written still shows the rows. The status becomes `Settings could not be saved.`

## Error handling

Expected scan failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes the scan is shown as that exception's message through the command error path.

| Condition | Result |
| --- | --- |
| Folder is empty or only spaces | `Choose a folder.` `List` is not called. |
| The chosen folder cannot be read | `That folder could not be read.` |
| A folder under it cannot be read | The scan succeeds. `Skipped` increases by one. |
| The sizes overflow | `That folder is too large.` |
| Scan succeeds and nothing was skipped | `Skipped 0 folders.` |
| Scan succeeds and one folder was skipped | `Skipped 1 folder.` |
| Scan succeeds and N folders were skipped | `Skipped N folders.` N is the decimal count with no thousands separator. |
| Success that cannot be saved | `Settings could not be saved.` |

A failed scan leaves the list empty. A skip does not empty the list.

## Testing

`tests/Toolkit.Core.Tests/FolderUsageTests.cs` covers `FolderUsage`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `LastDiskFolder`. There is no app test project. The view model is not unit tested. Tests never call `WindowsFolderListing`.

The in-memory listing records each directory it was asked to list.

- A file of length 5 produces one `File` row of size 5.
- A folder containing a file of length 3 produces one `Folder` row of size 3. The nested file is not a row.
- A link whose reported length is 4 produces one `Link` row of size 4. `List` is not called for that link.
- A directory link is `Link`, not `Folder`, and it is not opened.
- An unreadable folder under the chosen folder leaves that folder as a row of size 0 and sets `Skipped` to 1. A file beside it is still listed.
- An unreadable nested folder increases `Skipped` and still adds the readable part of its parent.
- An unreadable chosen folder fails with `That folder could not be read.`
- `""` and `"   "` fail with `Choose a folder.` `List` is not called.
- A path of one tab is not blank. It is passed to `List`.
- Two files of size 1 named `b` and `a` come out `a` then `b`.
- Two files of size 1 named `A` and `a` come out `A` then `a`.
- An empty folder succeeds with no rows and `Skipped` 0.
- A normal folder whose children have lengths that sum past `long.MaxValue` fails the scan with `That folder is too large.` The direct file rows are not added to each other.
- `LastDiskFolder` round-trips. A null loads as `""`.

The view is checked by hand. Select Disk Analyzer. Create a temporary folder that contains `note.txt` with the five bytes `hello`, and a subfolder `pics` that contains `a.txt` with the three bytes `abc`. Scan that folder. The list shows `note.txt`, `File`, `5`, then `pics`, `Folder`, `3`. The status is `Skipped 0 folders.` Do not delete either file with the tool. Delete the temporary folder when the check is finished. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
