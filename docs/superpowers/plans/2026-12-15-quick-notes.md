# Quick Notes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that stores notes, shows their titles, and lets the user add, edit, and delete them.

**Architecture:** `NoteCatalog` in `Toolkit.Core` matches a title and adds, replaces, or removes notes. It never touches the disk. The note list is saved on `SettingsDocument`. The view shows the titles, edits the selected note, and asks before Delete.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Text.Json`. No new packages.

## Global Constraints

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
- Sidebar entry `notes` / Quick Notes, after Text Expander.
- `SettingsDocument.Notes` is a `List<Note>` that defaults to empty. The JSON name is `notes`. Each item uses `title` and `body`. A null list loads as empty. A null entry is dropped. A null title or body loads as `""`.
- Title is empty or only spaces: `Enter a title.`
- Title matches another note: `The title 'Work' already exists.` The quotes contain the title as typed. A title that itself contains a single quote is not escaped.
- Save or Delete with nothing selected: `Select a note.` Delete does not ask.
- The original title is no longer in the list: `That note is gone.`
- Add succeeds: `Added.`
- Save succeeds: `Saved.`
- Delete succeeds: `Deleted.`
- The question is `Delete this note?` The title is `Quick Notes`. No leaves the list, the editor, and the status unchanged.
- Success that cannot be saved: `Settings could not be saved.` The list on screen already shows the change.
- Work on branch `quick-notes` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks.

## File structure

- Create: `src/Toolkit.Core/Note.cs` — one saved title and body.
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — the note list.
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` — round-trip and nulls.
- Create: `src/Toolkit.Core/NoteCatalog.cs` — find, add, replace, and remove.
- Create: `tests/Toolkit.Core.Tests/NoteCatalogTests.cs` — catalog cases.
- Create: `src/Toolkit.App/Tools/Notes/QuickNotesToolModule.cs`
- Create: `src/Toolkit.App/Tools/Notes/QuickNotesViewModel.cs`
- Create: `src/Toolkit.App/Tools/Notes/QuickNotesView.xaml`
- Create: `src/Toolkit.App/Tools/Notes/QuickNotesView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register the module after Text Expander.

---

### Task 1: Note settings

**Files:**
- Create: `src/Toolkit.Core/Note.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Test: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `SettingsDocument.FromJson` and `ToJson`.
- Produces: `Note` with `Title` and `Body` (`string`, default `""`). `SettingsDocument.Notes` (`List<Note>`, default empty). `FromJson` changes a null list to empty, drops a null entry, and changes a null title or body to `""`.

- [ ] **Step 1: Write the failing test**

The test file already has `using Toolkit.Core;`. Add this test at the end of `SettingsDocumentTests`:

```csharp
[Fact]
public void Notes_round_trip_and_nulls_load_empty()
{
    var document = new SettingsDocument
    {
        Notes =
        [
            new Note { Title = "Work", Body = "hello\nthere" },
            new Note { Title = "work", Body = "" }
        ]
    };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"notes":null}""");
    var nullEntry = SettingsDocument.FromJson("""{"notes":[null,{"title":null,"body":null}]}""");

    Assert.True(loaded.Ok);
    Assert.Equal(["Work", "work"], loaded.Value!.Notes.Select(note => note.Title));
    Assert.Equal("hello\nthere", loaded.Value!.Notes[0].Body);
    Assert.Equal("", loaded.Value!.Notes[1].Body);
    Assert.True(missing.Ok);
    Assert.Empty(missing.Value!.Notes);
    Assert.True(nullEntry.Ok);
    Assert.Single(nullEntry.Value!.Notes);
    Assert.Equal("", nullEntry.Value!.Notes[0].Title);
    Assert.Equal("", nullEntry.Value!.Notes[0].Body);
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter Notes_round_trip_and_nulls_load_empty -v q`

Expected: FAIL to compile. `Note` is not defined.

- [ ] **Step 3: Write the minimal implementation**

Create `src/Toolkit.Core/Note.cs`:

```csharp
namespace Toolkit.Core;

public sealed class Note
{
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
}
```

In `SettingsDocument`, add this property after `Snippets` and before `History`:

```csharp
public List<Note> Notes { get; set; } = new();
```

In `FromJson`, after the `Snippets` null checks and before the `History` null check, add:

```csharp
document.Notes ??= new List<Note>();
document.Notes.RemoveAll(note => note is null);
foreach (var note in document.Notes)
{
    note.Title ??= "";
    note.Body ??= "";
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter Notes_round_trip_and_nulls_load_empty -v q`

Expected: PASS

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/Note.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: remember quick notes"
```

Do not stage the plan file.

---

### Task 2: Note catalog

**Files:**
- Create: `src/Toolkit.Core/NoteCatalog.cs`
- Test: `tests/Toolkit.Core.Tests/NoteCatalogTests.cs`

**Interfaces:**
- Consumes: `Note` and `CoreResult<T>`.
- Produces: `NoteCatalog` with `Notes`, `Find(string title)`, `Add(string title, string body)`, `Replace(string originalTitle, string title, string body)`, and `Remove(string originalTitle)`. `Find` returns the body or null. The other three return `CoreResult<IReadOnlyList<Note>>` and do not change the catalog they were called on.

- [ ] **Step 1: Write the failing test**

Create `tests/Toolkit.Core.Tests/NoteCatalogTests.cs`. Use `Value!` before every indexer so the build does not warn that `Value` might be null.

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class NoteCatalogTests
{
    [Fact]
    public void Find_returns_the_exact_body()
    {
        var catalog = Catalog(("Work", "hello"), ("work", "other"));

        Assert.Equal("hello", catalog.Find("Work"));
        Assert.Equal("hello\nthere", Catalog(("Work", "hello\nthere")).Find("Work"));
        Assert.Equal("other", catalog.Find("work"));
        Assert.Null(catalog.Find("Work "));
        Assert.Null(catalog.Find(""));
        Assert.Equal(" ", Catalog(("sp", " ")).Find("sp"));
    }

    [Fact]
    public void Add_appends_and_rejects_a_blank_or_duplicate()
    {
        var catalog = Catalog(("Work", "hello"));

        var blank = catalog.Add("", "x");
        var spaces = catalog.Add("   ", "x");
        var tab = catalog.Add("\t", "tab");
        var duplicate = catalog.Add("Work", "again");
        var added = catalog.Add("b", "2");

        Assert.Equal("Enter a title.", blank.Error);
        Assert.Equal("Enter a title.", spaces.Error);
        Assert.True(tab.Ok);
        Assert.Equal("tab", new NoteCatalog(tab.Value!).Find("\t"));
        Assert.Equal("The title 'Work' already exists.", duplicate.Error);
        Assert.Equal(["Work"], catalog.Notes.Select(note => note.Title));
        Assert.Equal("hello", catalog.Notes[0].Body);
        Assert.True(added.Ok);
        Assert.Equal(["Work", "b"], added.Value!.Select(note => note.Title));
    }

    [Fact]
    public void Both_cases_can_be_stored_and_a_quote_is_not_escaped()
    {
        var catalog = new NoteCatalog([]);
        var upper = catalog.Add("Work", "one");
        var both = new NoteCatalog(upper.Value!).Add("work", "two");
        var quoted = new NoteCatalog(both.Value!).Add("it's", "three");
        var again = new NoteCatalog(quoted.Value!).Add("it's", "four");

        Assert.True(both.Ok);
        Assert.Equal(["Work", "work"], both.Value!.Select(note => note.Title));
        Assert.Equal("The title 'it's' already exists.", again.Error);
    }

    [Fact]
    public void Find_uses_the_earlier_duplicate()
    {
        var catalog = Catalog(("Work", "first"), ("Work", "second"));

        Assert.Equal("first", catalog.Find("Work"));
        var added = catalog.Add("Work", "third");
        Assert.Equal("The title 'Work' already exists.", added.Error);
        Assert.Equal(2, catalog.Notes.Count);
    }

    [Fact]
    public void Replace_keeps_the_place_and_rejects_a_bad_title()
    {
        var catalog = Catalog(("a", "1"), ("b", "2"));

        var blank = catalog.Replace("a", "   ", "9");
        var taken = catalog.Replace("a", "b", "9");
        var missing = catalog.Replace("gone", "c", "9");
        var renamed = catalog.Replace("a", "c", "3");
        var same = catalog.Replace("a", "a", "9");

        Assert.Equal("Enter a title.", blank.Error);
        Assert.Equal("The title 'b' already exists.", taken.Error);
        Assert.Equal("That note is gone.", missing.Error);
        Assert.Equal(["a", "b"], catalog.Notes.Select(note => note.Title));
        Assert.Equal("1", catalog.Notes[0].Body);
        Assert.True(renamed.Ok);
        Assert.Equal(["c", "b"], renamed.Value!.Select(note => note.Title));
        Assert.Equal("3", renamed.Value![0].Body);
        Assert.Equal("2", renamed.Value![1].Body);
        Assert.True(same.Ok);
        Assert.Equal(["a", "b"], same.Value!.Select(note => note.Title));
        Assert.Equal("9", same.Value![0].Body);
    }

    [Fact]
    public void Remove_drops_one_note_and_keeps_order()
    {
        var catalog = Catalog(("a", "1"), ("b", "2"));

        var missing = catalog.Remove("gone");
        var removed = catalog.Remove("a");

        Assert.Equal("That note is gone.", missing.Error);
        Assert.Equal(["a", "b"], catalog.Notes.Select(note => note.Title));
        Assert.True(removed.Ok);
        Assert.Equal(["b"], removed.Value!.Select(note => note.Title));
        Assert.Equal("2", removed.Value![0].Body);
    }

    [Fact]
    public void Empty_body_can_be_stored()
    {
        var added = new NoteCatalog([]).Add("Work", "");

        Assert.True(added.Ok);
        Assert.Equal("", new NoteCatalog(added.Value!).Find("Work"));
    }

    private static NoteCatalog Catalog(params (string Title, string Body)[] items) =>
        new(items.Select(item => new Note { Title = item.Title, Body = item.Body }).ToList());
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter NoteCatalogTests -v q`

Expected: FAIL to compile. `NoteCatalog` is not defined.

- [ ] **Step 3: Write the minimal implementation**

Create `src/Toolkit.Core/NoteCatalog.cs`:

```csharp
namespace Toolkit.Core;

public sealed class NoteCatalog
{
    private readonly List<Note> _notes;

    public NoteCatalog(IReadOnlyList<Note> notes)
    {
        _notes = notes.Select(Copy).ToList();
    }

    public IReadOnlyList<Note> Notes => _notes;

    public string? Find(string title)
    {
        foreach (var note in _notes)
        {
            if (string.Equals(note.Title, title, StringComparison.Ordinal))
                return note.Body;
        }

        return null;
    }

    public CoreResult<IReadOnlyList<Note>> Add(string title, string body)
    {
        if (IsBlank(title))
            return CoreResult<IReadOnlyList<Note>>.Fail("Enter a title.");
        if (_notes.Any(note => string.Equals(note.Title, title, StringComparison.Ordinal)))
            return CoreResult<IReadOnlyList<Note>>.Fail($"The title '{title}' already exists.");

        var next = _notes.Select(Copy).ToList();
        next.Add(new Note { Title = title, Body = body });
        return CoreResult<IReadOnlyList<Note>>.Success(next);
    }

    public CoreResult<IReadOnlyList<Note>> Replace(string originalTitle, string title, string body)
    {
        if (IsBlank(title))
            return CoreResult<IReadOnlyList<Note>>.Fail("Enter a title.");

        var index = IndexOf(originalTitle);
        if (index < 0)
            return CoreResult<IReadOnlyList<Note>>.Fail("That note is gone.");

        for (var i = 0; i < _notes.Count; i++)
        {
            if (i != index && string.Equals(_notes[i].Title, title, StringComparison.Ordinal))
                return CoreResult<IReadOnlyList<Note>>.Fail($"The title '{title}' already exists.");
        }

        var next = _notes.Select(Copy).ToList();
        next[index] = new Note { Title = title, Body = body };
        return CoreResult<IReadOnlyList<Note>>.Success(next);
    }

    public CoreResult<IReadOnlyList<Note>> Remove(string originalTitle)
    {
        var index = IndexOf(originalTitle);
        if (index < 0)
            return CoreResult<IReadOnlyList<Note>>.Fail("That note is gone.");

        var next = _notes.Select(Copy).ToList();
        next.RemoveAt(index);
        return CoreResult<IReadOnlyList<Note>>.Success(next);
    }

    private int IndexOf(string title)
    {
        for (var i = 0; i < _notes.Count; i++)
        {
            if (string.Equals(_notes[i].Title, title, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private static bool IsBlank(string title) => title.All(ch => ch == ' ');

    private static Note Copy(Note note) => new() { Title = note.Title, Body = note.Body };
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter NoteCatalogTests -v q`

Expected: PASS, with no warnings.

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests. The existing `SnippetCatalogTests` warnings may still print. This task must not add new warnings.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/NoteCatalog.cs tests/Toolkit.Core.Tests/NoteCatalogTests.cs
git commit -m "feat: add and edit notes"
```

Do not stage the plan file.

---

### Task 3: Quick notes view

**Files:**
- Create: `src/Toolkit.App/Tools/Notes/QuickNotesToolModule.cs`
- Create: `src/Toolkit.App/Tools/Notes/QuickNotesViewModel.cs`
- Create: `src/Toolkit.App/Tools/Notes/QuickNotesView.xaml`
- Create: `src/Toolkit.App/Tools/Notes/QuickNotesView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `NoteCatalog`, `Note`, `SettingsDocument.Notes`, `ISettingsStore`, `ViewModelBase`, and `RelayCommand`.
- Produces: module id `notes`, title `Quick Notes`, appended after `TextExpanderToolModule`. `PrepareDelete` returns the question or null. `Delete` removes the remembered note after the view has received Yes.

- [ ] **Step 1: Add the module and view**

Create `src/Toolkit.App/Tools/Notes/QuickNotesViewModel.cs`:

```csharp
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Notes;

public sealed class QuickNotesViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private NoteCatalog _catalog;
    private string _title = "";
    private string _body = "";
    private string? _original;
    private string? _selected;
    private IReadOnlyList<string> _titles;

    public QuickNotesViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _catalog = new NoteCatalog(settings.Notes ?? []);
        _titles = _catalog.Notes.Select(note => note.Title).ToList();
        AddCommand = new RelayCommand(Add, OnError);
        SaveCommand = new RelayCommand(SaveNote, OnError);
    }

    public string Title { get => _title; set => Set(ref _title, value); }
    public string Body { get => _body; set => Set(ref _body, value); }
    public IReadOnlyList<string> Titles { get => _titles; private set => Set(ref _titles, value); }
    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }

    public string? SelectedTitle
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value))
                return;
            if (value is null)
                return;
            var body = _catalog.Find(value);
            if (body is null)
                return;
            _original = value;
            Title = value;
            Body = body;
        }
    }

    public string? PrepareDelete()
    {
        if (_original is null)
        {
            Status = "Select a note.";
            return null;
        }

        return "Delete this note?";
    }

    public void Delete()
    {
        if (_original is null)
        {
            Status = "Select a note.";
            return;
        }

        var result = _catalog.Remove(_original);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Deleted.");
    }

    private void Add()
    {
        var result = _catalog.Add(Title, Body);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Added.");
    }

    private void SaveNote()
    {
        if (_original is null)
        {
            Status = "Select a note.";
            return;
        }

        var result = _catalog.Replace(_original, Title, Body);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Saved.");
    }

    private void Apply(IReadOnlyList<Note> notes, string status)
    {
        _catalog = new NoteCatalog(notes);
        _store.Current.Notes = notes.ToList();
        Titles = _catalog.Notes.Select(note => note.Title).ToList();
        SelectedTitle = null;
        _original = null;
        Title = "";
        Body = "";
        Status = status;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/Notes/QuickNotesToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Notes;

public sealed class QuickNotesToolModule : IToolModule
{
    public string Id => "notes";
    public string Title => "Quick Notes";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new QuickNotesView(new QuickNotesViewModel(settings, store));
}
```

Create `src/Toolkit.App/Tools/Notes/QuickNotesView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Notes.QuickNotesView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top">
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <TextBlock Text="Title" VerticalAlignment="Center" />
        <TextBox Width="240" Margin="8,0,8,0" Text="{Binding Title, UpdateSourceTrigger=PropertyChanged}" />
        <Button Content="Add" Command="{Binding AddCommand}" />
        <Button Content="Save" Margin="8,0,0,0" Command="{Binding SaveCommand}" />
        <Button Content="Delete" Margin="8,0,0,0" Click="Delete_Click" />
      </StackPanel>
      <TextBox MinHeight="120" Margin="0,0,0,8" AcceptsReturn="True" TextWrapping="Wrap"
               VerticalScrollBarVisibility="Auto"
               Text="{Binding Body, UpdateSourceTrigger=PropertyChanged}" />
    </StackPanel>
    <ListBox ItemsSource="{Binding Titles}" SelectedItem="{Binding SelectedTitle}" />
  </DockPanel>
</UserControl>
```

The title box has no `KeyBinding`. Enter in the body inserts a newline because `AcceptsReturn` is true and that box has no command binding.

Create `src/Toolkit.App/Tools/Notes/QuickNotesView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Notes;

public partial class QuickNotesView : UserControl
{
    private readonly QuickNotesViewModel _model;

    public QuickNotesView(QuickNotesViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var question = _model.PrepareDelete();
        if (question is null)
            return;

        var answer = MessageBox.Show(
            Window.GetWindow(this),
            question,
            "Quick Notes",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Delete();
    }
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Notes;` and append the module after `TextExpanderToolModule`:

```csharp
_modules =
[
    new HashToolModule(),
    new FormatterToolModule(),
    new SubnetToolModule(),
    new TimestampToolModule(),
    new RegexToolModule(),
    new EnvironmentToolModule(),
    new DnsToolModule(),
    new FileRenamerToolModule(),
    new TextExpanderToolModule(),
    new QuickNotesToolModule()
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
git add src/Toolkit.App/Tools/Notes src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the quick notes view"
```

Do not stage the plan file.

---

### Task 4: Manual check

**Files:**
- Check the running app. Do not add a project or package.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 2: Check the window**

Run `dotnet run --project src/Toolkit.App`. Drive the real window. Record the observed text. Do not commit `toolkit-settings.json`. If a check fails after a note was added, delete that note before stopping.

- The sidebar order ends with Quick Notes, after Text Expander.
- Select Quick Notes. Set the title to `Work` and the body to two lines, `hello` and `there`. Click Add. The list shows `Work`. The status is `Added.`
- Select `Work`. Change the body. Click Save. The status is `Saved.`
- Add title `Work` again. The status is `The title 'Work' already exists.` The list still has one title.
- Close the app and run it again. Quick Notes is selected. The list shows `Work`. The title box and the body are empty.
- Select `Work`. Delete and decline `Delete this note?`. The list still shows `Work`, and the status stays unchanged.
- Delete again and confirm. The list is empty. The status is `Deleted.`

Close the window when the checks are done.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix:

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core src/Toolkit.App/Tools/Notes src/Toolkit.App/MainWindow.xaml.cs tests/Toolkit.Core.Tests
git commit -m "fix: correct the quick notes manual check"
```

Do not stage `toolkit-settings.json` or the plan file.
