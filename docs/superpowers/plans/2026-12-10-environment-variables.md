# Environment Variables Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that edits the current user's environment variables and shows the process environment as a read-only snapshot.

**Architecture:** `EnvironmentService` in `Toolkit.Core` reads and writes through `IEnvironmentStore` and returns a `CoreResult`. `WindowsEnvironmentStore` is the only type that calls the Windows environment APIs. `Toolkit.App` adds a sixth module. The view model owns the lists, filter, boxes, and remembered name. The view asks before Delete.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Environment`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns loading, saving, deleting, sorting, and filtering. `Toolkit.App` owns the view.
- Process reads call `Environment.GetEnvironmentVariables(EnvironmentVariableTarget.Process)` in `WindowsEnvironmentStore` and skip values that are not strings. User reads and writes go through `HKCU\Environment`, read with `RegistryValueOptions.DoNotExpandEnvironmentNames`, and an existing value keeps its registry type and stored spelling. A user name of 255 characters or more throws `ArgumentException` before any registry write. A successful user write or delete broadcasts `WM_SETTINGCHANGE` with `lParam` `"Environment"`. Tests use a fake store or a temporary registry key and never change the real user environment. They do not open `HKCU\Environment`.
- User and process variables are two lists. The same name can appear in both. An edit touches only the user list.
- A name match ignores case with `StringComparer.OrdinalIgnoreCase`. The stored spelling stays. This version does not change the spelling of an existing name.
- The value is stored exactly as typed. It is not trimmed.
- There is no new package. The assembly version stays `0.1.0`.
- No new settings are stored. The existing last-tool id is enough.
- Sidebar entry `environment` / Environment Variables, after Regex Tester.
- Blank name, or a name that is only spaces: `Enter a name.`
- Name containing `=`: `A variable name cannot contain '='.`
- Blank value on Save: `Enter a value.`
- Delete with no remembered name: `Select a variable.`
- Successful Save: `Saved.`
- Successful Delete: `Deleted.`
- A store exception uses that exception's message.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks.

## File structure

- Create: `src/Toolkit.Core/EnvironmentModels.cs` — `IEnvironmentStore`, `EnvVariable`, and `EnvSnapshot`.
- Create: `src/Toolkit.Core/WindowsEnvironmentStore.cs` — Windows reads and user writes.
- Create: `src/Toolkit.Core/EnvironmentService.cs` — load, save, delete, and filter.
- Create: `tests/Toolkit.Core.Tests/EnvironmentServiceTests.cs` — the spec cases through a fake store.
- Create: `src/Toolkit.App/Tools/Environment/EnvironmentToolModule.cs` — registers the tool.
- Create: `src/Toolkit.App/Tools/Environment/EnvironmentViewModel.cs` — lists, filter, save, delete, and refresh.
- Create: `src/Toolkit.App/Tools/Environment/EnvironmentView.xaml` — two lists, boxes, and buttons.
- Create: `src/Toolkit.App/Tools/Environment/EnvironmentView.xaml.cs` — Delete confirmation.
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register the module sixth.

---

### Task 1: Environment service

**Files:**
- Create: `src/Toolkit.Core/EnvironmentModels.cs`
- Create: `src/Toolkit.Core/WindowsEnvironmentStore.cs`
- Create: `src/Toolkit.Core/EnvironmentService.cs`
- Test: `tests/Toolkit.Core.Tests/EnvironmentServiceTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>.Success` and `CoreResult<T>.Fail`.
- Produces: `IEnvironmentStore.Read(EnvironmentVariableTarget)` and `SetUser(string, string?)`. `EnvVariable(Name, Value)`. `EnvSnapshot(User, Process)`. `EnvironmentService.Load()`, `SaveUser(string name, string value, string? previousName)`, `DeleteUser(string name)`, and static `Filter(IReadOnlyList<EnvVariable>, string)`. `WindowsEnvironmentStore` implements the store.

- [ ] **Step 1: Write the failing test**

Create `tests/Toolkit.Core.Tests/EnvironmentServiceTests.cs`:

```csharp
namespace Toolkit.Core.Tests;

public class EnvironmentServiceTests
{
    [Fact]
    public void Load_sorts_each_list_and_keeps_stored_spelling()
    {
        var store = new FakeStore();
        store.User["B"] = "2";
        store.User["a"] = "1";
        store.Process["PATH"] = @"C:\Windows";
        store.Process["A"] = "from-process";

        var result = new EnvironmentService(store).Load();

        Assert.True(result.Ok);
        Assert.Equal(["a", "B"], result.Value!.User.Select(row => row.Name));
        Assert.Equal(["1", "2"], result.Value.User.Select(row => row.Value));
        Assert.Equal(["A", "PATH"], result.Value.Process.Select(row => row.Name));
        Assert.Equal(["from-process", @"C:\Windows"], result.Value.Process.Select(row => row.Value));
    }

    [Fact]
    public void User_and_process_keep_their_own_path()
    {
        var store = new FakeStore();
        store.User["PATH"] = "user-path";
        store.Process["PATH"] = "process-path";

        var result = new EnvironmentService(store).Load();

        Assert.Equal("user-path", Assert.Single(result.Value!.User).Value);
        Assert.Equal("process-path", Assert.Single(result.Value.Process).Value);
    }

    [Fact]
    public void Save_new_name_writes_it_and_deletes_nothing()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";

        var result = new EnvironmentService(store).SaveUser("FOO", "bar", null);

        Assert.True(result.Ok);
        Assert.Equal("bar", store.User["FOO"]);
        Assert.Equal("1", store.User["KEEP"]);
        Assert.Equal(1, store.Mutations);
    }

    [Fact]
    public void Save_same_name_different_case_keeps_stored_spelling()
    {
        var store = new FakeStore();
        store.User["Path"] = "old";

        var result = new EnvironmentService(store).SaveUser("PATH", "new", "Path");

        Assert.True(result.Ok);
        Assert.Equal("new", store.User["Path"]);
        Assert.False(store.User.ContainsKey("PATH"));
        Assert.Equal("Path", Assert.Single(result.Value!.User).Name);
    }

    [Fact]
    public void Save_without_previous_name_updates_the_stored_key()
    {
        var store = new FakeStore();
        store.User["Path"] = "old";

        var result = new EnvironmentService(store).SaveUser("PATH", "new", null);

        Assert.True(result.Ok);
        Assert.Equal("new", store.User["Path"]);
        Assert.False(store.User.ContainsKey("PATH"));
    }

    [Fact]
    public void Rename_writes_the_new_name_then_removes_the_old_name()
    {
        var store = new FakeStore();
        store.User["OLD"] = "1";

        var result = new EnvironmentService(store).SaveUser("NEW", "2", "OLD");

        Assert.True(result.Ok);
        Assert.Equal("2", store.User["NEW"]);
        Assert.False(store.User.ContainsKey("OLD"));
    }

    [Fact]
    public void Save_keeps_spaces_in_the_value()
    {
        var store = new FakeStore();

        var result = new EnvironmentService(store).SaveUser("KEEP", " bar ", null);

        Assert.True(result.Ok);
        Assert.Equal(" bar ", store.User["KEEP"]);
    }

    [Fact]
    public void Rejected_names_leave_the_store_unchanged()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";
        var service = new EnvironmentService(store);

        Assert.Equal("Enter a name.", service.SaveUser("", "x", null).Error);
        Assert.Equal("Enter a name.", service.SaveUser("   ", "x", null).Error);
        Assert.Equal("A variable name cannot contain '='.", service.SaveUser("A=B", "x", null).Error);
        Assert.Equal("1", store.User["KEEP"]);
        Assert.Equal(0, store.Mutations);
    }

    [Fact]
    public void Blank_value_leaves_the_store_unchanged()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";

        var result = new EnvironmentService(store).SaveUser("FOO", "", null);

        Assert.Equal("Enter a value.", result.Error);
        Assert.False(store.User.ContainsKey("FOO"));
        Assert.Equal(0, store.Mutations);
    }

    [Fact]
    public void Store_exception_on_set_is_the_status_and_leaves_the_store_unchanged()
    {
        var store = new FakeStore { SetException = new ArgumentException("bad name") };

        var result = new EnvironmentService(store).SaveUser("FOO", "bar", null);

        Assert.False(result.Ok);
        Assert.Equal("bad name", result.Error);
        Assert.Empty(store.User);
    }

    [Fact]
    public void Rename_keeps_both_names_when_delete_throws()
    {
        var store = new FakeStore { DeleteException = new InvalidOperationException("delete failed") };
        store.User["OLD"] = "1";

        var result = new EnvironmentService(store).SaveUser("NEW", "2", "OLD");

        Assert.False(result.Ok);
        Assert.Equal("delete failed", result.Error);
        Assert.Equal("2", store.User["NEW"]);
        Assert.Equal("1", store.User["OLD"]);
    }

    [Fact]
    public void Delete_removes_the_stored_name_ignoring_case()
    {
        var store = new FakeStore();
        store.User["Path"] = "old";

        var result = new EnvironmentService(store).DeleteUser("PATH");

        Assert.True(result.Ok);
        Assert.False(store.User.ContainsKey("Path"));
        Assert.Empty(result.Value!.User);
    }

    [Fact]
    public void Delete_missing_name_returns_the_snapshot()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";

        var result = new EnvironmentService(store).DeleteUser("MISSING");

        Assert.True(result.Ok);
        Assert.Equal("KEEP", Assert.Single(result.Value!.User).Name);
        Assert.Equal(0, store.Mutations);
    }

    [Fact]
    public void Delete_blank_name_does_not_call_the_store()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";

        var result = new EnvironmentService(store).DeleteUser("");

        Assert.Equal("Enter a name.", result.Error);
        Assert.Equal("1", store.User["KEEP"]);
        Assert.Equal(0, store.Mutations);
    }

    [Fact]
    public void Filter_keeps_rows_whose_name_or_value_contains_the_query()
    {
        var rows = new List<EnvVariable> { new("FOO", "bar"), new("A", "book") };

        Assert.Equal(rows, EnvironmentService.Filter(rows, ""));
        Assert.Equal(["FOO", "A"], EnvironmentService.Filter(rows, "oo").Select(row => row.Name));
        Assert.Equal("FOO", Assert.Single(EnvironmentService.Filter(rows, "BAR")).Name);
        Assert.Empty(EnvironmentService.Filter(rows, "zz"));
        Assert.Empty(EnvironmentService.Filter(new List<EnvVariable> { new("FOO", "bar") }, " "));
        Assert.Equal("A", Assert.Single(EnvironmentService.Filter(new List<EnvVariable> { new("A", "b c") }, " ")).Name);
    }

    private sealed class FakeStore : IEnvironmentStore
    {
        public Dictionary<string, string> User { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> Process { get; } = new(StringComparer.Ordinal);
        public Exception? SetException { get; init; }
        public Exception? DeleteException { get; init; }
        public int Mutations { get; private set; }

        public IReadOnlyDictionary<string, string> Read(EnvironmentVariableTarget target)
        {
            var source = target == EnvironmentVariableTarget.Process ? Process : User;
            return new Dictionary<string, string>(source, StringComparer.Ordinal);
        }

        public void SetUser(string name, string? value)
        {
            if (value is null)
            {
                if (DeleteException is not null)
                    throw DeleteException;
                Mutations++;
                User.Remove(name);
                return;
            }

            if (SetException is not null)
                throw SetException;
            Mutations++;
            User[name] = value;
        }
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter EnvironmentServiceTests -v q`

Expected: FAIL because `EnvironmentService` is not defined.

- [ ] **Step 3: Write the implementation**

Create `src/Toolkit.Core/EnvironmentModels.cs`:

```csharp
namespace Toolkit.Core;

public interface IEnvironmentStore
{
    IReadOnlyDictionary<string, string> Read(EnvironmentVariableTarget target);
    void SetUser(string name, string? value);
}

public sealed record EnvVariable(string Name, string Value);

public sealed record EnvSnapshot(IReadOnlyList<EnvVariable> User, IReadOnlyList<EnvVariable> Process);
```

Create `src/Toolkit.Core/WindowsEnvironmentStore.cs`:

```csharp
using System.Collections;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Toolkit.Core;

[SupportedOSPlatform("windows")]
public sealed class WindowsEnvironmentStore : IEnvironmentStore
{
    private const int HWND_BROADCAST = 0xffff;
    private const int WM_SETTINGCHANGE = 0x001A;
    private const int SMTO_ABORTIFHUNG = 0x0002;

    public IReadOnlyDictionary<string, string> Read(EnvironmentVariableTarget target)
    {
        if (target == EnvironmentVariableTarget.User)
            return ReadUser();

        if (target == EnvironmentVariableTarget.Process)
            return ReadProcess();

        throw new ArgumentOutOfRangeException(nameof(target), target, "Only process and user targets are supported.");
    }

    public void SetUser(string name, string? value)
    {
        using RegistryKey key = OpenUserEnvironmentKey(writable: true);
        UserEnvironmentRegistry.Set(key, name, value);
        BroadcastEnvironmentChange();
    }

    private static IReadOnlyDictionary<string, string> ReadUser()
    {
        using RegistryKey key = OpenUserEnvironmentKey(writable: false);
        return UserEnvironmentRegistry.Read(key);
    }

    private static IReadOnlyDictionary<string, string> ReadProcess()
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables(EnvironmentVariableTarget.Process))
        {
            if (entry.Key is string key && entry.Value is string value)
                copy[key] = value;
        }

        return copy;
    }

    private static RegistryKey OpenUserEnvironmentKey(bool writable)
    {
        return Registry.CurrentUser.OpenSubKey("Environment", writable)
            ?? throw new InvalidOperationException("The user environment registry key is missing.");
    }

    private static void BroadcastEnvironmentChange()
    {
        SendMessageTimeout(
            new IntPtr(HWND_BROADCAST),
            WM_SETTINGCHANGE,
            IntPtr.Zero,
            "Environment",
            SMTO_ABORTIFHUNG,
            1000,
            out _);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        int msg,
        IntPtr wParam,
        string lParam,
        int fuFlags,
        int uTimeout,
        out IntPtr lpdwResult);
}

[SupportedOSPlatform("windows")]
internal static class UserEnvironmentRegistry
{
    internal static IReadOnlyDictionary<string, string> Read(RegistryKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in key.GetValueNames())
        {
            object? raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw is string value)
                copy[name] = value;
        }

        return copy;
    }

    internal static void Set(RegistryKey key, string name, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name.Contains('='))
            throw new ArgumentException("Environment variable name cannot contain '='.", nameof(name));
        if (name.Length >= 255)
            throw new ArgumentException("Environment variable name or value is too long.", nameof(name));

        string? storedName = FindStoredName(key, name);
        if (value is null)
        {
            if (storedName is not null)
                key.DeleteValue(storedName, throwOnMissingValue: false);
            return;
        }

        if (storedName is null)
        {
            key.SetValue(name, value, RegistryValueKind.String);
            return;
        }

        RegistryValueKind kind = key.GetValueKind(storedName);
        key.SetValue(storedName, value, kind);
    }

    private static string? FindStoredName(RegistryKey key, string name)
    {
        foreach (string existing in key.GetValueNames())
        {
            if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase))
                return existing;
        }

        return null;
    }
}
```

Create `src/Toolkit.Core/EnvironmentService.cs`:

```csharp
namespace Toolkit.Core;

public sealed class EnvironmentService
{
    private readonly IEnvironmentStore _store;

    public EnvironmentService(IEnvironmentStore store) => _store = store;

    public CoreResult<EnvSnapshot> Load()
    {
        try
        {
            return CoreResult<EnvSnapshot>.Success(Snapshot());
        }
        catch (Exception ex)
        {
            return CoreResult<EnvSnapshot>.Fail(ex.Message);
        }
    }

    public CoreResult<EnvSnapshot> SaveUser(string name, string value, string? previousName)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            return CoreResult<EnvSnapshot>.Fail("Enter a name.");
        if (trimmed.Contains('='))
            return CoreResult<EnvSnapshot>.Fail("A variable name cannot contain '='.");
        if (value.Length == 0)
            return CoreResult<EnvSnapshot>.Fail("Enter a value.");

        try
        {
            var user = _store.Read(EnvironmentVariableTarget.User);
            var writeKey = StoredKey(user, trimmed) ?? trimmed;
            _store.SetUser(writeKey, value);

            if (!string.IsNullOrEmpty(previousName)
                && !string.Equals(previousName, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                var current = _store.Read(EnvironmentVariableTarget.User);
                var oldKey = StoredKey(current, previousName);
                var newKey = StoredKey(current, trimmed) ?? writeKey;
                if (oldKey is not null && !string.Equals(oldKey, newKey, StringComparison.Ordinal))
                    _store.SetUser(oldKey, null);
            }

            return CoreResult<EnvSnapshot>.Success(Snapshot());
        }
        catch (Exception ex)
        {
            return CoreResult<EnvSnapshot>.Fail(ex.Message);
        }
    }

    public CoreResult<EnvSnapshot> DeleteUser(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            return CoreResult<EnvSnapshot>.Fail("Enter a name.");

        try
        {
            var user = _store.Read(EnvironmentVariableTarget.User);
            var key = StoredKey(user, trimmed);
            if (key is not null)
                _store.SetUser(key, null);
            return CoreResult<EnvSnapshot>.Success(Snapshot());
        }
        catch (Exception ex)
        {
            return CoreResult<EnvSnapshot>.Fail(ex.Message);
        }
    }

    public static IReadOnlyList<EnvVariable> Filter(IReadOnlyList<EnvVariable> variables, string query)
    {
        if (query.Length == 0)
            return variables;

        return variables.Where(variable =>
            variable.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || variable.Value.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private EnvSnapshot Snapshot()
    {
        return new EnvSnapshot(
            ToList(_store.Read(EnvironmentVariableTarget.User)),
            ToList(_store.Read(EnvironmentVariableTarget.Process)));
    }

    private static List<EnvVariable> ToList(IReadOnlyDictionary<string, string> source)
    {
        return source
            .Select(pair => new EnvVariable(pair.Key, pair.Value))
            .OrderBy(variable => variable.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string? StoredKey(IReadOnlyDictionary<string, string> source, string name)
    {
        foreach (var key in source.Keys)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                return key;
        }

        return null;
    }
}
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter EnvironmentServiceTests -v q`

Expected: PASS

- [ ] **Step 5: Run the full suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 6: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/EnvironmentModels.cs src/Toolkit.Core/WindowsEnvironmentStore.cs src/Toolkit.Core/EnvironmentService.cs tests/Toolkit.Core.Tests/EnvironmentServiceTests.cs
git commit -m "feat: add environment variable editing"
```

---

### Task 2: Environment view

**Files:**
- Create: `src/Toolkit.App/Tools/Environment/EnvironmentToolModule.cs`
- Create: `src/Toolkit.App/Tools/Environment/EnvironmentViewModel.cs`
- Create: `src/Toolkit.App/Tools/Environment/EnvironmentView.xaml`
- Create: `src/Toolkit.App/Tools/Environment/EnvironmentView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `EnvironmentService`, `WindowsEnvironmentStore`, `EnvVariable`, `EnvSnapshot`, and `EnvironmentService.Filter`. `IToolModule.CreateView(SettingsDocument, ISettingsStore)`.
- Produces: module id `environment`, title `Environment Variables`. View-model properties `FilterText`, `UserRows`, `ProcessRows`, `SelectedUser`, `Name`, `Value`, `RememberedName`, and commands `AddCommand`, `SaveCommand`, and `RefreshCommand`. Public method `Delete()`.

- [ ] **Step 1: Add the module, view model, and view**

Create `src/Toolkit.App/Tools/Environment/EnvironmentToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Environment;

public sealed class EnvironmentToolModule : IToolModule
{
    public string Id => "environment";
    public string Title => "Environment Variables";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new EnvironmentView(new EnvironmentViewModel(new EnvironmentService(new WindowsEnvironmentStore())));
}
```

Create `src/Toolkit.App/Tools/Environment/EnvironmentViewModel.cs`:

```csharp
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Environment;

public sealed class EnvironmentViewModel : ViewModelBase
{
    private readonly EnvironmentService _service;
    private IReadOnlyList<EnvVariable> _user = [];
    private IReadOnlyList<EnvVariable> _process = [];
    private IReadOnlyList<EnvVariable> _userRows = [];
    private IReadOnlyList<EnvVariable> _processRows = [];
    private string _filter = "";
    private string _name = "";
    private string _value = "";
    private string? _rememberedName;
    private EnvVariable? _selectedUser;
    private bool _selectingStoredRow;

    public EnvironmentViewModel(EnvironmentService service)
    {
        _service = service;
        AddCommand = new RelayCommand(Add, OnError);
        SaveCommand = new RelayCommand(Save, OnError);
        RefreshCommand = new RelayCommand(Refresh, OnError);
        var result = _service.Load();
        if (!result.Ok)
        {
            ClearLists();
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
    }

    public string FilterText
    {
        get => _filter;
        set
        {
            if (Set(ref _filter, value))
                ShowFiltered();
        }
    }

    public IReadOnlyList<EnvVariable> UserRows
    {
        get => _userRows;
        private set => Set(ref _userRows, value);
    }

    public IReadOnlyList<EnvVariable> ProcessRows
    {
        get => _processRows;
        private set => Set(ref _processRows, value);
    }

    public EnvVariable? SelectedUser
    {
        get => _selectedUser;
        set
        {
            if (!Set(ref _selectedUser, value))
                return;
            if (_selectingStoredRow || value is null)
                return;
            Name = value.Name;
            Value = value.Value;
            RememberedName = value.Name;
        }
    }

    public string Name { get => _name; set => Set(ref _name, value); }
    public string Value { get => _value; set => Set(ref _value, value); }
    public string? RememberedName { get => _rememberedName; private set => _rememberedName = value; }
    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand RefreshCommand { get; }

    public void Delete()
    {
        if (string.IsNullOrEmpty(RememberedName))
        {
            Status = "Select a variable.";
            return;
        }

        var result = _service.DeleteUser(RememberedName);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        Name = "";
        Value = "";
        RememberedName = null;
        SelectStored(null);
        Status = "Deleted.";
    }

    private void Add()
    {
        Name = "";
        Value = "";
        RememberedName = null;
        SelectStored(null);
    }

    private void Save()
    {
        var result = _service.SaveUser(Name, Value, RememberedName);
        if (!result.Ok)
        {
            var reload = _service.Load();
            if (!reload.Ok)
            {
                ClearLists();
                Status = reload.Error!;
                return;
            }

            Show(reload.Value!);
            SelectStored(RememberedName);
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        var stored = result.Value!.User.First(variable =>
            string.Equals(variable.Name, Name.Trim(), StringComparison.OrdinalIgnoreCase));
        Name = stored.Name;
        Value = stored.Value;
        RememberedName = stored.Name;
        SelectStored(stored.Name);
        Status = "Saved.";
    }

    private void Refresh()
    {
        var result = _service.Load();
        if (!result.Ok)
        {
            ClearLists();
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        SelectStored(RememberedName);
        Status = "";
    }

    private void Show(EnvSnapshot snapshot)
    {
        _user = snapshot.User;
        _process = snapshot.Process;
        ShowFiltered();
    }

    private void ShowFiltered()
    {
        UserRows = EnvironmentService.Filter(_user, _filter);
        ProcessRows = EnvironmentService.Filter(_process, _filter);
    }

    private void ClearLists()
    {
        _user = [];
        _process = [];
        UserRows = [];
        ProcessRows = [];
    }

    private void SelectStored(string? name)
    {
        var row = name is null
            ? null
            : UserRows.FirstOrDefault(variable => string.Equals(variable.Name, name, StringComparison.Ordinal));
        _selectingStoredRow = true;
        try
        {
            if (row is not null && EqualityComparer<EnvVariable>.Default.Equals(_selectedUser, row))
                SelectedUser = null;
            SelectedUser = row;
        }
        finally
        {
            _selectingStoredRow = false;
        }
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

`SelectStored` forces a new selection when the replacement row has the same name and value as the current row. A null selection does not clear the boxes or the remembered name. Replacing `UserRows` may clear the list selection. `SelectStored` then selects the filtered row, or selects nothing when the filter hides that name. The boxes stay as the caller left them.

Create `src/Toolkit.App/Tools/Environment/EnvironmentView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Environment.EnvironmentView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="Filter" VerticalAlignment="Center" />
      <TextBox Width="280" Margin="8,0,0,0" Text="{Binding FilterText, UpdateSourceTrigger=PropertyChanged}" />
    </StackPanel>
    <Grid DockPanel.Dock="Top" Margin="0,0,0,8">
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="80" />
        <ColumnDefinition Width="*" />
      </Grid.ColumnDefinitions>
      <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
      </Grid.RowDefinitions>
      <TextBlock Text="Name" VerticalAlignment="Center" />
      <TextBox Grid.Column="1" Margin="8,2,0,2" Text="{Binding Name, UpdateSourceTrigger=PropertyChanged}">
        <TextBox.InputBindings>
          <KeyBinding Key="Enter" Command="{Binding SaveCommand}" />
        </TextBox.InputBindings>
      </TextBox>
      <TextBlock Grid.Row="1" Text="Value" VerticalAlignment="Center" />
      <TextBox Grid.Row="1" Grid.Column="1" Margin="8,2,0,2" Text="{Binding Value, UpdateSourceTrigger=PropertyChanged}">
        <TextBox.InputBindings>
          <KeyBinding Key="Enter" Command="{Binding SaveCommand}" />
        </TextBox.InputBindings>
      </TextBox>
      <StackPanel Grid.Row="2" Grid.Column="1" Orientation="Horizontal" Margin="8,8,0,0">
        <Button Content="Add" Command="{Binding AddCommand}" Margin="0,0,8,0" />
        <Button Content="Save" Command="{Binding SaveCommand}" Margin="0,0,8,0" />
        <Button Content="Delete" Click="Delete_Click" Margin="0,0,8,0" />
        <Button Content="Refresh" Command="{Binding RefreshCommand}" />
      </StackPanel>
    </Grid>
    <Grid>
      <Grid.RowDefinitions>
        <RowDefinition Height="*" />
        <RowDefinition Height="*" />
      </Grid.RowDefinitions>
      <DockPanel>
        <TextBlock DockPanel.Dock="Top" Text="User" Margin="0,0,0,4" />
        <ListBox ItemsSource="{Binding UserRows}" SelectedItem="{Binding SelectedUser}">
          <ListBox.ItemTemplate>
            <DataTemplate>
              <TextBlock>
                <Run Text="{Binding Name, Mode=OneWay}" />
                <Run Text="=" />
                <Run Text="{Binding Value, Mode=OneWay}" />
              </TextBlock>
            </DataTemplate>
          </ListBox.ItemTemplate>
        </ListBox>
      </DockPanel>
      <DockPanel Grid.Row="1" Margin="0,8,0,0">
        <TextBlock DockPanel.Dock="Top" Text="Process" Margin="0,0,0,4" />
        <ListBox ItemsSource="{Binding ProcessRows}">
          <ListBox.ItemTemplate>
            <DataTemplate>
              <TextBlock>
                <Run Text="{Binding Name, Mode=OneWay}" />
                <Run Text="=" />
                <Run Text="{Binding Value, Mode=OneWay}" />
              </TextBlock>
            </DataTemplate>
          </ListBox.ItemTemplate>
        </ListBox>
      </DockPanel>
    </Grid>
  </DockPanel>
</UserControl>
```

The Delete button has a Click handler and does not bind `Command`. Add does not ask before clearing the boxes.

Create `src/Toolkit.App/Tools/Environment/EnvironmentView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Environment;

public partial class EnvironmentView : UserControl
{
    private readonly EnvironmentViewModel _model;

    public EnvironmentView(EnvironmentViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var name = _model.RememberedName;
        if (string.IsNullOrEmpty(name))
        {
            _model.Delete();
            return;
        }

        var answer = MessageBox.Show(
            Window.GetWindow(this),
            $"Delete {name}?",
            "Environment Variables",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Delete();
    }
}
```

No leaves the lists, boxes, remembered name, and status unchanged because the handler returns before `Delete`.

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Environment;` and register the module after `RegexToolModule`:

```csharp
_modules =
[
    new HashToolModule(),
    new FormatterToolModule(),
    new SubnetToolModule(),
    new TimestampToolModule(),
    new RegexToolModule(),
    new EnvironmentToolModule()
];
```

- [ ] **Step 2: Build and test**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: Build succeeded.

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 3: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/Environment src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the environment variables view"
```

Do not stage the plan file unless it is already part of this task. This task does not include the plan file.

---

### Task 3: Manual check

**Files:**
- Check the running app. Do not add a project or package.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 2: Check the window**

Run: `dotnet run --project src/Toolkit.App`

Drive the real window. Record the observed text. Use the name `TOOLKIT_ENV_TEST` and the value `test`.

- The sidebar order is Hash & Encoding, Formatter, Subnet Calculator, Timestamp Converter, Regex Tester, Environment Variables.
- Open Environment Variables. Type the name and value, then Save. The User list shows `TOOLKIT_ENV_TEST`, `=`, and `test`. The Process list does not show `TOOLKIT_ENV_TEST`. The status is `Saved.`
- Delete. The question is `Delete TOOLKIT_ENV_TEST?`. Choose No. The User row remains.
- Delete again and choose Yes. The User row is gone, the name and value boxes are empty, and the status is `Deleted.`

Close the window when the checks are done. `toolkit-settings.json` beside the debug executable may record the last tool. Do not commit that file. If a check stops early, delete `TOOLKIT_ENV_TEST` from the user environment before finishing.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix:

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/EnvironmentModels.cs src/Toolkit.Core/WindowsEnvironmentStore.cs src/Toolkit.Core/EnvironmentService.cs src/Toolkit.App/Tools/Environment src/Toolkit.App/MainWindow.xaml.cs tests/Toolkit.Core.Tests/EnvironmentServiceTests.cs
git commit -m "fix: correct the environment variables manual check"
```

---

## Self-review

Spec coverage:

- Two lists, user edits, and a read-only process snapshot are Task 1 and Task 2.
- Case-insensitive names, stored spelling, untrimmed values, and the rename order are Task 1 tests.
- Filter, Add, Save, Delete, Refresh, Enter, and the confirmation are Task 2.
- No settings, no new package, and the sixth sidebar entry are Task 2.
- The manual name `TOOLKIT_ENV_TEST` is Task 3.
- The user registry helper is unit tested on a temporary key. The fake store covers the service. Tests do not open `HKCU\Environment`.

Placeholders: none.

Type consistency: `SaveUser`, `DeleteUser`, `Filter`, `RememberedName`, and the module id match across tasks.
