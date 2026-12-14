# Text Expander Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that stores text snippets, shows the expansion for a shortcut typed in the tool, and copies that expansion.

**Architecture:** `SnippetCatalog` in `Toolkit.Core` matches a shortcut and adds, replaces, or removes snippets. It never touches the clipboard or the disk. The snippet list is saved on `SettingsDocument`. The view shows the match as the shortcut is typed, copies it, and asks before Delete.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Text.Json`. No new packages.

## Global Constraints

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
- Sidebar entry `snippets` / Text Expander, after File Renamer.
- `SettingsDocument.Snippets` is a `List<Snippet>` that defaults to empty. The JSON name is `snippets`. Each item uses `shortcut` and `expansion`. A null list loads as empty. A null entry is dropped. A null shortcut or expansion loads as `""`.
- Shortcut is empty or only spaces: `Enter a shortcut.`
- Shortcut matches another snippet: `The shortcut 'addr' already exists.` The quotes contain the shortcut as typed. A shortcut that itself contains a single quote is not escaped.
- Save or Delete with nothing selected: `Select a snippet.` Delete does not ask.
- The original shortcut is no longer in the list: `That snippet is gone.`
- Copy finds no match: `No matching snippet.` The clipboard is unchanged.
- Copy finds an empty expansion: `The expansion is empty.` The clipboard is unchanged.
- Copy succeeds: `Copied.`
- Add succeeds: `Added.`
- Save succeeds: `Saved.`
- Delete succeeds: `Deleted.`
- The question is `Delete this snippet?` The title is `Text Expander`. No leaves the list, the editor, and the status unchanged.
- Success that cannot be saved: `Settings could not be saved.` The list on screen already shows the change.
- A clipboard call that throws shows the exception message.
- Work on branch `text-expander` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks.

## File structure

- Create: `src/Toolkit.Core/Snippet.cs` — one saved shortcut and expansion.
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — the snippet list.
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` — round-trip and nulls.
- Create: `src/Toolkit.Core/SnippetCatalog.cs` — find, add, replace, and remove.
- Create: `tests/Toolkit.Core.Tests/SnippetCatalogTests.cs` — catalog cases.
- Create: `src/Toolkit.App/Tools/Snippets/TextExpanderToolModule.cs`
- Create: `src/Toolkit.App/Tools/Snippets/TextExpanderViewModel.cs`
- Create: `src/Toolkit.App/Tools/Snippets/TextExpanderView.xaml`
- Create: `src/Toolkit.App/Tools/Snippets/TextExpanderView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register the module after File Renamer.

---

### Task 1: Snippet settings

**Files:**
- Create: `src/Toolkit.Core/Snippet.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Test: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `SettingsDocument.FromJson` and `ToJson`.
- Produces: `Snippet` with `Shortcut` and `Expansion` (`string`, default `""`). `SettingsDocument.Snippets` (`List<Snippet>`, default empty). `FromJson` changes a null list to empty, drops a null entry, and changes a null shortcut or expansion to `""`.

- [ ] **Step 1: Write the failing test**

The test file already has `using Toolkit.Core;`. Add this test at the end of `SettingsDocumentTests`:

```csharp
[Fact]
public void Snippets_round_trip_and_nulls_load_empty()
{
    var document = new SettingsDocument
    {
        Snippets =
        [
            new Snippet { Shortcut = "sig", Expansion = "hello\nthere" },
            new Snippet { Shortcut = "Sig", Expansion = "" }
        ]
    };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"snippets":null}""");
    var nullEntry = SettingsDocument.FromJson("""{"snippets":[null,{"shortcut":null,"expansion":null}]}""");

    Assert.True(loaded.Ok);
    Assert.Equal(["sig", "Sig"], loaded.Value!.Snippets.Select(snippet => snippet.Shortcut));
    Assert.Equal("hello\nthere", loaded.Value.Snippets[0].Expansion);
    Assert.Equal("", loaded.Value.Snippets[1].Expansion);
    Assert.True(missing.Ok);
    Assert.Empty(missing.Value!.Snippets);
    Assert.True(nullEntry.Ok);
    Assert.Single(nullEntry.Value!.Snippets);
    Assert.Equal("", nullEntry.Value.Snippets[0].Shortcut);
    Assert.Equal("", nullEntry.Value.Snippets[0].Expansion);
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter Snippets_round_trip_and_nulls_load_empty -v q`

Expected: FAIL to compile. `Snippet` is not defined.

- [ ] **Step 3: Write the minimal implementation**

Create `src/Toolkit.Core/Snippet.cs`:

```csharp
namespace Toolkit.Core;

public sealed class Snippet
{
    public string Shortcut { get; set; } = "";
    public string Expansion { get; set; } = "";
}
```

In `SettingsDocument`, add this property before `History`:

```csharp
public List<Snippet> Snippets { get; set; } = new();
```

In `FromJson`, after the `LastRenameNumber` null check and before the `History` null check, add:

```csharp
document.Snippets ??= new List<Snippet>();
document.Snippets.RemoveAll(snippet => snippet is null);
foreach (var snippet in document.Snippets)
{
    snippet.Shortcut ??= "";
    snippet.Expansion ??= "";
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter Snippets_round_trip_and_nulls_load_empty -v q`

Expected: PASS

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/Snippet.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: remember text snippets"
```

Do not stage the plan file.

---

### Task 2: Snippet catalog

**Files:**
- Create: `src/Toolkit.Core/SnippetCatalog.cs`
- Test: `tests/Toolkit.Core.Tests/SnippetCatalogTests.cs`

**Interfaces:**
- Consumes: `Snippet` and `CoreResult<T>`.
- Produces: `SnippetCatalog` with `Snippets`, `Find(string typed)`, `Add(string shortcut, string expansion)`, `Replace(string originalShortcut, string shortcut, string expansion)`, and `Remove(string originalShortcut)`. `Find` returns the expansion or null. The other three return `CoreResult<IReadOnlyList<Snippet>>` and do not change the catalog they were called on.

- [ ] **Step 1: Write the failing test**

Create `tests/Toolkit.Core.Tests/SnippetCatalogTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class SnippetCatalogTests
{
    [Fact]
    public void Find_returns_the_exact_expansion()
    {
        var catalog = Catalog(("sig", "hello"), ("Sig", "other"));

        Assert.Equal("hello", catalog.Find("sig"));
        Assert.Equal("hello\nthere", Catalog(("sig", "hello\nthere")).Find("sig"));
        Assert.Equal("other", catalog.Find("Sig"));
        Assert.Null(catalog.Find("nope"));
        Assert.Null(catalog.Find("sig "));
        Assert.Null(catalog.Find(""));
        Assert.Equal(" ", Catalog(("sp", " ")).Find("sp"));
    }

    [Fact]
    public void Add_appends_and_rejects_a_blank_or_duplicate()
    {
        var catalog = Catalog(("sig", "hello"));

        var blank = catalog.Add("", "x");
        var spaces = catalog.Add("   ", "x");
        var tab = catalog.Add("\t", "tab");
        var duplicate = catalog.Add("sig", "again");
        var added = catalog.Add("b", "2");

        Assert.Equal("Enter a shortcut.", blank.Error);
        Assert.Equal("Enter a shortcut.", spaces.Error);
        Assert.True(tab.Ok);
        Assert.Equal("tab", new SnippetCatalog(tab.Value!).Find("\t"));
        Assert.Equal("The shortcut 'sig' already exists.", duplicate.Error);
        Assert.Equal(["sig"], catalog.Snippets.Select(snippet => snippet.Shortcut));
        Assert.Equal("hello", catalog.Snippets[0].Expansion);
        Assert.True(added.Ok);
        Assert.Equal(["sig", "b"], added.Value!.Select(snippet => snippet.Shortcut));
    }

    [Fact]
    public void Both_cases_can_be_stored_and_a_quote_is_not_escaped()
    {
        var catalog = new SnippetCatalog([]);
        var lower = catalog.Add("sig", "one");
        var both = new SnippetCatalog(lower.Value!).Add("Sig", "two");
        var quoted = new SnippetCatalog(both.Value!).Add("it's", "three");
        var again = new SnippetCatalog(quoted.Value!).Add("it's", "four");

        Assert.True(both.Ok);
        Assert.Equal(["sig", "Sig"], both.Value!.Select(snippet => snippet.Shortcut));
        Assert.Equal("The shortcut 'it's' already exists.", again.Error);
    }

    [Fact]
    public void Find_uses_the_earlier_duplicate()
    {
        var catalog = Catalog(("sig", "first"), ("sig", "second"));

        Assert.Equal("first", catalog.Find("sig"));
        var added = catalog.Add("sig", "third");
        Assert.Equal("The shortcut 'sig' already exists.", added.Error);
        Assert.Equal(2, catalog.Snippets.Count);
    }

    [Fact]
    public void Replace_keeps_the_place_and_rejects_a_bad_shortcut()
    {
        var catalog = Catalog(("a", "1"), ("b", "2"));

        var blank = catalog.Replace("a", "   ", "9");
        var taken = catalog.Replace("a", "b", "9");
        var missing = catalog.Replace("gone", "c", "9");
        var renamed = catalog.Replace("a", "c", "3");
        var same = catalog.Replace("a", "a", "9");

        Assert.Equal("Enter a shortcut.", blank.Error);
        Assert.Equal("The shortcut 'b' already exists.", taken.Error);
        Assert.Equal("That snippet is gone.", missing.Error);
        Assert.Equal(["a", "b"], catalog.Snippets.Select(snippet => snippet.Shortcut));
        Assert.Equal("1", catalog.Snippets[0].Expansion);
        Assert.True(renamed.Ok);
        Assert.Equal(["c", "b"], renamed.Value!.Select(snippet => snippet.Shortcut));
        Assert.Equal("3", renamed.Value[0].Expansion);
        Assert.Equal("2", renamed.Value[1].Expansion);
        Assert.True(same.Ok);
        Assert.Equal(["a", "b"], same.Value!.Select(snippet => snippet.Shortcut));
        Assert.Equal("9", same.Value[0].Expansion);
    }

    [Fact]
    public void Remove_drops_one_snippet_and_keeps_order()
    {
        var catalog = Catalog(("a", "1"), ("b", "2"));

        var missing = catalog.Remove("gone");
        var removed = catalog.Remove("a");

        Assert.Equal("That snippet is gone.", missing.Error);
        Assert.Equal(["a", "b"], catalog.Snippets.Select(snippet => snippet.Shortcut));
        Assert.True(removed.Ok);
        Assert.Equal(["b"], removed.Value!.Select(snippet => snippet.Shortcut));
        Assert.Equal("2", removed.Value[0].Expansion);
    }

    [Fact]
    public void Empty_expansion_can_be_stored()
    {
        var added = new SnippetCatalog([]).Add("sig", "");

        Assert.True(added.Ok);
        Assert.Equal("", new SnippetCatalog(added.Value!).Find("sig"));
    }

    private static SnippetCatalog Catalog(params (string Shortcut, string Expansion)[] items) =>
        new(items.Select(item => new Snippet { Shortcut = item.Shortcut, Expansion = item.Expansion }).ToList());
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter SnippetCatalogTests -v q`

Expected: FAIL to compile. `SnippetCatalog` is not defined.

- [ ] **Step 3: Write the minimal implementation**

Create `src/Toolkit.Core/SnippetCatalog.cs`:

```csharp
namespace Toolkit.Core;

public sealed class SnippetCatalog
{
    private readonly List<Snippet> _snippets;

    public SnippetCatalog(IReadOnlyList<Snippet> snippets)
    {
        _snippets = snippets.Select(Copy).ToList();
    }

    public IReadOnlyList<Snippet> Snippets => _snippets;

    public string? Find(string typed)
    {
        foreach (var snippet in _snippets)
        {
            if (string.Equals(snippet.Shortcut, typed, StringComparison.Ordinal))
                return snippet.Expansion;
        }

        return null;
    }

    public CoreResult<IReadOnlyList<Snippet>> Add(string shortcut, string expansion)
    {
        if (IsBlank(shortcut))
            return CoreResult<IReadOnlyList<Snippet>>.Fail("Enter a shortcut.");
        if (_snippets.Any(snippet => string.Equals(snippet.Shortcut, shortcut, StringComparison.Ordinal)))
            return CoreResult<IReadOnlyList<Snippet>>.Fail($"The shortcut '{shortcut}' already exists.");

        var next = _snippets.Select(Copy).ToList();
        next.Add(new Snippet { Shortcut = shortcut, Expansion = expansion });
        return CoreResult<IReadOnlyList<Snippet>>.Success(next);
    }

    public CoreResult<IReadOnlyList<Snippet>> Replace(string originalShortcut, string shortcut, string expansion)
    {
        if (IsBlank(shortcut))
            return CoreResult<IReadOnlyList<Snippet>>.Fail("Enter a shortcut.");

        var index = IndexOf(originalShortcut);
        if (index < 0)
            return CoreResult<IReadOnlyList<Snippet>>.Fail("That snippet is gone.");

        for (var i = 0; i < _snippets.Count; i++)
        {
            if (i != index && string.Equals(_snippets[i].Shortcut, shortcut, StringComparison.Ordinal))
                return CoreResult<IReadOnlyList<Snippet>>.Fail($"The shortcut '{shortcut}' already exists.");
        }

        var next = _snippets.Select(Copy).ToList();
        next[index] = new Snippet { Shortcut = shortcut, Expansion = expansion };
        return CoreResult<IReadOnlyList<Snippet>>.Success(next);
    }

    public CoreResult<IReadOnlyList<Snippet>> Remove(string originalShortcut)
    {
        var index = IndexOf(originalShortcut);
        if (index < 0)
            return CoreResult<IReadOnlyList<Snippet>>.Fail("That snippet is gone.");

        var next = _snippets.Select(Copy).ToList();
        next.RemoveAt(index);
        return CoreResult<IReadOnlyList<Snippet>>.Success(next);
    }

    private int IndexOf(string shortcut)
    {
        for (var i = 0; i < _snippets.Count; i++)
        {
            if (string.Equals(_snippets[i].Shortcut, shortcut, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private static bool IsBlank(string shortcut) => shortcut.All(ch => ch == ' ');

    private static Snippet Copy(Snippet snippet) =>
        new() { Shortcut = snippet.Shortcut, Expansion = snippet.Expansion };
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter SnippetCatalogTests -v q`

Expected: PASS

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/SnippetCatalog.cs tests/Toolkit.Core.Tests/SnippetCatalogTests.cs
git commit -m "feat: match and edit text snippets"
```

Do not stage the plan file.

---

### Task 3: Text expander view

**Files:**
- Create: `src/Toolkit.App/Tools/Snippets/TextExpanderToolModule.cs`
- Create: `src/Toolkit.App/Tools/Snippets/TextExpanderViewModel.cs`
- Create: `src/Toolkit.App/Tools/Snippets/TextExpanderView.xaml`
- Create: `src/Toolkit.App/Tools/Snippets/TextExpanderView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `SnippetCatalog`, `Snippet`, `SettingsDocument.Snippets`, `ISettingsStore`, `ViewModelBase`, and `RelayCommand`.
- Produces: module id `snippets`, title `Text Expander`, appended after `FileRenamerToolModule`. `PrepareDelete` returns the question or null. `Delete` removes the remembered snippet after the view has received Yes.

- [ ] **Step 1: Add the module and view**

Create `src/Toolkit.App/Tools/Snippets/TextExpanderViewModel.cs`:

```csharp
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Snippets;

public sealed class TextExpanderViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private SnippetCatalog _catalog;
    private string _lookup = "";
    private string _shown = "";
    private string _editorShortcut = "";
    private string _editorExpansion = "";
    private string? _original;
    private string? _selected;
    private IReadOnlyList<string> _shortcuts;

    public TextExpanderViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _catalog = new SnippetCatalog(settings.Snippets ?? []);
        _shortcuts = _catalog.Snippets.Select(snippet => snippet.Shortcut).ToList();
        CopyCommand = new RelayCommand(Copy, OnError);
        AddCommand = new RelayCommand(Add, OnError);
        SaveCommand = new RelayCommand(SaveSnippet, OnError);
    }

    public string Lookup
    {
        get => _lookup;
        set
        {
            if (!Set(ref _lookup, value))
                return;
            Shown = _catalog.Find(value) ?? "";
        }
    }

    public string Shown { get => _shown; private set => Set(ref _shown, value); }
    public string EditorShortcut { get => _editorShortcut; set => Set(ref _editorShortcut, value); }
    public string EditorExpansion { get => _editorExpansion; set => Set(ref _editorExpansion, value); }
    public IReadOnlyList<string> Shortcuts { get => _shortcuts; private set => Set(ref _shortcuts, value); }
    public ICommand CopyCommand { get; }
    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }

    public string? SelectedShortcut
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value))
                return;
            if (value is null)
                return;
            var expansion = _catalog.Find(value);
            if (expansion is null)
                return;
            _original = value;
            EditorShortcut = value;
            EditorExpansion = expansion;
        }
    }

    public string? PrepareDelete()
    {
        if (_original is null)
        {
            Status = "Select a snippet.";
            return null;
        }

        return "Delete this snippet?";
    }

    public void Delete()
    {
        if (_original is null)
        {
            Status = "Select a snippet.";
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

    private void Copy()
    {
        var expansion = _catalog.Find(Lookup);
        if (expansion is null)
        {
            Status = "No matching snippet.";
            return;
        }

        if (expansion.Length == 0)
        {
            Status = "The expansion is empty.";
            return;
        }

        Clipboard.SetText(expansion);
        Status = "Copied.";
    }

    private void Add()
    {
        var result = _catalog.Add(EditorShortcut, EditorExpansion);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Added.");
    }

    private void SaveSnippet()
    {
        if (_original is null)
        {
            Status = "Select a snippet.";
            return;
        }

        var result = _catalog.Replace(_original, EditorShortcut, EditorExpansion);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Saved.");
    }

    private void Apply(IReadOnlyList<Snippet> snippets, string status)
    {
        _catalog = new SnippetCatalog(snippets);
        _store.Current.Snippets = snippets.ToList();
        Shortcuts = _catalog.Snippets.Select(snippet => snippet.Shortcut).ToList();
        SelectedShortcut = null;
        _original = null;
        EditorShortcut = "";
        EditorExpansion = "";
        Status = status;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/Snippets/TextExpanderToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Snippets;

public sealed class TextExpanderToolModule : IToolModule
{
    public string Id => "snippets";
    public string Title => "Text Expander";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new TextExpanderView(new TextExpanderViewModel(settings, store));
}
```

Create `src/Toolkit.App/Tools/Snippets/TextExpanderView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Snippets.TextExpanderView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top">
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <TextBlock Text="Lookup" VerticalAlignment="Center" />
        <TextBox Width="180" Margin="8,0,8,0" Text="{Binding Lookup, UpdateSourceTrigger=PropertyChanged}">
          <TextBox.InputBindings>
            <KeyBinding Key="Enter" Command="{Binding CopyCommand}" />
          </TextBox.InputBindings>
        </TextBox>
        <Button Content="Copy" Command="{Binding CopyCommand}" />
      </StackPanel>
      <TextBox MinHeight="72" Margin="0,0,0,8" IsReadOnly="True" AcceptsReturn="True"
               TextWrapping="Wrap" VerticalScrollBarVisibility="Auto"
               Text="{Binding Shown, Mode=OneWay}" />
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <TextBlock Text="Shortcut" VerticalAlignment="Center" />
        <TextBox Width="180" Margin="8,0,8,0" Text="{Binding EditorShortcut, UpdateSourceTrigger=PropertyChanged}" />
        <Button Content="Add" Command="{Binding AddCommand}" />
        <Button Content="Save" Margin="8,0,0,0" Command="{Binding SaveCommand}" />
        <Button Content="Delete" Margin="8,0,0,0" Click="Delete_Click" />
      </StackPanel>
      <TextBox MinHeight="72" Margin="0,0,0,8" AcceptsReturn="True" TextWrapping="Wrap"
               VerticalScrollBarVisibility="Auto"
               Text="{Binding EditorExpansion, UpdateSourceTrigger=PropertyChanged}" />
    </StackPanel>
    <ListBox ItemsSource="{Binding Shortcuts}" SelectedItem="{Binding SelectedShortcut}" />
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Snippets/TextExpanderView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Snippets;

public partial class TextExpanderView : UserControl
{
    private readonly TextExpanderViewModel _model;

    public TextExpanderView(TextExpanderViewModel model)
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
            "Text Expander",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Delete();
    }
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Snippets;` and append the module after `FileRenamerToolModule`:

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
    new TextExpanderToolModule()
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
git add src/Toolkit.App/Tools/Snippets src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the text expander view"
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

Run `dotnet run --project src/Toolkit.App`. Drive the real window. Record the observed text. Do not commit `toolkit-settings.json`. If a check fails after a snippet was added, delete that snippet before stopping.

- The sidebar order ends with Text Expander, after File Renamer.
- Select Text Expander. Add shortcut `sig` and a two-line expansion. The list shows `sig`. The status is `Added.`
- Type `sig` in Lookup. The read-only expansion shows both lines. Copy. The status is `Copied.`
- Type `Sig`. The read-only expansion is empty. Copy. The status is `No matching snippet.`
- Add shortcut `sig` again. The status is `The shortcut 'sig' already exists.` The list still has one shortcut.
- Close the app and run it again. Text Expander is selected. The list shows `sig`. Lookup and the editor are empty.
- Select `sig`. Delete and decline `Delete this snippet?`. The list still shows `sig`, and the status stays unchanged.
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
git add src/Toolkit.Core src/Toolkit.App/Tools/Snippets src/Toolkit.App/MainWindow.xaml.cs tests/Toolkit.Core.Tests
git commit -m "fix: correct the text expander manual check"
```

Do not stage `toolkit-settings.json` or the plan file.
