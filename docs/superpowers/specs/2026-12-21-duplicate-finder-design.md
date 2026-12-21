# Duplicate finder

Date: 2026-12-21
Status: Draft

## Purpose

Add one tool that finds duplicate files under several folders and can copy, move, delete, or merge them.

This is F024 from the backlog. The first version compares file contents. It does not use a byte-by-byte compare after the hash.

## Decisions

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

## Scope

In:

- Sidebar entry `duplicates` / Duplicate Finder, after Code Snippets.
- A folder list, Add, Remove, Scan, and a list of duplicate groups.
- Copy, Move, Delete, and Merge, each after a confirm.
- Remembering the folder list in `toolkit-settings.json`.
- A background scan that skips unreadable files and folders.

Out:

- A byte-by-byte compare after a matching hash.
- Following junctions or symbolic links.
- Replacing duplicates with hard links.
- Overwriting a destination file.
- Remembering the last copy or move destination.
- A progress bar, a cancel button, or a pause.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record DuplicateFile(string Path, string Name, long Size, string Hash);

public sealed record DuplicateGroup(IReadOnlyList<DuplicateFile> Files);

public static class DuplicateFinder
{
    public static IReadOnlyList<DuplicateGroup> Group(IReadOnlyList<DuplicateFile> files);
}
```

`Group` copies the input. A null list loads as no files. A null entry is dropped. A null path, name, or hash loads as `""`. A file whose size is less than 0 is dropped. A file with a blank path is dropped.

Non-empty files with the same size and the same ordinal hash form one group. Empty files with the same `OrdinalIgnoreCase` name form one group. An empty file never joins a non-empty group. A group with one file is dropped.

Groups are ordered by size, largest first. When two sizes are equal, the first path in each group decides, using ordinal order. Files inside a group are ordered by path, using ordinal order.

`SettingsDocument` gains `DuplicateFolders`, a `List<string>` that defaults to empty. The JSON name is `duplicateFolders`. A null list loads as empty. A null entry is dropped. A blank path is dropped. `FromJson` does not apply the duplicate-folder rule; the view does that when the user adds a folder.

`Toolkit.App` adds `WindowsDuplicateScan`:

```csharp
public sealed class WindowsDuplicateScan
{
    public DuplicateScanResult Scan(IReadOnlyList<string> folders);
    public void Copy(string source, string destinationFolder);
    public void Move(string source, string destinationFolder);
    public void Delete(string path);
}
```

`Scan` walks each chosen folder and every subfolder. It skips a reparse point. It includes hidden files. It returns the file records and the skip count. A file or nested folder that cannot be read increases the skip count by one and does not stop the scan. A chosen folder that cannot be listed is reported as unreadable and does not stop the other chosen folders.

The hash of a non-empty file is SHA-256 of its bytes, written as lowercase hex. An empty file is returned with hash `""` and is not opened for hashing. A non-empty file whose hash cannot be read is skipped and is not returned with an empty hash.

`Copy` and `Move` place the file in the destination folder under the same file name. If that name already exists in the destination folder, the action fails and the source is unchanged. `Move` does not copy and then delete when the destination already has that name.

`Delete` deletes that one path.

`Toolkit.App` also adds `DuplicateFinderToolModule`, `DuplicateFinderViewModel`, and `DuplicateFinderView` in `Toolkit.App.Tools.Duplicates`. The module id is `duplicates` and the title is `Duplicate Finder`. The view has the folder list, Add, Remove, Scan, the group list, and Copy, Move, Delete, and Merge. Enter in the folder list does not scan.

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

## Data flow

Opening the tool loads the saved folder list. The group list is empty. Nothing is selected. A successful open leaves the status line empty.

Add opens a folder browse dialog. Cancel leaves the list unchanged. A blank path sets `Add a folder.` A path already in the list sets `That folder is already in the list.` Otherwise the folder is appended, saved, and shown. The status is empty after a successful add.

Remove drops the selected folder, saves, and leaves the group list unchanged. Remove with no folder selected sets `Select a folder.`

Scan with no folders sets `Add a folder.` Otherwise the scan runs in the background. While it runs, the status is `Scanning.` A second Scan is ignored until the first one finishes. When it finishes, the group list shows the groups. Nothing is selected.

A scan that finds groups sets `Found 3 groups.` The number is the group count. The word stays `groups` when the count is 1. A scan that finds none sets `No duplicates.` When the skip count is greater than 0, the status adds ` Skipped 2.` after that sentence. The number is the skip count. When a chosen folder could not be read, the status starts with `That folder could not be read.` and then adds the found or none sentence and the skip sentence when those apply.

Selecting a file remembers that path. Selecting a group header does not select a file.

Delete with nothing selected sets `Select a file.` and does not ask. Otherwise the view asks `Delete this file?` with the title `Duplicate Finder`. No leaves the list, the selection, and the status unchanged. Yes deletes that file, removes it from the results, drops a group that then has fewer than two files, and sets `Deleted.`

Merge with nothing selected sets `Select a file.` and does not ask. Merge when the selected file's group has no other file sets `Nothing else to merge.` and does not ask. Otherwise the view asks `Merge this group?` Yes keeps the selected file and deletes the other files in that group. Files already deleted stay deleted if a later delete fails. A successful merge drops the group and sets `Merged.`

Copy and Move with nothing selected set `Select a file.` and do not ask. Otherwise the view asks `Copy this file?` or `Move this file?` Yes opens a folder browse dialog. Cancel leaves the list unchanged. A destination that already has that file name sets `A file with that name already exists.` A successful copy sets `Copied.` and leaves the source in the results. A successful move sets `Moved.` and replaces the source path in the results with the destination path. A group that then has fewer than two files is dropped.

A folder-list change that cannot be saved still shows the new list, and the status is `Settings could not be saved.`

## Error handling

Expected failures set the status and do not throw. The window stays open. An exception that still escapes is shown as that exception's message.

| Condition | Status |
| --- | --- |
| Scan or Add with no usable folder | `Add a folder.` |
| Add of a folder already in the list | `That folder is already in the list.` |
| Remove with no folder selected | `Select a folder.` |
| Copy, Move, Delete, or Merge with nothing selected | `Select a file.` The action does not ask. |
| Merge when the group has only the selected file | `Nothing else to merge.` Merge does not ask. |
| Destination already has that file name | `A file with that name already exists.` |
| Scan finds groups | `Found 3 groups.` |
| Scan finds none | `No duplicates.` |
| Scan skipped unreadable items | The status adds ` Skipped 2.` |
| A chosen folder could not be read | The status starts with `That folder could not be read.` |
| Scan is running | `Scanning.` |
| Delete succeeds | `Deleted.` |
| Merge succeeds | `Merged.` |
| Copy succeeds | `Copied.` |
| Move succeeds | `Moved.` |
| Folder list cannot be saved | `Settings could not be saved.` |

The confirm questions are `Delete this file?`, `Merge this group?`, `Copy this file?`, and `Move this file?` The title is `Duplicate Finder`. No leaves the list, the selection, and the status unchanged.

## Testing

`tests/Toolkit.Core.Tests/DuplicateFinderTests.cs` covers grouping. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers the folder list. There is no app test project. The view model and `WindowsDuplicateScan` are not unit tested. Tests never create a file.

- Two non-empty files with the same size and the same hash form one group, even when the names differ.
- Two non-empty files with the same size and different hashes do not form a group.
- Two non-empty files with the same hash and different sizes do not form a group.
- A single file is not a group.
- Two empty files named `notes.txt` form one group.
- Empty files named `notes.txt` and `Notes.TXT` form one group.
- Empty files named `notes.txt` and `other.txt` do not form a group.
- An empty file and a non-empty file do not form a group.
- A null list returns no groups. A null entry is dropped. A blank path is dropped. A negative size is dropped.
- Groups are ordered by size, largest first. Files in a group are ordered by path.
- The folder list round-trips. A null list loads as empty. A null entry is dropped. A blank path is dropped.

The view is checked by hand. Create two folders that each contain `same.txt` with the same contents, and one unique file. Add both folders and Scan. The status is `Found 1 groups.` The group shows both `same.txt` paths. Select one `same.txt`, choose Delete, and decline. Both files stay. Delete again and confirm. The status is `Deleted.` and the group is gone. Scan again after restoring the second copy. Select one `same.txt` and Merge. Confirm. The status is `Merged.` and the other copy is gone. Scan again after restoring the second copy. Select one `same.txt` and Copy to a third folder. Confirm. The status is `Copied.` and both original files stay. Move the copied file to another folder. Confirm. The status is `Moved.` Close, launch again, and Duplicate Finder is selected with the two folders in the list. The group list is empty. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
