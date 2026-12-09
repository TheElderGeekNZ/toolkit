# Timestamp Converter Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that turns one pasted log or API timestamp into Unix seconds, Unix milliseconds, ISO-8601 UTC, and ISO-8601 local time.

**Architecture:** `TimestampService` in `Toolkit.Core` parses one string into a `TimestampSet` and returns expected failures as `CoreResult` values. `Toolkit.App` adds a fourth module whose view model calls that service, copies result rows, and saves `lastTimestamp` beside the existing settings.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Text.Json`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns the conversion. `Toolkit.App` owns the view.
- One paste box detects the input. There is no kind dropdown and there are no linked edit fields.
- A successful conversion saves `lastTimestamp` and restores that text on the next visit. Results stay empty until the user runs Convert.
- No new packages. The assembly version stays `0.1.0`.
- Sidebar entry `timestamp` / Timestamp Converter, after Subnet Calculator.
- Unix seconds, Unix milliseconds, and ISO-8601 input.
- Four results: Unix seconds, Unix milliseconds, ISO-8601 UTC, and ISO-8601 local.
- Convert, Now, Copy, and Enter.
- Windows FILETIME, .NET ticks, custom format strings, time zones other than UTC and the current local offset, a history list, and the rest of the backlog stay out.
- `Convert` reports expected failures as `CoreResult` values. `Now` uses `DateTimeOffset.UtcNow` and returns a set. The view does not format dates.
- JSON uses the existing camelCase options, so the property is `lastTimestamp`. A null stored value loads as `""`.
- Numeric input is an optional leading `-` followed only by ASCII digits `0` through `9`. The minus sign does not count toward the length. Leading zeros count toward the length and do not change the numeric value. A leading `+`, or a lone `-`, is not numeric.
- 1 to 10 digits are Unix seconds. 13 digits are Unix milliseconds. Any other digit length fails.
- `Z` or a numeric offset is honored. A missing offset is UTC. A date with no time is midnight.
- Unix seconds and Unix milliseconds truncate toward zero.
- UTC text is `yyyy-MM-ddTHH:mm:ss.fffffffZ`. Local text is `yyyy-MM-ddTHH:mm:ss.fffffffzzz` at the current local offset.
- Empty or whitespace: `Enter a timestamp.`
- Wrong digit length or text that is not ISO-8601: `Enter Unix seconds, Unix milliseconds, or an ISO-8601 timestamp.`
- Instant outside year 1 through 9999: `That timestamp is outside the supported range.`
- A failure leaves the previous results and `lastTimestamp` unchanged.
- Copy success: `Copied.` Clipboard failure: `Could not copy.` Copy of an empty row leaves the status unchanged.
- Save success after Convert or Now: `Converted.` Save failure: `Settings could not be saved.`
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks.

## File structure

- Modify: `src/Toolkit.Core/SettingsDocument.cs` — add `LastTimestamp` and load a null as `""`.
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` — round-trip and null load.
- Create: `src/Toolkit.Core/TimestampSet.cs` — the four result values.
- Create: `src/Toolkit.Core/TimestampService.cs` — `Convert` and `Now`.
- Create: `tests/Toolkit.Core.Tests/TimestampServiceTests.cs` — the spec cases.
- Create: `src/Toolkit.App/Tools/Timestamp/TimestampToolModule.cs` — registers the tool.
- Create: `src/Toolkit.App/Tools/Timestamp/TimestampViewModel.cs` — convert, now, copy, and save.
- Create: `src/Toolkit.App/Tools/Timestamp/TimestampView.xaml` — input, buttons, four rows.
- Create: `src/Toolkit.App/Tools/Timestamp/TimestampView.xaml.cs` — copy click sets the row text, then runs the command.
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register the module fourth.

---

### Task 1: Last timestamp setting

**Files:**
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Test: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `SettingsDocument.FromJson` and `ToJson`.
- Produces: `SettingsDocument.LastTimestamp` (`string`, default `""`). `FromJson` changes a null `lastTimestamp` to `""`.

- [ ] **Step 1: Write the failing test**

Add this test to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Last_timestamp_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastTimestamp = "1700000000" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastTimestamp":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal("1700000000", loaded.Value!.LastTimestamp);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastTimestamp);
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests --filter Last_timestamp_round_trips_and_null_loads_empty -v q`

Expected: FAIL because `LastTimestamp` does not exist.

- [ ] **Step 3: Add the property and the null load**

In `src/Toolkit.Core/SettingsDocument.cs`, after `LastCidr`:

```csharp
public string LastTimestamp { get; set; } = "";
```

Inside `FromJson`, after `document.LastCidr ??= "";`:

```csharp
document.LastTimestamp ??= "";
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test tests/Toolkit.Core.Tests --filter Last_timestamp_round_trips_and_null_loads_empty -v q`

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git commit -m "feat: remember the last timestamp"
```

---

### Task 2: Timestamp service

**Files:**
- Create: `src/Toolkit.Core/TimestampSet.cs`
- Create: `src/Toolkit.Core/TimestampService.cs`
- Test: `tests/Toolkit.Core.Tests/TimestampServiceTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>.Success` and `CoreResult<T>.Fail`.
- Produces:

```csharp
public sealed record TimestampSet(long UnixSeconds, long UnixMilliseconds, string IsoUtc, string IsoLocal);

public static class TimestampService
{
    public static CoreResult<TimestampSet> Convert(string input);
    public static TimestampSet Now();
}
```

- [ ] **Step 1: Write the failing tests**

Create `tests/Toolkit.Core.Tests/TimestampServiceTests.cs`:

```csharp
using System.Globalization;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class TimestampServiceTests
{
    private const string Instant = "2023-11-14T22:13:20.0000000Z";

    [Theory]
    [InlineData("1700000000")]
    [InlineData("1700000000000")]
    [InlineData("2023-11-14T22:13:20Z")]
    [InlineData("2023-11-14T22:13:20")]
    [InlineData("2023-11-14T17:13:20-05:00")]
    public void Known_inputs_share_one_instant(string input)
    {
        var result = TimestampService.Convert(input);

        Assert.True(result.Ok);
        Assert.Equal(1700000000L, result.Value!.UnixSeconds);
        Assert.Equal(1700000000000L, result.Value.UnixMilliseconds);
        Assert.Equal(Instant, result.Value.IsoUtc);
        Assert.Equal(LocalText(Instant), result.Value.IsoLocal);
    }

    [Fact]
    public void Negative_one_second_is_before_the_epoch()
    {
        var result = TimestampService.Convert("-1");

        Assert.True(result.Ok);
        Assert.Equal(-1L, result.Value!.UnixSeconds);
        Assert.Equal(-1000L, result.Value.UnixMilliseconds);
        Assert.Equal("1969-12-31T23:59:59.0000000Z", result.Value.IsoUtc);
    }

    [Fact]
    public void Fractional_iso_truncates_unix_fields_toward_zero()
    {
        var result = TimestampService.Convert("2023-11-14T22:13:20.1234567Z");

        Assert.True(result.Ok);
        Assert.Equal(1700000000L, result.Value!.UnixSeconds);
        Assert.Equal(1700000000123L, result.Value.UnixMilliseconds);
        Assert.Equal("2023-11-14T22:13:20.1234567Z", result.Value.IsoUtc);
    }

    [Fact]
    public void Leading_zeros_count_and_keep_the_numeric_value()
    {
        var result = TimestampService.Convert("0000000001");

        Assert.True(result.Ok);
        Assert.Equal(1L, result.Value!.UnixSeconds);
        Assert.Equal(1000L, result.Value.UnixMilliseconds);
        Assert.Equal("1970-01-01T00:00:01.0000000Z", result.Value.IsoUtc);
    }

    [Fact]
    public void Zero_is_the_epoch()
    {
        var result = TimestampService.Convert("0");

        Assert.True(result.Ok);
        Assert.Equal(0L, result.Value!.UnixSeconds);
        Assert.Equal(0L, result.Value.UnixMilliseconds);
        Assert.Equal("1970-01-01T00:00:00.0000000Z", result.Value.IsoUtc);
    }

    [Fact]
    public void Date_only_is_midnight_utc()
    {
        var result = TimestampService.Convert("2023-11-14");

        Assert.True(result.Ok);
        Assert.Equal("2023-11-14T00:00:00.0000000Z", result.Value!.IsoUtc);
    }

    [Fact]
    public void Negative_milliseconds_keep_the_sign()
    {
        var result = TimestampService.Convert("-1700000000000");

        Assert.True(result.Ok);
        Assert.Equal(-1700000000L, result.Value!.UnixSeconds);
        Assert.Equal(-1700000000000L, result.Value.UnixMilliseconds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_input_asks_for_a_timestamp(string input)
    {
        var result = TimestampService.Convert(input);

        Assert.False(result.Ok);
        Assert.Equal("Enter a timestamp.", result.Error);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("abc")]
    [InlineData("+1700000000")]
    [InlineData("17000000000")]
    [InlineData("170000000000")]
    [InlineData("17000000000000")]
    [InlineData("253402300800")]
    public void Unrecognized_input_uses_the_format_message(string input)
    {
        var result = TimestampService.Convert(input);

        Assert.False(result.Ok);
        Assert.Equal("Enter Unix seconds, Unix milliseconds, or an ISO-8601 timestamp.", result.Error);
    }

    [Fact]
    public void Now_is_within_one_second_of_utc_now()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var set = TimestampService.Now();
        var after = DateTimeOffset.UtcNow.AddSeconds(1);
        var instant = DateTimeOffset.Parse(set.IsoUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        Assert.InRange(instant, before, after);
        Assert.Equal(instant.ToUnixTimeSeconds(), set.UnixSeconds);
        Assert.Equal(instant.ToUnixTimeMilliseconds(), set.UnixMilliseconds);
        Assert.Equal(LocalText(set.IsoUtc), set.IsoLocal);
    }

    private static string LocalText(string utc)
    {
        var instant = DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        var local = TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.Local);
        return local.ToString("yyyy-MM-ddTHH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests --filter TimestampServiceTests -v q`

Expected: FAIL because `TimestampService` does not exist.

- [ ] **Step 3: Write the service**

Create `src/Toolkit.Core/TimestampSet.cs`:

```csharp
namespace Toolkit.Core;

public sealed record TimestampSet(long UnixSeconds, long UnixMilliseconds, string IsoUtc, string IsoLocal);
```

Create `src/Toolkit.Core/TimestampService.cs`:

```csharp
using System.Globalization;
using System.Text.RegularExpressions;

namespace Toolkit.Core;

public static class TimestampService
{
    private const string EmptyMessage = "Enter a timestamp.";
    private const string UnrecognizedMessage = "Enter Unix seconds, Unix milliseconds, or an ISO-8601 timestamp.";
    private const string RangeMessage = "That timestamp is outside the supported range.";

    public static CoreResult<TimestampSet> Convert(string input)
    {
        var text = input.Trim();
        if (text.Length == 0)
            return CoreResult<TimestampSet>.Fail(EmptyMessage);

        if (TryDigits(text, out var negative, out var digits))
        {
            if (digits.Length is < 1 or > 10 && digits.Length != 13)
                return CoreResult<TimestampSet>.Fail(UnrecognizedMessage);
            if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var magnitude))
                return CoreResult<TimestampSet>.Fail(RangeMessage);
            var value = negative ? -magnitude : magnitude;
            try
            {
                var instant = digits.Length == 13
                    ? DateTimeOffset.FromUnixTimeMilliseconds(value)
                    : DateTimeOffset.FromUnixTimeSeconds(value);
                return CoreResult<TimestampSet>.Success(Format(instant));
            }
            catch (ArgumentOutOfRangeException)
            {
                return CoreResult<TimestampSet>.Fail(RangeMessage);
            }
        }

        if (!TryIso(text, out var parsed))
            return CoreResult<TimestampSet>.Fail(UnrecognizedMessage);
        return CoreResult<TimestampSet>.Success(Format(parsed));
    }

    public static TimestampSet Now() => Format(DateTimeOffset.UtcNow);

    private static bool TryDigits(string text, out bool negative, out string digits)
    {
        negative = false;
        digits = text;
        if (text.StartsWith('-'))
        {
            negative = true;
            digits = text[1..];
        }

        if (digits.Length == 0 || digits.Any(ch => ch is < '0' or > '9'))
        {
            digits = "";
            return false;
        }

        return true;
    }

    private static bool TryIso(string text, out DateTimeOffset instant)
    {
        if (HasZone(text))
        {
            return DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out instant);
        }

        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date))
        {
            instant = default;
            return false;
        }

        instant = new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Unspecified), TimeSpan.Zero);
        return true;
    }

    private static bool HasZone(string text) =>
        text.EndsWith('Z') || text.EndsWith('z') || Regex.IsMatch(text, @"[+-]\d{2}(?::?\d{2})?$");

    private static TimestampSet Format(DateTimeOffset instant)
    {
        var utc = instant.ToUniversalTime();
        var local = TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.Local);
        return new TimestampSet(
            utc.ToUnixTimeSeconds(),
            utc.ToUnixTimeMilliseconds(),
            utc.ToString("yyyy-MM-ddTHH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture),
            local.ToString("yyyy-MM-ddTHH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture));
    }
}
```

`-1700000000000` is 13 digits, so it is `-1700000000000` milliseconds. `253402300800` is 12 digits, so the length rule rejects it before the range check. `TryDigits` returns false for a lone `-` because the digit text is empty, and `Convert` then rejects it as ISO-8601. The `ArgumentOutOfRangeException` catch remains for a second or millisecond value `DateTimeOffset` cannot represent.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests --filter TimestampServiceTests -v q`

Expected: PASS. Then run `dotnet test Toolkit.sln -v q`. Expected: the previous suite plus these tests, no failures.

- [ ] **Step 5: Commit**

```powershell
git add src/Toolkit.Core/TimestampSet.cs src/Toolkit.Core/TimestampService.cs tests/Toolkit.Core.Tests/TimestampServiceTests.cs
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git commit -m "feat: add timestamp conversion"
```

---

### Task 3: Timestamp view

**Files:**
- Create: `src/Toolkit.App/Tools/Timestamp/TimestampToolModule.cs`
- Create: `src/Toolkit.App/Tools/Timestamp/TimestampViewModel.cs`
- Create: `src/Toolkit.App/Tools/Timestamp/TimestampView.xaml`
- Create: `src/Toolkit.App/Tools/Timestamp/TimestampView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `TimestampService.Convert`, `TimestampService.Now`, `TimestampSet`, `SettingsDocument.LastTimestamp`, `ISettingsStore.Save`, `RelayCommand`, `ViewModelBase`.
- Produces: `TimestampToolModule` with id `timestamp` and title `Timestamp Converter`, registered after `SubnetToolModule`.

- [ ] **Step 1: Add the module, view model, and view**

Create `src/Toolkit.App/Tools/Timestamp/TimestampToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Timestamp;

public sealed class TimestampToolModule : IToolModule
{
    public string Id => "timestamp";
    public string Title => "Timestamp Converter";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new TimestampView(new TimestampViewModel(settings, store));
}
```

Create `src/Toolkit.App/Tools/Timestamp/TimestampViewModel.cs`:

```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Timestamp;

public sealed class TimestampViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private string _input;
    private string _unixSeconds = "";
    private string _unixMilliseconds = "";
    private string _isoUtc = "";
    private string _isoLocal = "";

    public TimestampViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _input = settings.LastTimestamp;
        ConvertCommand = new RelayCommand(Convert, OnError);
        NowCommand = new RelayCommand(ShowNow, OnError);
        CopyCommand = new RelayCommand(CopySelected, OnError);
    }

    public string Input { get => _input; set => Set(ref _input, value); }
    public string UnixSeconds { get => _unixSeconds; private set => Set(ref _unixSeconds, value); }
    public string UnixMilliseconds { get => _unixMilliseconds; private set => Set(ref _unixMilliseconds, value); }
    public string IsoUtc { get => _isoUtc; private set => Set(ref _isoUtc, value); }
    public string IsoLocal { get => _isoLocal; private set => Set(ref _isoLocal, value); }
    public string? SelectedCopyText { get; set; }
    public ICommand ConvertCommand { get; }
    public ICommand NowCommand { get; }
    public ICommand CopyCommand { get; }

    private void Convert()
    {
        var result = TimestampService.Convert(Input);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        _store.Current.LastTimestamp = Input.Trim();
        Status = _store.Save() ? "Converted." : "Settings could not be saved.";
    }

    private void ShowNow()
    {
        var set = TimestampService.Now();
        Input = set.IsoUtc;
        Show(set);
        _store.Current.LastTimestamp = set.IsoUtc;
        Status = _store.Save() ? "Converted." : "Settings could not be saved.";
    }

    private void Show(TimestampSet set)
    {
        UnixSeconds = set.UnixSeconds.ToString(CultureInfo.InvariantCulture);
        UnixMilliseconds = set.UnixMilliseconds.ToString(CultureInfo.InvariantCulture);
        IsoUtc = set.IsoUtc;
        IsoLocal = set.IsoLocal;
    }

    private void CopySelected()
    {
        try
        {
            if (string.IsNullOrEmpty(SelectedCopyText))
                return;
            Clipboard.SetText(SelectedCopyText);
            Status = "Copied.";
        }
        catch (Exception)
        {
            Status = "Could not copy.";
        }
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

The result setters are private, so the result boxes bind `Mode=OneWay`. A failed `Convert` returns before `Show` and before `LastTimestamp` is written. `CopySelected` returns without changing `Status` when the row text is empty.

Create `src/Toolkit.App/Tools/Timestamp/TimestampView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Timestamp.TimestampView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="Timestamp" VerticalAlignment="Center" />
      <TextBox Width="360" Margin="8,0,8,0" Text="{Binding Input, UpdateSourceTrigger=PropertyChanged}">
        <TextBox.InputBindings>
          <KeyBinding Key="Enter" Command="{Binding ConvertCommand}" />
        </TextBox.InputBindings>
      </TextBox>
      <Button Content="Convert" Command="{Binding ConvertCommand}" Margin="0,0,8,0" />
      <Button Content="Now" Command="{Binding NowCommand}" />
    </StackPanel>
    <Grid DockPanel.Dock="Top">
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="160" />
        <ColumnDefinition Width="*" />
        <ColumnDefinition Width="Auto" />
      </Grid.ColumnDefinitions>
      <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
      </Grid.RowDefinitions>
      <TextBlock Text="Unix seconds" VerticalAlignment="Center" />
      <TextBox Grid.Column="1" IsReadOnly="True" Text="{Binding UnixSeconds, Mode=OneWay}" Margin="0,2" />
      <Button Grid.Column="2" Content="Copy" Margin="8,2,0,2" Click="CopyUnixSeconds_Click" />
      <TextBlock Grid.Row="1" Text="Unix milliseconds" VerticalAlignment="Center" />
      <TextBox Grid.Row="1" Grid.Column="1" IsReadOnly="True" Text="{Binding UnixMilliseconds, Mode=OneWay}" Margin="0,2" />
      <Button Grid.Row="1" Grid.Column="2" Content="Copy" Margin="8,2,0,2" Click="CopyUnixMilliseconds_Click" />
      <TextBlock Grid.Row="2" Text="UTC" VerticalAlignment="Center" />
      <TextBox Grid.Row="2" Grid.Column="1" IsReadOnly="True" Text="{Binding IsoUtc, Mode=OneWay}" Margin="0,2" />
      <Button Grid.Row="2" Grid.Column="2" Content="Copy" Margin="8,2,0,2" Click="CopyUtc_Click" />
      <TextBlock Grid.Row="3" Text="Local" VerticalAlignment="Center" />
      <TextBox Grid.Row="3" Grid.Column="1" IsReadOnly="True" Text="{Binding IsoLocal, Mode=OneWay}" Margin="0,2" />
      <Button Grid.Row="3" Grid.Column="2" Content="Copy" Margin="8,2,0,2" Click="CopyLocal_Click" />
    </Grid>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Timestamp/TimestampView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Timestamp;

public partial class TimestampView : UserControl
{
    private readonly TimestampViewModel _model;

    public TimestampView(TimestampViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void CopyUnixSeconds_Click(object sender, RoutedEventArgs e) => Copy(_model.UnixSeconds);

    private void CopyUnixMilliseconds_Click(object sender, RoutedEventArgs e) => Copy(_model.UnixMilliseconds);

    private void CopyUtc_Click(object sender, RoutedEventArgs e) => Copy(_model.IsoUtc);

    private void CopyLocal_Click(object sender, RoutedEventArgs e) => Copy(_model.IsoLocal);

    private void Copy(string text)
    {
        _model.SelectedCopyText = text;
        _model.CopyCommand.Execute(null);
    }
}
```

WPF raises `Click` before `Command`. These buttons use `Click` only. The handler writes `SelectedCopyText` and then executes `CopyCommand`.

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Timestamp;` and register the module after `SubnetToolModule`:

```csharp
_modules =
[
    new HashToolModule(),
    new FormatterToolModule(),
    new SubnetToolModule(),
    new TimestampToolModule()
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
git add src/Toolkit.App/Tools/Timestamp src/Toolkit.App/MainWindow.xaml.cs
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git commit -m "feat: add the timestamp converter view"
```

---

### Task 4: Manual check

**Files:**
- Modify: none, unless a check fails.

**Interfaces:**
- Consumes: the timestamp view from Task 3.
- Produces: a checked running app. No commit when every check passes.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS. No skipped tests.

- [ ] **Step 2: Check the running app**

Run: `dotnet run --project src/Toolkit.App`

Use a settings file that does not already select another tool, or switch to Timestamp Converter in the sidebar. The sidebar order is Hash & Encoding, Formatter, Subnet Calculator, Timestamp Converter.

- Paste `1700000000` and press Enter. Unix seconds is `1700000000`, Unix milliseconds is `1700000000000`, and UTC is `2023-11-14T22:13:20.0000000Z`. Status is `Converted.`
- Click Now. The input becomes the UTC text, and the four rows describe that same instant. Status is `Converted.`
- Click Copy on the UTC row. Status is `Copied.` The clipboard is that UTC text.
- Close the app and run it again. Timestamp Converter is selected, the input is the UTC text from Now, and the four result rows are empty.

- [ ] **Step 3: Commit only a fix**

If a check required a code change, commit that fix:

```powershell
git add src tests
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git commit -m "fix: correct the timestamp converter manual check"
```

If every check passed, do not create a commit.
