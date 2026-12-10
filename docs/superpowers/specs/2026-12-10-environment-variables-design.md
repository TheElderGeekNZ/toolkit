# Environment variables

Date: 2026-12-10
Status: Draft

## Purpose

Add one tool for editing the current user's environment variables and for inspecting the environment block this run of Toolkit inherited. Changes are saved for programs started afterward. The process list stays a snapshot from startup.

This is F009 from the backlog. The first version edits the current user's variables and shows the process variables as read-only.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns loading, saving, deleting, sorting, and filtering. `Toolkit.App` owns the view.
- Process reads call `Environment.GetEnvironmentVariables(EnvironmentVariableTarget.Process)` in `WindowsEnvironmentStore` and skip values that are not strings. That is the only `Environment.GetEnvironmentVariables` call. The store does not call `Environment.SetEnvironmentVariable`.
- User reads and writes go through `HKCU\Environment`. An internal helper takes the open `RegistryKey`. `WindowsEnvironmentStore` opens `HKCU\Environment`, calls the helper, and then broadcasts. Each user value is read with `RegistryValueOptions.DoNotExpandEnvironmentNames`, so a `REG_EXPAND_SZ` value comes back unexpanded. Values that are not strings are skipped.
- A new user name is written as `RegistryValueKind.String` (`REG_SZ`). An existing user name is written back with its current `RegistryValueKind`, so `REG_EXPAND_SZ` stays `REG_EXPAND_SZ`. The write and the delete use the stored spelling when the name matches under `StringComparison.OrdinalIgnoreCase`.
- A user name of 255 characters or more throws `ArgumentException` before any registry write. A null name, an empty name, and a name containing `=` are rejected before any registry write. Deleting a user name removes that registry value. Deleting a missing name is a successful no-op.
- After a successful user write or delete, `WindowsEnvironmentStore` broadcasts `WM_SETTINGCHANGE` with `lParam` `"Environment"`, using `SendMessageTimeout` to `HWND_BROADCAST`, `SMTO_ABORTIFHUNG`, and a 1000 ms timeout.
- Service tests use a fake store. Registry tests use a temporary key at `HKCU\Software\ToolkitEnvTests\{guid}` and delete that tree in a `finally` block. They do not open `HKCU\Environment` and never change the real user environment.
- User and process variables are two lists. The same name can appear in both. An edit touches only the user list.
- A name match ignores case with `StringComparer.OrdinalIgnoreCase`. The stored spelling stays. This version does not change the spelling of an existing name.
- The value is stored exactly as typed. It is not trimmed.
- There is no new package. The assembly version stays `0.1.0`.
- No new settings are stored. The existing last-tool id is enough.

## Scope

In:

- Sidebar entry `environment` / Environment Variables, after Regex Tester.
- A filter box that narrows both lists.
- The user list, with Add, Save, Delete, and Refresh.
- Name and value boxes for the user variable being edited.
- The process list, read-only.
- A confirmation before Delete.

Out:

- Editing machine variables.
- Writing the process environment.
- Changing the stored spelling of an existing name.
- A discard prompt when Add clears the boxes.
- Persisting the filter or the selected variable.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public interface IEnvironmentStore
{
    IReadOnlyDictionary<string, string> Read(EnvironmentVariableTarget target);
    void SetUser(string name, string? value);
}

public sealed record EnvVariable(string Name, string Value);

public sealed record EnvSnapshot(IReadOnlyList<EnvVariable> User, IReadOnlyList<EnvVariable> Process);

public sealed class EnvironmentService
{
    public EnvironmentService(IEnvironmentStore store);
    public CoreResult<EnvSnapshot> Load();
    public CoreResult<EnvSnapshot> SaveUser(string name, string value, string? previousName);
    public CoreResult<EnvSnapshot> DeleteUser(string name);
    public static IReadOnlyList<EnvVariable> Filter(IReadOnlyList<EnvVariable> variables, string query);
}
```

`Read` returns a copy. A value that is not a string is skipped. `SetUser(name, null)` deletes that user variable, and a missing name does not throw. `WindowsEnvironmentStore.Read(EnvironmentVariableTarget.Process)` uses `Environment.GetEnvironmentVariables(EnvironmentVariableTarget.Process)`. User reads and writes use `HKCU\Environment` without expanding environment names, and an existing value keeps its registry type.

`Load` reads `EnvironmentVariableTarget.User` and `EnvironmentVariableTarget.Process`. Each list is sorted by name with `StringComparer.OrdinalIgnoreCase`. The stored spelling and the value are unchanged. The process target is the environment block this process inherited. It includes machine and user values as they were when Toolkit started. Saving a user variable does not add it to the process list until Toolkit is started again.

`SaveUser` trims the name and does not trim the value. It writes only the user target. When `previousName` is set and differs from the new name ignoring case, the old user variable is deleted only after the new name has been saved. When the names match ignoring case, the service writes the value under the stored name and does not delete. A missing `previousName` creates or updates without a delete.

`DeleteUser` removes one user variable. Deleting a name that is already absent still returns the current snapshot.

`Filter` is pure. An empty query returns those variables in the same order. Any other query keeps rows whose name or value contains the query, using `StringComparison.OrdinalIgnoreCase`. A query of spaces is not empty.

`Toolkit.App` adds `EnvironmentToolModule`, `EnvironmentViewModel`, and `EnvironmentView`. The module id is `environment` and the title is `Environment Variables`. The view shows the filter, the user list, the name box, the value box, Add, Save, Delete, Refresh, the process list, and the existing one-line status area. Add, Save, Delete, and Refresh act only on the user list.

Sidebar order:

| Order | Title | Id |
| --- | --- | --- |
| 1 | Hash & Encoding | `hash-encoding` |
| 2 | Formatter | `formatter` |
| 3 | Subnet Calculator | `subnet` |
| 4 | Timestamp Converter | `timestamp` |
| 5 | Regex Tester | `regex` |
| 6 | Environment Variables | `environment` |

## Data flow

Opening the tool calls `Load`. A successful load leaves the status line empty. The filter is empty, so both full lists show.

The filter hides rows in both lists. It does not read from Windows, and it does not change the name box, the value box, or the remembered name.

Selecting a user row copies that row's name and value into the boxes and remembers that stored name. Selecting a process row does not change the boxes or the remembered name.

Add clears the selection, both boxes, and the remembered name. The next Save creates a user variable. Add does not ask to discard typed text.

Save sends the trimmed name, the value as typed, and the remembered name. On success the lists are replaced with the returned snapshot, the status is `Saved.`, and the user row for the stored name is selected. The boxes show the stored name and the saved value. The remembered name becomes that stored name.

Delete sends the remembered name, not the text currently in the name box. The view asks first. On success the lists reload, the selection and both boxes clear, the remembered name clears, and the status is `Deleted.`

Refresh calls `Load` and replaces both lists. It leaves the boxes and the remembered name as they are. When the remembered name is still in the user list, that row is selected again without copying it back into the boxes. A successful Refresh clears the status line. A failed Refresh follows the failed-load rule for the lists and the status, and still leaves the boxes and the remembered name unchanged.

A failed load clears both lists and shows the error. A failed save or delete leaves the boxes as they are. A failed delete does not reload. After a failed save, including a validation failure, the view model loads again. When that load succeeds, the lists show the store, including a new name that was written before a later delete failed. The status stays the save error. When the reload fails, the status is the reload error.

Enter in the name box or the value box runs Save.

## Error handling

Expected failures return a `CoreResult` and do not throw. The service catches an exception from the store and returns `ex.Message`. The window stays open.

| Condition | Status |
| --- | --- |
| Blank name, or a name that is only spaces | `Enter a name.` |
| Name containing `=` | `A variable name cannot contain '='.` |
| Blank value on Save | `Enter a value.` |
| Delete with no remembered name | `Select a variable.` |
| Successful Save | `Saved.` |
| Successful Delete | `Deleted.` |
| User name of 255 characters or more | `Environment variable name or value is too long. (Parameter 'name')` |
| Store exception | The exception message |

`Select a variable.` is decided in the view model and does not call the store. `DeleteUser` of a blank name returns `Enter a name.` and does not call the store.

Saving a name that already exists, ignoring case, updates that variable. There is no overwrite prompt.

Delete uses the remembered name in the question `Delete {name}?`. The view asks with Yes and No. No leaves the lists, boxes, remembered name, and status unchanged, and does not call the store.

When a rename saves the new name and deleting the old name throws, the result is that exception's message. The store still contains both names. The following load shows both. When the save itself throws, the old name stays and the new name is not added.

## Testing

`tests/Toolkit.Core.Tests/EnvironmentServiceTests.cs` covers `EnvironmentService` through a fake `IEnvironmentStore`. `tests/Toolkit.Core.Tests/UserEnvironmentRegistryTests.cs` covers the user registry helper on a temporary key under `HKCU\Software\ToolkitEnvTests`. There is no app test project. Those registry tests do not open `HKCU\Environment`.

- An `ExpandString` value `%SystemRoot%\system32` reads back as that same string.
- Writing a new value for that existing name keeps `RegistryValueKind.ExpandString` and the stored spelling.
- A new name is `RegistryValueKind.String`.
- Deleting a name removes it. Deleting a missing name does not throw.
- A name of 255 `A` characters throws `ArgumentException` and leaves the test key unchanged.

- A user store `{ "B" = "2", "a" = "1" }` and a process store `{ "PATH" = "C:\\Windows", "A" = "from-process" }` loads as user `a` then `B`, and process `A` then `PATH`.
- A user `PATH` and a process `PATH` both stay in their own lists.
- `SaveUser("FOO", "bar", null)` writes `FOO` and deletes nothing.
- An existing user key `Path` with value `old`, then `SaveUser("PATH", "new", "Path")`, keeps the key `Path`, sets the value `new`, and deletes nothing.
- An existing user key `OLD`, then `SaveUser("NEW", "2", "OLD")`, writes `NEW` and then removes `OLD`.
- `SaveUser("KEEP", " bar ", null)` stores the value ` bar ` with both spaces.
- `""`, `"   "`, and a name containing `=` fail with the messages in the table above and leave the store unchanged.
- A blank value fails with `Enter a value.` and leaves the store unchanged.
- A store `ArgumentException` on set comes back as that exception's message, and the store is unchanged.
- A rename that writes `NEW` and then throws on deleting `OLD` fails with that exception's message, and the store contains both names.
- `DeleteUser` removes the named user variable.
- `DeleteUser` of a missing name returns the snapshot and does not throw.
- `DeleteUser("")` fails with `Enter a name.` and does not call the store.
- `Filter` of `""` returns those variables in the same order. `Filter` of `oo` on `FOO=bar` and `A=book` keeps both rows. `Filter` of `BAR` on `FOO=bar` keeps that row. `Filter` of `zz` on `FOO=bar` returns no rows.

The view is checked by hand with the new name `TOOLKIT_ENV_TEST`:

- Save it and see it in the user list only. The process list does not gain it. The status is `Saved.`
- Delete asks `Delete TOOLKIT_ENV_TEST?`. No leaves the row in place.
- Yes removes it, clears the boxes, and the status is `Deleted.`

## Done when

- `dotnet test` passes.
- The manual view check above passes.
