# Code Snippets Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that stores code snippets, searches them, and copies one saved body to the clipboard.

**Architecture:** `CodeSnippetCatalog` in `Toolkit.Core` owns find, search, add, replace, and remove. It never touches the clipboard or the disk. The snippet list is saved on `SettingsDocument`. The view shows titles, edits the selected snippet, searches title, language, and body, and copies the remembered saved body.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Text.Json`, `System.Windows.Clipboard`. No new packages.

## Global Constraints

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
- Sidebar entry `code-snippets` / Code Snippets, after Clipboard History.
- Title is empty or only spaces: `Enter a title.`
- Title matches another snippet: `The title 'Work' already exists.` The quotes contain the title as typed. A title that itself contains a single quote is not escaped.
- Copy, Save, or Delete with nothing remembered: `Select a snippet.` Delete does not ask.
- The original title is no longer in the list: `That snippet is gone.`
- Add succeeds: `Added.`
- Save succeeds: `Saved.`
- Delete succeeds: `Deleted.`
- Copy succeeds: `Copied.`
- The question is `Delete this snippet?` The title is `Code Snippets`. No leaves the list, the editor, and the status unchanged.
- Success that cannot be saved: `Settings could not be saved.` The list on screen already shows the change.
- Work on branch `cursor/code-snippets-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/CodeSnippet.cs`
- Create: `src/Toolkit.Core/CodeSnippetCatalog.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `CodeSnippets`
- Create: `tests/Toolkit.Core.Tests/CodeSnippetCatalogTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsToolModule.cs`
- Create: `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsViewModel.cs`
- Create: `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsView.xaml`
- Create: `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Clipboard History

The WPF folder is `Tools/CodeSnippets` and the namespace is `Toolkit.App.Tools.CodeSnippets`. Copy must use the fully qualified `System.Windows.Clipboard` type.

---

### Task 1: Settings and CodeSnippetCatalog

**Files:**
- Create: `src/Toolkit.Core/CodeSnippet.cs`
- Create: `src/Toolkit.Core/CodeSnippetCatalog.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/CodeSnippetCatalogTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `CodeSnippet`, `CodeSnippetCatalog`, `SettingsDocument.CodeSnippets`

- [ ] **Step 1: Write the failing tests**

Add to `SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Code_snippets_round_trip_and_nulls_load_empty()
{
    var document = new SettingsDocument
    {
        CodeSnippets =
        [
            new CodeSnippet { Title = "Work", Language = "C#", Body = "hello\nthere" },
            new CodeSnippet { Title = "work", Language = "", Body = "" }
        ]
    };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"codeSnippets":null}""");
    var nullEntry = SettingsDocument.FromJson("""{"codeSnippets":[null,{"title":null,"language":null,"body":null}]}""");

    Assert.True(loaded.Ok);
    Assert.Equal(["Work", "work"], loaded.Value!.CodeSnippets.Select(snippet => snippet.Title));
    Assert.Equal("C#", loaded.Value!.CodeSnippets[0].Language);
    Assert.Equal("hello\nthere", loaded.Value!.CodeSnippets[0].Body);
    Assert.Equal("", loaded.Value!.CodeSnippets[1].Language);
    Assert.Equal("", loaded.Value!.CodeSnippets[1].Body);
    Assert.True(missing.Ok);
    Assert.Empty(missing.Value!.CodeSnippets);
    Assert.True(nullEntry.Ok);
    Assert.Single(nullEntry.Value!.CodeSnippets);
    Assert.Equal("", nullEntry.Value!.CodeSnippets[0].Title);
    Assert.Equal("", nullEntry.Value!.CodeSnippets[0].Language);
    Assert.Equal("", nullEntry.Value!.CodeSnippets[0].Body);
}
```

Create `tests/Toolkit.Core.Tests/CodeSnippetCatalogTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class CodeSnippetCatalogTests
{
    private static CodeSnippetCatalog Catalog(params (string Title, string Language, string Body)[] snippets) =>
        new(snippets.Select(snippet => new CodeSnippet
        {
            Title = snippet.Title,
            Language = snippet.Language,
            Body = snippet.Body
        }).ToList());

    [Fact]
    public void Find_returns_the_exact_snippet()
    {
        var catalog = Catalog(("Work", "C#", "hello"), ("work", "SQL", "other"));

        var found = catalog.Find("Work");
        Assert.NotNull(found);
        Assert.Equal("Work", found.Title);
        Assert.Equal("C#", found.Language);
        Assert.Equal("hello", found.Body);
        Assert.Equal("hello\nthere", Catalog(("Work", "C#", "hello\nthere")).Find("Work")!.Body);
        Assert.Equal("other", catalog.Find("work")!.Body);
        Assert.Null(catalog.Find("Work "));
        Assert.Null(catalog.Find(""));
        Assert.Equal(" ", Catalog(("sp", " ", " ")).Find("sp")!.Language);
    }

    [Fact]
    public void Add_appends_and_rejects_a_blank_or_duplicate()
    {
        var catalog = Catalog(("Work", "C#", "hello"));

        var blank = catalog.Add("", "C#", "x");
        var spaces = catalog.Add("   ", "C#", "x");
        var tab = catalog.Add("\t", "", "");
        var duplicate = catalog.Add("Work", "C#", "again");
        var quote = catalog.Add("it's", "", "");
        var quoteAgain = new CodeSnippetCatalog(quote.Value!).Add("it's", "", "");
        var added = catalog.Add("b", " ", "");

        Assert.Equal("Enter a title.", blank.Error);
        Assert.Equal("Enter a title.", spaces.Error);
        Assert.True(tab.Ok);
        Assert.Equal("", new CodeSnippetCatalog(tab.Value!).Find("\t")!.Body);
        Assert.Equal("The title 'Work' already exists.", duplicate.Error);
        Assert.Equal(["Work"], catalog.Snippets.Select(snippet => snippet.Title));
        Assert.Equal("hello", catalog.Snippets[0].Body);
        Assert.True(quote.Ok);
        Assert.Equal("The title 'it's' already exists.", quoteAgain.Error);
        Assert.True(added.Ok);
        Assert.Equal(["Work", "b"], added.Value!.Select(snippet => snippet.Title));
        Assert.Equal(" ", added.Value![1].Language);
        Assert.Equal("", added.Value![1].Body);
    }

    [Fact]
    public void Replace_keeps_place_and_remove_drops_one()
    {
        var catalog = Catalog(("a", "", "1"), ("b", "", "2"));

        var blank = catalog.Replace("a", "   ", "", "");
        var missing = catalog.Replace("gone", "c", "", "");
        var clash = catalog.Replace("a", "b", "", "");
        var replaced = catalog.Replace("a", "c", "C#", "3");
        var same = new CodeSnippetCatalog(replaced.Value!).Replace("c", "c", "C#", "3");
        var removed = new CodeSnippetCatalog(replaced.Value!).Remove("c");
        var removeMissing = catalog.Remove("gone");

        Assert.Equal("Enter a title.", blank.Error);
        Assert.Equal("That snippet is gone.", missing.Error);
        Assert.Equal("The title 'b' already exists.", clash.Error);
        Assert.Equal(["a", "b"], catalog.Snippets.Select(snippet => snippet.Title));
        Assert.True(replaced.Ok);
        Assert.Equal(["c", "b"], replaced.Value!.Select(snippet => snippet.Title));
        Assert.Equal("3", replaced.Value![0].Body);
        Assert.True(same.Ok);
        Assert.True(removed.Ok);
        Assert.Equal(["b"], removed.Value!.Select(snippet => snippet.Title));
        Assert.Equal("That snippet is gone.", removeMissing.Error);
    }

    [Fact]
    public void Constructor_and_search_follow_the_saved_rules()
    {
        var loaded = new CodeSnippetCatalog(
        [
            new CodeSnippet { Title = "Work", Language = "C#", Body = "first" },
            new CodeSnippet { Title = "Work", Language = "SQL", Body = "second" },
            new CodeSnippet { Title = "   ", Language = "x", Body = "blank" },
            null!,
            new CodeSnippet { Title = null!, Language = null!, Body = null! }
        ]);
        var catalog = Catalog(
            ("Toolkit", "text", "alpha"),
            ("Host", "MyToolkitHost", "beta"),
            ("Notes", "plain", "notepad Toolkit"),
            ("Other", "plain", "gamma"));

        Assert.Equal(["Work"], loaded.Snippets.Select(snippet => snippet.Title));
        Assert.Equal("first", loaded.Find("Work")!.Body);
        Assert.Empty(new CodeSnippetCatalog(null).Snippets);
        Assert.Equal(["Toolkit", "Host", "Notes"], catalog.Search("tool").Select(snippet => snippet.Title));
        Assert.Equal(["Toolkit", "Host", "Notes", "Other"], catalog.Search("").Select(snippet => snippet.Title));
        Assert.Empty(catalog.Search(" tool"));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj -v q`

Expected: FAIL because `CodeSnippet` and `CodeSnippetCatalog` are missing.

- [ ] **Step 3: Write the implementation**

Create `src/Toolkit.Core/CodeSnippet.cs`:

```csharp
namespace Toolkit.Core;

public sealed class CodeSnippet
{
    public string Title { get; set; } = "";
    public string Language { get; set; } = "";
    public string Body { get; set; } = "";
}
```

Create `src/Toolkit.Core/CodeSnippetCatalog.cs`:

```csharp
namespace Toolkit.Core;

public sealed class CodeSnippetCatalog
{
    private readonly List<CodeSnippet> _snippets;

    public CodeSnippetCatalog(IReadOnlyList<CodeSnippet>? snippets)
    {
        _snippets = [];
        if (snippets is null)
            return;

        foreach (var snippet in snippets)
        {
            if (snippet is null)
                continue;

            var title = snippet.Title ?? "";
            if (IsBlank(title))
                continue;
            if (_snippets.Any(existing => string.Equals(existing.Title, title, StringComparison.Ordinal)))
                continue;

            _snippets.Add(new CodeSnippet
            {
                Title = title,
                Language = snippet.Language ?? "",
                Body = snippet.Body ?? ""
            });
        }
    }

    public IReadOnlyList<CodeSnippet> Snippets => _snippets;

    public CodeSnippet? Find(string title)
    {
        var index = IndexOf(title);
        return index < 0 ? null : Copy(_snippets[index]);
    }

    public IReadOnlyList<CodeSnippet> Search(string search)
    {
        if (search.Length == 0)
            return _snippets.Select(Copy).ToList();

        return _snippets
            .Where(snippet =>
                snippet.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                snippet.Language.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                snippet.Body.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(Copy)
            .ToList();
    }

    public CoreResult<IReadOnlyList<CodeSnippet>> Add(string title, string language, string body)
    {
        if (IsBlank(title))
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail("Enter a title.");
        if (_snippets.Any(snippet => string.Equals(snippet.Title, title, StringComparison.Ordinal)))
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail($"The title '{title}' already exists.");

        var next = _snippets.Select(Copy).ToList();
        next.Add(new CodeSnippet { Title = title, Language = language, Body = body });
        return CoreResult<IReadOnlyList<CodeSnippet>>.Success(next);
    }

    public CoreResult<IReadOnlyList<CodeSnippet>> Replace(string originalTitle, string title, string language, string body)
    {
        if (IsBlank(title))
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail("Enter a title.");

        var index = IndexOf(originalTitle);
        if (index < 0)
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail("That snippet is gone.");

        for (var i = 0; i < _snippets.Count; i++)
        {
            if (i != index && string.Equals(_snippets[i].Title, title, StringComparison.Ordinal))
                return CoreResult<IReadOnlyList<CodeSnippet>>.Fail($"The title '{title}' already exists.");
        }

        var next = _snippets.Select(Copy).ToList();
        next[index] = new CodeSnippet { Title = title, Language = language, Body = body };
        return CoreResult<IReadOnlyList<CodeSnippet>>.Success(next);
    }

    public CoreResult<IReadOnlyList<CodeSnippet>> Remove(string originalTitle)
    {
        var index = IndexOf(originalTitle);
        if (index < 0)
            return CoreResult<IReadOnlyList<CodeSnippet>>.Fail("That snippet is gone.");

        var next = _snippets.Select(Copy).ToList();
        next.RemoveAt(index);
        return CoreResult<IReadOnlyList<CodeSnippet>>.Success(next);
    }

    private int IndexOf(string title)
    {
        for (var i = 0; i < _snippets.Count; i++)
        {
            if (string.Equals(_snippets[i].Title, title, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private static bool IsBlank(string title) => title.All(ch => ch == ' ');

    private static CodeSnippet Copy(CodeSnippet snippet) =>
        new() { Title = snippet.Title, Language = snippet.Language, Body = snippet.Body };
}
```

In `SettingsDocument`, add after `Notes`:

```csharp
public List<CodeSnippet> CodeSnippets { get; set; } = new();
```

In `FromJson`, after the notes null coalescing block:

```csharp
document.CodeSnippets ??= new List<CodeSnippet>();
document.CodeSnippets.RemoveAll(snippet => snippet is null);
foreach (var snippet in document.CodeSnippets)
{
    snippet.Title ??= "";
    snippet.Language ??= "";
    snippet.Body ??= "";
}
```

`FromJson` does not drop a blank title or a duplicate. The catalog constructor does that when the tool starts.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/CodeSnippet.cs src/Toolkit.Core/CodeSnippetCatalog.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/CodeSnippetCatalogTests.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: add code snippet catalog"
```

Do not stage the plan file.

---

### Task 2: Code Snippets view

**Files:**
- Create: `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsToolModule.cs`
- Create: `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsViewModel.cs`
- Create: `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsView.xaml`
- Create: `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `CodeSnippetCatalog`, `SettingsDocument.CodeSnippets`, `ISettingsStore`
- Produces: sidebar module `code-snippets` / `Code Snippets`

- [ ] **Step 1: Implement the view model and view**

Create `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsViewModel.cs`:

```csharp
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.CodeSnippets;

public sealed class CodeSnippetsViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private CodeSnippetCatalog _catalog;
    private string _search = "";
    private string _title = "";
    private string _language = "";
    private string _body = "";
    private string? _original;
    private string? _selected;
    private IReadOnlyList<string> _titles;

    public CodeSnippetsViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _catalog = new CodeSnippetCatalog(settings.CodeSnippets);
        _titles = TitlesFor("");
        AddCommand = new RelayCommand(Add, OnError);
        SaveCommand = new RelayCommand(SaveSnippet, OnError);
        CopyCommand = new RelayCommand(Copy, OnError);
    }

    public string Search
    {
        get => _search;
        set
        {
            if (!Set(ref _search, value))
                return;
            RefreshTitles();
        }
    }

    public string Title { get => _title; set => Set(ref _title, value); }
    public string Language { get => _language; set => Set(ref _language, value); }
    public string Body { get => _body; set => Set(ref _body, value); }
    public IReadOnlyList<string> Titles { get => _titles; private set => Set(ref _titles, value); }
    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CopyCommand { get; }

    public string? SelectedTitle
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value))
                return;
            if (value is null)
                return;
            var snippet = _catalog.Find(value);
            if (snippet is null)
                return;
            _original = value;
            Title = snippet.Title;
            Language = snippet.Language;
            Body = snippet.Body;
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
        if (_original is null)
        {
            Status = "Select a snippet.";
            return;
        }

        var snippet = _catalog.Find(_original);
        if (snippet is null)
        {
            Status = "That snippet is gone.";
            return;
        }

        System.Windows.Clipboard.SetText(snippet.Body);
        Status = "Copied.";
    }

    private void Add()
    {
        var result = _catalog.Add(Title, Language, Body);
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

        var result = _catalog.Replace(_original, Title, Language, Body);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Apply(result.Value!, "Saved.");
    }

    private void Apply(IReadOnlyList<CodeSnippet> snippets, string status)
    {
        _catalog = new CodeSnippetCatalog(snippets);
        _store.Current.CodeSnippets = snippets.ToList();
        RefreshTitles();
        SelectedTitle = null;
        _original = null;
        Title = "";
        Language = "";
        Body = "";
        Status = status;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void RefreshTitles()
    {
        Titles = TitlesFor(Search);
        if (_selected is not null && !Titles.Contains(_selected))
            SelectedTitle = null;
    }

    private IReadOnlyList<string> TitlesFor(string search) =>
        _catalog.Search(search).Select(snippet => snippet.Title).ToList();

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.CodeSnippets.CodeSnippetsView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top">
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <TextBlock Text="Search" VerticalAlignment="Center" />
        <TextBox Width="240" Margin="8,0,8,0" Text="{Binding Search, UpdateSourceTrigger=PropertyChanged}" />
        <Button Content="Copy" Command="{Binding CopyCommand}" />
      </StackPanel>
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <TextBlock Text="Title" VerticalAlignment="Center" />
        <TextBox Width="180" Margin="8,0,8,0" Text="{Binding Title, UpdateSourceTrigger=PropertyChanged}" />
        <TextBlock Text="Language" VerticalAlignment="Center" />
        <TextBox Width="120" Margin="8,0,8,0" Text="{Binding Language, UpdateSourceTrigger=PropertyChanged}" />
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

Create `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.CodeSnippets;

public partial class CodeSnippetsView : UserControl
{
    private readonly CodeSnippetsViewModel _model;

    public CodeSnippetsView(CodeSnippetsViewModel model)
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
            "Code Snippets",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Delete();
    }
}
```

Create `src/Toolkit.App/Tools/CodeSnippets/CodeSnippetsToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.CodeSnippets;

public sealed class CodeSnippetsToolModule : IToolModule
{
    public string Id => "code-snippets";
    public string Title => "Code Snippets";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new CodeSnippetsView(new CodeSnippetsViewModel(settings, store));
}
```

`MainWindow`: add `using Toolkit.App.Tools.CodeSnippets;` and register `new CodeSnippetsToolModule()` after `new ClipboardToolModule(...)`. Leave Text Expander unchanged.

Search, Title, and Language have no Enter binding. The body TextBox uses `AcceptsReturn="True"`.

- [ ] **Step 2: Build and test**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`
Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 3: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/CodeSnippets src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the code snippets view"
```

Do not stage the plan file.

---

### Task 3: Manual check

**Files:**
- Check the running app. Do not add a project or package.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 2: Check the window**

Run `dotnet run --project src/Toolkit.App`. Drive the real window.

- Select Code Snippets.
- Add title `Work`, language `C#`, and a two-line body. The list shows `Work` and the status is `Added.`
- Search `C#` and confirm `Work` stays.
- Select `Work` and Copy. The status is `Copied.`
- Change the body and Save. The status is `Saved.`
- Add `Work` again. The status is `The title 'Work' already exists.` and the list still has one title.
- Close, launch again, and confirm Code Snippets is selected with `Work` in the list. The editor is empty.
- Select `Work`, choose Delete, and decline. The snippet stays.
- Delete again and confirm. The list is empty and the status is `Deleted.`
- Do not commit `toolkit-settings.json`.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix with message `fix: correct the code snippets manual check`.
