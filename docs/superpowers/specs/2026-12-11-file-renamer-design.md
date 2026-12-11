# File renamer

Date: 2026-12-11
Status: Draft

## Purpose

Add one tool that previews a new name for every file in one folder, then renames those files only after the user confirms.

This is F002 from the backlog. The first version is a prefix, a suffix, and a starting number.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the rename plan. `Toolkit.App` owns the view and the folder access.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass file names in memory. They never create, read, or rename a file.
- `WindowsFolderRename` is the only type that lists a folder or renames a file. Tests do not call it.
- The prefix and suffix are inserted as typed. They are not trimmed.
- A blank starting number, or a number that is only spaces, adds no number. Any other number is digits only. The width is the number of digits typed, so `01` is followed by `02`. When the next value needs another digit, it grows, so `99` is followed by `100`.
- The extension is the text after the last dot, including the dot. A name that starts with a dot and has no other dot, such as `.gitignore`, has no extension.
- The new name is the prefix, then the number, then the original name without its extension, then the suffix, then the extension. When a number is present, a hyphen is inserted between the number and the original name. A blank number adds no hyphen. `holiday.jpg` with prefix `trip-`, no suffix, and number `01` becomes `trip-01-holiday.jpg`.
- Files are ordered by name, ignoring case. When that comparison ties, the ordinal name order decides.
- Regex and subfolders stay out.

## Scope

In:

- Sidebar entry `rename` / File Renamer, after DNS Lookup.
- One folder, a prefix, a suffix, a starting number, Preview, and Rename.
- A preview of the current name and the new name for every file in that folder.
- Remembering the last folder, prefix, suffix, and starting number.

Out:

- Regex.
- Subfolders.
- Renaming directories.
- A template language.
- Find and replace.
- Saving the preview.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record RenameRow(string Current, string Proposed);

public static class FileRenamePlan
{
    public static CoreResult<IReadOnlyList<RenameRow>> Preview(
        IReadOnlyList<string> fileNames,
        string prefix,
        string suffix,
        string number,
        IReadOnlyList<string> occupiedNames);
}
```

`occupiedNames` are entries in the folder that are not being renamed, such as directories. The plan compares a new name with those names without regard to case.

`SettingsDocument` gains `LastRenameFolder`, `LastRenamePrefix`, `LastRenameSuffix`, and `LastRenameNumber`. Each defaults to `""`. The JSON names are `lastRenameFolder`, `lastRenamePrefix`, `lastRenameSuffix`, and `lastRenameNumber`. A null loads as `""`.

`Toolkit.App` adds `WindowsFolderRename`:

```csharp
public sealed class WindowsFolderRename
{
    public IReadOnlyList<string> ListFiles(string folder);
    public IReadOnlyList<string> ListOccupied(string folder);
    public void Apply(string folder, IReadOnlyList<RenameRow> rows);
}
```

`ListFiles` returns the files in that one folder, including hidden files, and skips directories. `ListOccupied` returns the other entry names in that folder. `Apply` renames the rows whose current and proposed names differ. A proposed name that is the current name of another row in the same set is reached through a temporary name in that folder. The temporary name is not a current name, a proposed name, or an occupied name. `Apply` does not leave that temporary name behind when it returns normally.

`Toolkit.App` also adds `FileRenamerToolModule`, `FileRenamerViewModel`, and `FileRenamerView`. The module id is `rename` and the title is `File Renamer`. The view has the folder, a Browse button, the prefix, the suffix, the starting number, Preview, the name list, and Rename. Enter in the folder, prefix, suffix, or number box runs Preview.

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

## Data flow

Opening the tool restores the four saved fields. The list is empty, there is no preview, and nothing is read from disk. A successful open leaves the status line empty.

Browse sets the folder and clears the preview. It does not read the folder and it does not save.

Editing the folder, prefix, suffix, or number clears the preview. The list becomes empty.

Preview trims the folder path. A successful preview replaces the list, remembers that this list is the current preview, and saves the trimmed folder and the prefix, suffix, and number as typed. The list includes a row whose name is unchanged. A failed preview leaves the list and the saved fields unchanged.

Rename uses the current preview. It does not build a new plan. The view asks `Rename 1 file?` when one name would change, and `Rename N files?` when more than one would change. No leaves the list and the status unchanged. Yes calls `Apply` only when a fresh listing has exactly the same file names as the preview, including case, and no proposed name matches an occupied name. Otherwise nothing is renamed.

When every proposed name equals its current name, Rename does not ask and does not touch the disk. A preview of no files does not ask and does not touch the disk.

## Error handling

Expected failures return a `CoreResult` and do not throw. A folder listing that fails is caught and shown as a status. The window stays open.

A new name is invalid when it is empty, `.`, or `..`; when it ends with a space or a dot; when it contains a character from 0 through 31 or `\ / : * ? " < > |`; or when the name before its extension is a reserved device name. The reserved names are `CON`, `PRN`, `AUX`, `NUL`, `COM1` through `COM9`, and `LPT1` through `LPT9`, ignoring case. `CON.txt` is invalid. `file.CON` is valid.

Two proposed names that match ignoring case fail the whole preview. The message quotes the proposed name from the earlier row. A proposed name that matches an occupied name ignoring case also fails the whole preview. A file whose proposed name equals its own current name is unchanged, not a collision with itself.

A starting number that is not blank and contains a non-digit, or that does not fit in a 32-bit integer, fails the preview. Adding one past `int.MaxValue` fails the same way.

| Condition | Status |
| --- | --- |
| Blank folder, or a folder that is only spaces | `Choose a folder.` |
| The folder cannot be read | `The folder could not be read.` |
| Starting number is not blank and is not a usable integer | `Enter a starting number.` |
| Invalid new name | `The name 'CON.txt' is not valid.` The quotes contain the proposed name. |
| Two files would share a new name | `Two files would have the name 'pre-A.txt'.` The quotes contain the earlier proposed name. |
| New name matches a directory or another occupied name | `The name 'pre-a.txt' already exists.` The quotes contain the proposed name. |
| No files | `No files.` |
| One file | `1 file.` |
| More than one file | `N files.` |
| Rename with no preview | `Preview the new names first.` |
| Every name unchanged | `The names are unchanged.` |
| The folder no longer matches the preview | `The folder changed. Preview it again.` |
| Success that cannot be saved | `Settings could not be saved.` |

If `Apply` throws after the check, the status is the exception message and the preview is cleared. Already renamed files stay renamed. The tool does not try to undo them.

## Testing

`tests/Toolkit.Core.Tests/FileRenamePlanTests.cs` covers the plan. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers the four new settings. There is no app test project. `WindowsFolderRename` is not unit tested.

- `holiday.jpg`, prefix `trip-`, an empty suffix, and number `01` becomes `trip-01-holiday.jpg`.
- `b.txt` and `a.txt`, with an empty prefix and suffix and number `01`, are planned as `01-a.txt` then `02-b.txt`.
- A blank number adds no number and no hyphen: prefix `pre-` turns `a.txt` into `pre-a.txt`. A number that is only spaces does the same.
- Number `99` on `a.txt` and `b.txt`, with an empty prefix and suffix, produces `99-a.txt` and `100-b.txt`.
- Number `2147483647` on those two files fails with `Enter a starting number.`
- Prefix `x-` turns `.gitignore` into `x-.gitignore`.
- Prefix `pre-` turns `archive.tar.gz` into `pre-archive.tar.gz`.
- `A.txt` and `a.txt` with prefix `pre-` fail with `Two files would have the name 'pre-A.txt'.`
- A number `1a` fails with `Enter a starting number.`
- Prefix `?` on `a.txt` fails with `The name '?a.txt' is not valid.`
- Suffix `.` on `holiday`, which has no extension, fails with `The name 'holiday.' is not valid.`
- `CON.txt`, with an empty prefix, suffix, and number, fails with `The name 'CON.txt' is not valid.`
- File `a.txt`, prefix `pre-`, and occupied name `PRE-A.TXT` fail with `The name 'pre-a.txt' already exists.`
- The four rename settings round-trip, and a null for each loads as `""`.

The view is checked by hand. Create a temporary folder that contains two files. Preview shows the new names and the files are still the old names. Decline the question and the files stay unchanged. Confirm, and the files have the new names. Close, launch again, and the folder, prefix, suffix, and number are restored while the list is empty. Delete the temporary folder when the check is done.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
