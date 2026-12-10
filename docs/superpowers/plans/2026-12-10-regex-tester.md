# Regex Tester Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that runs one regular expression against one subject and colors the matches in the text.

**Architecture:** `RegexService` in `Toolkit.Core` returns matches and groups as a `CoreResult`. `Toolkit.App` adds a fifth module. The view model owns the pattern, flags, and match list. The view owns the AvalonEdit document and paints yellow backgrounds from that list.

**Tech Stack:** C# on .NET 10, WPF, AvalonEdit (already referenced), xUnit, `System.Text.RegularExpressions`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns the match. `Toolkit.App` owns the view.
- The subject is an AvalonEdit document. Match spans are colored there. There is no new package.
- The view model does not reference AvalonEdit.
- A pattern library and replace stay out.
- The assembly version stays `0.1.0`.
- Sidebar entry `regex` / Regex Tester, after Timestamp Converter.
- One pattern, one subject, and three flags: Ignore case, Multiline, and Singleline.
- Colored non-empty match spans, and a list of matches and capture groups.
- A one-second match timeout.
- Regex options other than CultureInvariant, IgnoreCase, Multiline, and Singleline stay out.
- The subject text is not saved.
- Group 0 is omitted. A named group keeps its name. A numbered group uses its number as the name, such as `1`.
- Every change to the pattern, the subject, or a flag runs the test immediately. There is no Convert button.
- The pattern is trimmed. The subject is not trimmed.
- `Regex.Matches` supplies the matches. A zero-length match is listed and is not colored. Every other match span gets a yellow background.
- An empty pattern does not construct a `Regex`.
- A success with matches shows `1 match.` or `N matches.` A success with none shows `No matches.`
- A success saves `lastRegexPattern` and the three flags. A failure does not save.
- The next visit restores the pattern and the three flags. The subject, list, and highlights start empty.
- Empty or whitespace pattern: `Enter a pattern.`
- An invalid pattern uses the `RegexParseException` message. `(` fails with `parsing "(" - Not enough )'s.`
- Match longer than one second: `Regex match timed out.`
- A failure clears the match list and the highlights.
- A success that cannot be saved shows `Settings could not be saved.`
- The view catches a coloring failure, leaves the subject uncolored, and keeps the window open.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks.

## File structure

- Modify: `src/Toolkit.Core/SettingsDocument.cs` — add the pattern and three flags.
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` — round-trip and null pattern.
- Create: `src/Toolkit.Core/RegexModels.cs` — `RegexGroup`, `RegexMatch`, and `RegexTest`.
- Create: `src/Toolkit.Core/RegexService.cs` — `Test`.
- Create: `tests/Toolkit.Core.Tests/RegexServiceTests.cs` — the spec cases.
- Create: `src/Toolkit.App/Tools/Regex/RegexToolModule.cs` — registers the tool.
- Create: `src/Toolkit.App/Tools/Regex/RegexViewModel.cs` — live test, status, and save.
- Create: `src/Toolkit.App/Tools/Regex/RegexView.xaml` — pattern, flags, editor, list.
- Create: `src/Toolkit.App/Tools/Regex/RegexView.xaml.cs` — subject transfer and yellow spans.
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register the module fifth.

---

### Task 1: Regex settings

**Files:**
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Test: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `SettingsDocument.FromJson` and `ToJson`.
- Produces: `LastRegexPattern` (`string`, default `""`), `RegexIgnoreCase`, `RegexMultiline`, and `RegexSingleline` (`bool`, default `false`). `FromJson` changes a null `lastRegexPattern` to `""`.

- [ ] **Step 1: Write the failing test**

Add this test to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Regex_settings_round_trip_and_null_pattern_loads_empty()
{
    var document = new SettingsDocument
    {
        LastRegexPattern = @"(\w+)",
        RegexIgnoreCase = true,
        RegexMultiline = true,
        RegexSingleline = false
    };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastRegexPattern":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal(@"(\w+)", loaded.Value!.LastRegexPattern);
    Assert.True(loaded.Value.RegexIgnoreCase);
    Assert.True(loaded.Value.RegexMultiline);
    Assert.False(loaded.Value.RegexSingleline);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastRegexPattern);
    Assert.False(missing.Value.RegexIgnoreCase);
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests --filter Regex_settings_round_trip_and_null_pattern_loads_empty -v q`

Expected: FAIL because `LastRegexPattern` does not exist.

- [ ] **Step 3: Add the properties and the null load**

In `src/Toolkit.Core/SettingsDocument.cs`, after `LastTimestamp`:

```csharp
public string LastRegexPattern { get; set; } = "";
public bool RegexIgnoreCase { get; set; }
public bool RegexMultiline { get; set; }
public bool RegexSingleline { get; set; }
```

Inside `FromJson`, after `document.LastTimestamp ??= "";`:

```csharp
document.LastRegexPattern ??= "";
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test tests/Toolkit.Core.Tests --filter Regex_settings_round_trip_and_null_pattern_loads_empty -v q`

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git commit -m "feat: remember the last regex pattern"
```

---

### Task 2: Regex service

**Files:**
- Create: `src/Toolkit.Core/RegexModels.cs`
- Create: `src/Toolkit.Core/RegexService.cs`
- Test: `tests/Toolkit.Core.Tests/RegexServiceTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>.Success` and `CoreResult<T>.Fail`.
- Produces:

```csharp
public sealed record RegexGroup(string Name, string Value, int Index, int Length);
public sealed record RegexMatch(int Index, int Length, string Value, IReadOnlyList<RegexGroup> Groups);
public sealed record RegexTest(IReadOnlyList<RegexMatch> Matches);

public static class RegexService
{
    public static CoreResult<RegexTest> Test(string pattern, string text, bool ignoreCase, bool multiline, bool singleline);
}
```

- [ ] **Step 1: Write the failing tests**

Create `tests/Toolkit.Core.Tests/RegexServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class RegexServiceTests
{
    [Fact]
    public void Word_pattern_returns_two_matches_and_group_1()
    {
        var result = RegexService.Test(@"(\w+)", "ab cd", false, false, false);

        Assert.True(result.Ok);
        Assert.Equal(2, result.Value!.Matches.Count);
        Assert.Equal(0, result.Value.Matches[0].Index);
        Assert.Equal(2, result.Value.Matches[0].Length);
        Assert.Equal("ab", result.Value.Matches[0].Value);
        Assert.Equal("1", result.Value.Matches[0].Groups[0].Name);
        Assert.Equal("ab", result.Value.Matches[0].Groups[0].Value);
        Assert.Equal(3, result.Value.Matches[1].Index);
        Assert.Equal(2, result.Value.Matches[1].Length);
        Assert.Equal("cd", result.Value.Matches[1].Value);
        Assert.Equal("cd", result.Value.Matches[1].Groups[0].Value);
    }

    [Fact]
    public void Named_group_keeps_its_name()
    {
        var result = RegexService.Test(@"(?<word>\w+)", "ab", false, false, false);

        Assert.True(result.Ok);
        var group = Assert.Single(result.Value!.Matches[0].Groups);
        Assert.Equal("word", group.Name);
        Assert.Equal("ab", group.Value);
        Assert.Equal(0, group.Index);
        Assert.Equal(2, group.Length);
    }

    [Fact]
    public void Ignore_case_matches_different_case()
    {
        var off = RegexService.Test("ab", "AB", false, false, false);
        var on = RegexService.Test("ab", "AB", true, false, false);

        Assert.True(off.Ok);
        Assert.Empty(off.Value!.Matches);
        Assert.True(on.Ok);
        Assert.Equal("AB", on.Value!.Matches[0].Value);
    }

    [Fact]
    public void Multiline_matches_after_a_newline()
    {
        var text = "a\nb";
        var off = RegexService.Test("^b", text, false, false, false);
        var on = RegexService.Test("^b", text, false, true, false);

        Assert.True(off.Ok);
        Assert.Empty(off.Value!.Matches);
        Assert.True(on.Ok);
        Assert.Equal(2, on.Value!.Matches[0].Index);
        Assert.Equal(1, on.Value.Matches[0].Length);
    }

    [Fact]
    public void Singleline_lets_dot_match_a_newline()
    {
        var text = "a\nb";
        var off = RegexService.Test("a.b", text, false, false, false);
        var on = RegexService.Test("a.b", text, false, false, true);

        Assert.True(off.Ok);
        Assert.Empty(off.Value!.Matches);
        Assert.True(on.Ok);
        Assert.Single(on.Value!.Matches);
    }

    [Fact]
    public void Zero_length_match_is_listed()
    {
        var result = RegexService.Test("(?=a)", "a", false, false, false);

        Assert.True(result.Ok);
        Assert.Equal(0, result.Value!.Matches[0].Index);
        Assert.Equal(0, result.Value.Matches[0].Length);
        Assert.Equal("", result.Value.Matches[0].Value);
    }

    [Fact]
    public void Unmatched_pattern_succeeds_with_no_matches()
    {
        var result = RegexService.Test("z", "ab", false, false, false);

        Assert.True(result.Ok);
        Assert.Empty(result.Value!.Matches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_pattern_asks_for_a_pattern(string pattern)
    {
        var result = RegexService.Test(pattern, "ab", false, false, false);

        Assert.False(result.Ok);
        Assert.Equal("Enter a pattern.", result.Error);
    }

    [Fact]
    public void Unclosed_group_uses_the_parser_message()
    {
        var result = RegexService.Test("(", "ab", false, false, false);

        Assert.False(result.Ok);
        Assert.Equal("parsing \"(\" - Not enough )'s.", result.Error);
    }

    [Fact]
    public void Catastrophic_pattern_times_out()
    {
        var result = RegexService.Test("(a+)+$", new string('a', 28) + "!", false, false, false);

        Assert.False(result.Ok);
        Assert.Equal("Regex match timed out.", result.Error);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests --filter RegexServiceTests -v q`

Expected: FAIL because `RegexService` does not exist.

- [ ] **Step 3: Write the service**

Create `src/Toolkit.Core/RegexModels.cs`:

```csharp
namespace Toolkit.Core;

public sealed record RegexGroup(string Name, string Value, int Index, int Length);

public sealed record RegexMatch(int Index, int Length, string Value, IReadOnlyList<RegexGroup> Groups);

public sealed record RegexTest(IReadOnlyList<RegexMatch> Matches);
```

Create `src/Toolkit.Core/RegexService.cs`:

```csharp
using System.Text.RegularExpressions;

namespace Toolkit.Core;

public static class RegexService
{
    public static CoreResult<RegexTest> Test(string pattern, string text, bool ignoreCase, bool multiline, bool singleline)
    {
        var trimmed = pattern.Trim();
        if (trimmed.Length == 0)
            return CoreResult<RegexTest>.Fail("Enter a pattern.");

        var options = RegexOptions.CultureInvariant;
        if (ignoreCase)
            options |= RegexOptions.IgnoreCase;
        if (multiline)
            options |= RegexOptions.Multiline;
        if (singleline)
            options |= RegexOptions.Singleline;

        try
        {
            var regex = new Regex(trimmed, options, TimeSpan.FromSeconds(1));
            var matches = new List<RegexMatch>();
            foreach (Match match in regex.Matches(text))
            {
                var groups = new List<RegexGroup>();
                for (var i = 1; i < match.Groups.Count; i++)
                {
                    var group = match.Groups[i];
                    if (!group.Success)
                        continue;
                    groups.Add(new RegexGroup(regex.GroupNameFromNumber(i), group.Value, group.Index, group.Length));
                }

                matches.Add(new RegexMatch(match.Index, match.Length, match.Value, groups));
            }

            return CoreResult<RegexTest>.Success(new RegexTest(matches));
        }
        catch (RegexParseException ex)
        {
            return CoreResult<RegexTest>.Fail(ex.Message);
        }
        catch (RegexMatchTimeoutException)
        {
            return CoreResult<RegexTest>.Fail("Regex match timed out.");
        }
    }
}
```

The loop starts at group 1, so group 0 is omitted. `GroupNameFromNumber` returns `word` for `(?<word>...)` and `1` for the first numbered group. A group that did not participate is skipped. The timeout test takes about one second.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests --filter RegexServiceTests -v q`

Expected: PASS. Then run `dotnet test Toolkit.sln -v q`. Expected: the previous suite plus these tests, no failures.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/RegexModels.cs src/Toolkit.Core/RegexService.cs tests/Toolkit.Core.Tests/RegexServiceTests.cs
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git commit -m "feat: add regex match testing"
```

---

### Task 3: Regex view

**Files:**
- Create: `src/Toolkit.App/Tools/Regex/RegexToolModule.cs`
- Create: `src/Toolkit.App/Tools/Regex/RegexViewModel.cs`
- Create: `src/Toolkit.App/Tools/Regex/RegexView.xaml`
- Create: `src/Toolkit.App/Tools/Regex/RegexView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `RegexService.Test`, `RegexMatch`, `SettingsDocument.LastRegexPattern`, `RegexIgnoreCase`, `RegexMultiline`, `RegexSingleline`, `ISettingsStore.Save`, `ViewModelBase`.
- Produces: `RegexToolModule` with id `regex` and title `Regex Tester`, registered after `TimestampToolModule`. `RegexViewModel.Matches` is the current match list. `Subject` is not written to settings.

- [ ] **Step 1: Add the module, view model, and view**

Create `src/Toolkit.App/Tools/Regex/RegexToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Regex;

public sealed class RegexToolModule : IToolModule
{
    public string Id => "regex";
    public string Title => "Regex Tester";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new RegexView(new RegexViewModel(settings, store));
}
```

Create `src/Toolkit.App/Tools/Regex/RegexViewModel.cs`:

```csharp
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Regex;

public sealed class RegexViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private string _pattern;
    private string _subject = "";
    private bool _ignoreCase;
    private bool _multiline;
    private bool _singleline;
    private IReadOnlyList<RegexMatch> _matches = [];

    public RegexViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _pattern = settings.LastRegexPattern;
        _ignoreCase = settings.RegexIgnoreCase;
        _multiline = settings.RegexMultiline;
        _singleline = settings.RegexSingleline;
    }

    public string Pattern
    {
        get => _pattern;
        set
        {
            if (Set(ref _pattern, value))
                Retest();
        }
    }

    public string Subject
    {
        get => _subject;
        set
        {
            if (Set(ref _subject, value))
                Retest();
        }
    }

    public bool IgnoreCase
    {
        get => _ignoreCase;
        set
        {
            if (Set(ref _ignoreCase, value))
                Retest();
        }
    }

    public bool Multiline
    {
        get => _multiline;
        set
        {
            if (Set(ref _multiline, value))
                Retest();
        }
    }

    public bool Singleline
    {
        get => _singleline;
        set
        {
            if (Set(ref _singleline, value))
                Retest();
        }
    }

    public IReadOnlyList<RegexMatch> Matches
    {
        get => _matches;
        private set => Set(ref _matches, value);
    }

    private void Retest()
    {
        var result = RegexService.Test(Pattern, Subject, IgnoreCase, Multiline, Singleline);
        if (!result.Ok)
        {
            Matches = [];
            Status = result.Error!;
            return;
        }

        var matches = result.Value!.Matches;
        Status = matches.Count switch
        {
            0 => "No matches.",
            1 => "1 match.",
            _ => $"{matches.Count} matches."
        };
        _store.Current.LastRegexPattern = Pattern.Trim();
        _store.Current.RegexIgnoreCase = IgnoreCase;
        _store.Current.RegexMultiline = Multiline;
        _store.Current.RegexSingleline = Singleline;
        if (!_store.Save())
            Status = "Settings could not be saved.";
        Matches = matches;
    }
}
```

The constructor assigns the restored pattern and the three flags to the fields and does not call `Retest`. `Matches` stays empty and `Status` stays empty until the user changes the pattern, the subject, or a flag. Those setters still call `Retest`. A failed test returns before the settings are written, and it replaces `Matches` with an empty list. A success sets `Status` to the match-count text, or to `Settings could not be saved.` when the save fails, and only then assigns `Matches`. That order lets a coloring failure replace the status and leave it there. `Subject` starts as `""` and is never assigned from settings.

Create `src/Toolkit.App/Tools/Regex/RegexView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Regex.RegexView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:avalon="http://icsharpcode.net/sharpdevelop/avalonedit">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="Pattern" VerticalAlignment="Center" />
      <TextBox Width="280" Margin="8,0,12,0" Text="{Binding Pattern, UpdateSourceTrigger=PropertyChanged}" />
      <CheckBox Content="Ignore case" IsChecked="{Binding IgnoreCase}" Margin="0,0,12,0" VerticalAlignment="Center" />
      <CheckBox Content="Multiline" IsChecked="{Binding Multiline}" Margin="0,0,12,0" VerticalAlignment="Center" />
      <CheckBox Content="Singleline" IsChecked="{Binding Singleline}" VerticalAlignment="Center" />
    </StackPanel>
    <avalon:TextEditor x:Name="SubjectEditor" DockPanel.Dock="Top" Height="220" FontFamily="Consolas" FontSize="14" />
    <ScrollViewer VerticalScrollBarVisibility="Auto">
      <ItemsControl ItemsSource="{Binding Matches}">
        <ItemsControl.ItemTemplate>
          <DataTemplate>
            <StackPanel Margin="0,4,0,0">
              <TextBlock>
                <Run Text="{Binding Index, Mode=OneWay}" />
                <Run Text=", " />
                <Run Text="{Binding Length, Mode=OneWay}" />
                <Run Text=": " />
                <Run Text="{Binding Value, Mode=OneWay}" />
              </TextBlock>
              <ItemsControl ItemsSource="{Binding Groups}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate>
                    <TextBlock Margin="16,0,0,0">
                      <Run Text="{Binding Name, Mode=OneWay}" />
                      <Run Text=": " />
                      <Run Text="{Binding Value, Mode=OneWay}" />
                    </TextBlock>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
          </DataTemplate>
        </ItemsControl.ItemTemplate>
      </ItemsControl>
    </ScrollViewer>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Regex/RegexView.xaml.cs`:

```csharp
using System.Windows.Controls;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Toolkit.Core;

namespace Toolkit.App.Tools.Regex;

public partial class RegexView : UserControl
{
    private readonly RegexViewModel _model;
    private readonly MatchColorizer _colorizer = new();

    public RegexView(RegexViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        SubjectEditor.TextArea.TextView.LineTransformers.Add(_colorizer);
        SubjectEditor.TextChanged += SubjectEditor_TextChanged;
        _model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(RegexViewModel.Matches))
                ApplyHighlights();
        };
        ApplyHighlights();
    }

    private void SubjectEditor_TextChanged(object? sender, EventArgs e)
    {
        _model.Subject = SubjectEditor.Text;
    }

    private void ApplyHighlights()
    {
        try
        {
            var textView = SubjectEditor.TextArea.TextView;
            _colorizer.Matches = _model.Matches;
            _colorizer.BeginColoring();
            RedrawSubject(textView);
            if (_colorizer.Failure is string message)
            {
                _colorizer.Matches = [];
                _colorizer.StopRecordingFailure();
                RedrawSubject(textView);
                _model.Status = message;
            }
        }
        catch (Exception ex)
        {
            _colorizer.Matches = [];
            _model.Status = ex.Message;
        }
    }

    private static void RedrawSubject(TextView textView)
    {
        textView.Redraw();
        if (textView.IsLoaded && textView.ActualHeight > 0)
            textView.EnsureVisualLines();
    }

    private sealed class MatchColorizer : DocumentColorizingTransformer
    {
        private bool _recordFailure = true;

        public IReadOnlyList<RegexMatch> Matches { get; set; } = [];

        public string? Failure { get; private set; }

        public void BeginColoring()
        {
            Failure = null;
            _recordFailure = true;
        }

        public void StopRecordingFailure() => _recordFailure = false;

        protected override void ColorizeLine(DocumentLine line)
        {
            try
            {
                foreach (var match in Matches)
                {
                    if (match.Length <= 0)
                        continue;
                    var start = Math.Max(match.Index, line.Offset);
                    var end = Math.Min(match.Index + match.Length, line.EndOffset);
                    if (start >= end)
                        continue;
                    ChangeLinePart(start, end, element => element.TextRunProperties.SetBackgroundBrush(Brushes.Yellow));
                }
            }
            catch (Exception ex)
            {
                if (_recordFailure)
                    Failure = ex.Message;
            }
        }
    }
}
```

`SubjectEditor_TextChanged` copies the editor text into `Subject`. That retest sets the status, then raises `Matches`, and the property handler colors the document. A zero-length match is skipped. `ColorizeLine` catches a coloring exception, records the message, and returns without coloring that line. `Redraw` only invalidates visual lines, so when the editor is loaded and has height, `EnsureVisualLines` builds them and runs the colorizer before the recorded failure is read. A recorded failure clears the colorizer match list, stops recording, redraws once more so the subject is uncolored, and sets `Status` to that message. The second redraw does not record another failure. An exception from `Redraw` or `EnsureVisualLines` still clears the colorizer match list and sets `Status` to that message.

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Regex;` and register the module after `TimestampToolModule`:

```csharp
_modules =
[
    new HashToolModule(),
    new FormatterToolModule(),
    new SubnetToolModule(),
    new TimestampToolModule(),
    new RegexToolModule()
];
```

- [ ] **Step 2: Build the app**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: Build succeeded. 0 Error(s).

- [ ] **Step 3: Run the full test suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS. No skipped tests.

- [ ] **Step 4: Commit**

```powershell
git add src/Toolkit.App/Tools/Regex src/Toolkit.App/MainWindow.xaml.cs
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git commit -m "feat: add the regex tester view"
```

---

### Task 4: Manual check

**Files:**
- Modify: none, unless a check fails.

**Interfaces:**
- Consumes: the regex view from Task 3.
- Produces: a checked running app. No commit when every check passes.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS. No skipped tests.

- [ ] **Step 2: Check the running app**

Run: `dotnet run --project src/Toolkit.App`

Switch to Regex Tester if it is not already selected. The sidebar order is Hash & Encoding, Formatter, Subnet Calculator, Timestamp Converter, Regex Tester.

- Type pattern `(\w+)` and subject `ab cd`. The subject shows two yellow spans, over `ab` and `cd`. The list shows group `1` for each match. Status is `2 matches.`
- Turn on Ignore case. Close the app and run it again. Regex Tester is selected, the pattern is `(\w+)`, Ignore case is checked, and the subject, match list, and highlights are empty.

- [ ] **Step 3: Commit only a fix**

If a check required a code change, commit that fix:

```powershell
git add src tests
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git commit -m "fix: correct the regex tester manual check"
```

If every check passed, do not create a commit.
