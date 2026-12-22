# Color Picker and Palette Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that picks a screen color, converts hex, RGB, and HSL, and remembers the last 20 colors.

**Architecture:** `ColorService` in `Toolkit.Core` parses, converts, and updates history. `WindowsScreenColorSource` in `Toolkit.App` is the only type that hides the window and reads a screen pixel. The view copies the chosen hex and saves history.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `user32.dll` and `gdi32.dll`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns parsing, conversion, and history. `Toolkit.App` owns the view, the screen pick, and the clipboard.
- There is no new package. The assembly version stays `0.1.0`.
- Tests parse and convert colors and update history. They never read a screen pixel, and they never call `WindowsScreenColorSource`.
- Pick hides the Toolkit window. A left click samples the pixel under the cursor. Escape cancels the pick. Toolkit is shown again in both cases.
- A successful pick, a valid typed color, or a history click copies the uppercase `#RRGGBB` hex to the clipboard.
- History keeps the last 20 distinct colors, newest first, across sessions. Choosing a color that is already in history moves it to the front.
- Typed input is trimmed. It accepts `#RGB`, `#RRGGBB`, `R, G, B`, and `H, S%, L%`. Hex digits ignore case. The leading `#` is required for hex.
- Output hex is uppercase `#RRGGBB`. RGB is `R, G, B`. HSL is whole numbers `H, S%, L%`.
- An invalid typed color shows `The color could not be read.` The current color and history stay.
- A failed screen read shows `The screen color could not be read.` Toolkit comes back, and the current color stays.
- A failed clipboard copy shows `The color could not be copied.`
- A failed settings save shows `Settings could not be saved.`
- Settings remember the history only. The current color is the first history entry, or `#000000` when history is empty.
- A global hotkey, a magnifier, alpha, named palettes, and harmony tools are out of scope.
- Sidebar entry `color-picker` / Color Picker and Palette, after Bandwidth and Connection Monitor.
- Escape returns `The pick was canceled.` The view model treats that exact error as no change and does not show it.
- Work on branch `cursor/color-picker-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/ColorValue.cs`
- Create: `src/Toolkit.Core/ColorService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `ColorHistory`
- Create: `tests/Toolkit.Core.Tests/ColorServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/IScreenColorSource.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/WindowsScreenColorSource.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/ColorPickerToolModule.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/ColorPickerViewModel.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/ColorPickerView.xaml`
- Create: `src/Toolkit.App/Tools/ColorPicker/ColorPickerView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Bandwidth and Connection Monitor

The WPF folder is `Tools/ColorPicker` and the namespace is `Toolkit.App.Tools.ColorPicker`.

---

### Task 1: ColorService and ColorHistory

**Files:**
- Create: `src/Toolkit.Core/ColorValue.cs`
- Create: `src/Toolkit.Core/ColorService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/ColorServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `ColorValue`, `ColorService.Parse`, `ColorService.FromRgb`, `ColorService.Remember`, `SettingsDocument.ColorHistory`

`#3366CC` converts to HSL text `220, 60%, 50%`.

- [ ] **Step 1: Write the failing tests**

Add this fact to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`, after `Last_connection_filter_round_trips_and_null_loads_empty`:

```csharp
[Fact]
public void Color_history_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { ColorHistory = ["#3366CC", "#000000"] };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"colorHistory":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal(["#3366CC", "#000000"], loaded.Value!.ColorHistory);
    Assert.True(missing.Ok);
    Assert.Empty(missing.Value!.ColorHistory);
}
```

Create `tests/Toolkit.Core.Tests/ColorServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ColorServiceTests
{
    [Fact]
    public void Short_and_long_hex_parse_to_the_same_color()
    {
        var shortHex = ColorService.Parse("#36c");
        var longHex = ColorService.Parse("#3366CC");

        Assert.True(shortHex.Ok);
        Assert.True(longHex.Ok);
        Assert.Equal("#3366CC", shortHex.Value!.Hex);
        Assert.Equal("#3366CC", longHex.Value!.Hex);
        Assert.Equal("51, 102, 204", longHex.Value.RgbText);
    }

    [Fact]
    public void Rgb_text_parses_to_hex()
    {
        var parsed = ColorService.Parse("51, 102, 204");

        Assert.True(parsed.Ok);
        Assert.Equal("#3366CC", parsed.Value!.Hex);
    }

    [Fact]
    public void Known_rgb_converts_to_hsl_text()
    {
        var color = ColorService.FromRgb(51, 102, 204);

        Assert.Equal("#3366CC", color.Hex);
        Assert.Equal("220, 60%, 50%", color.HslText);
    }

    [Fact]
    public void Hsl_text_parses_to_hex()
    {
        var parsed = ColorService.Parse("220, 60%, 50%");

        Assert.True(parsed.Ok);
        Assert.Equal("#3366CC", parsed.Value!.Hex);
    }

    [Fact]
    public void Invalid_text_fails()
    {
        var parsed = ColorService.Parse("not-a-color");

        Assert.False(parsed.Ok);
        Assert.Equal("The color could not be read.", parsed.Error);
    }

    [Fact]
    public void Remember_moves_repeats_forward_and_keeps_twenty()
    {
        IReadOnlyList<string> history = [];
        for (var i = 0; i < 20; i++)
            history = ColorService.Remember(history, $"#{i:X2}0000");

        history = ColorService.Remember(history, "#3366CC");
        history = ColorService.Remember(history, "#010000");

        Assert.Equal(20, history.Count);
        Assert.Equal("#010000", history[0]);
        Assert.Equal("#3366CC", history[1]);
        Assert.DoesNotContain("#000000", history);
    }
}
```

- [ ] **Step 2: Run the tests and confirm they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "ColorServiceTests|Color_history"`

Expected: FAIL because `ColorService`, `ColorValue`, and `ColorHistory` do not exist.

- [ ] **Step 3: Write the Core types**

Create `src/Toolkit.Core/ColorValue.cs`:

```csharp
using System.Globalization;

namespace Toolkit.Core;

public sealed record ColorValue(byte R, byte G, byte B)
{
    public string Hex => $"#{R:X2}{G:X2}{B:X2}";

    public string RgbText =>
        R.ToString(CultureInfo.InvariantCulture) + ", " +
        G.ToString(CultureInfo.InvariantCulture) + ", " +
        B.ToString(CultureInfo.InvariantCulture);

    public string HslText
    {
        get
        {
            ColorService.ToHsl(R, G, B, out var h, out var s, out var l);
            return h.ToString(CultureInfo.InvariantCulture) + ", " +
                   s.ToString(CultureInfo.InvariantCulture) + "%, " +
                   l.ToString(CultureInfo.InvariantCulture) + "%";
        }
    }
}
```

Create `src/Toolkit.Core/ColorService.cs`:

```csharp
using System.Globalization;

namespace Toolkit.Core;

public static class ColorService
{
    public static CoreResult<ColorValue> Parse(string text)
    {
        var value = text.Trim();
        if (TryHex(value, out var hex))
            return CoreResult<ColorValue>.Success(hex);
        if (TryRgb(value, out var rgb))
            return CoreResult<ColorValue>.Success(rgb);
        if (TryHsl(value, out var hsl))
            return CoreResult<ColorValue>.Success(hsl);
        return CoreResult<ColorValue>.Fail("The color could not be read.");
    }

    public static ColorValue FromRgb(byte r, byte g, byte b) => new(r, g, b);

    public static IReadOnlyList<string> Remember(IReadOnlyList<string> history, string hex)
    {
        var next = hex.ToUpperInvariant();
        var kept = new List<string> { next };
        foreach (var item in history)
        {
            if (!string.Equals(item, next, StringComparison.OrdinalIgnoreCase))
                kept.Add(item.ToUpperInvariant());
            if (kept.Count == 20)
                break;
        }
        return kept;
    }

    internal static void ToHsl(byte r, byte g, byte b, out int h, out int s, out int l)
    {
        var rf = r / 255d;
        var gf = g / 255d;
        var bf = b / 255d;
        var max = Math.Max(rf, Math.Max(gf, bf));
        var min = Math.Min(rf, Math.Min(gf, bf));
        var light = (max + min) / 2d;
        double hue = 0;
        double sat = 0;
        if (max != min)
        {
            var delta = max - min;
            sat = light > 0.5 ? delta / (2d - max - min) : delta / (max + min);
            if (max == rf)
                hue = (gf - bf) / delta + (gf < bf ? 6 : 0);
            else if (max == gf)
                hue = (bf - rf) / delta + 2;
            else
                hue = (rf - gf) / delta + 4;
            hue *= 60;
        }

        h = (int)Math.Round(hue, MidpointRounding.AwayFromZero);
        s = (int)Math.Round(sat * 100d, MidpointRounding.AwayFromZero);
        l = (int)Math.Round(light * 100d, MidpointRounding.AwayFromZero);
        if (h == 360)
            h = 0;
    }

    private static bool TryHex(string value, out ColorValue color)
    {
        color = new ColorValue(0, 0, 0);
        if (value.Length is not (4 or 7) || value[0] != '#')
            return false;
        var digits = value[1..];
        if (digits.Length == 3)
            digits = string.Concat(digits[0], digits[0], digits[1], digits[1], digits[2], digits[2]);
        if (!byte.TryParse(digits[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(digits[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(digits[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
            return false;
        color = new ColorValue(r, g, b);
        return true;
    }

    private static bool TryRgb(string value, out ColorValue color)
    {
        color = new ColorValue(0, 0, 0);
        var parts = Split(value);
        if (parts.Length != 3)
            return false;
        if (!byte.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var b))
            return false;
        color = new ColorValue(r, g, b);
        return true;
    }

    private static bool TryHsl(string value, out ColorValue color)
    {
        color = new ColorValue(0, 0, 0);
        var parts = Split(value);
        if (parts.Length != 3 || !parts[1].EndsWith('%') || !parts[2].EndsWith('%'))
            return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var h) ||
            !int.TryParse(parts[1][..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var s) ||
            !int.TryParse(parts[2][..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var l))
            return false;
        if (h is < 0 or > 360 || s is < 0 or > 100 || l is < 0 or > 100)
            return false;
        if (h == 360)
            h = 0;
        color = FromHsl(h, s, l);
        return true;
    }

    private static ColorValue FromHsl(int h, int s, int l)
    {
        var hue = h / 360d;
        var sat = s / 100d;
        var light = l / 100d;
        if (sat == 0)
        {
            var gray = (byte)Math.Round(light * 255d, MidpointRounding.AwayFromZero);
            return new ColorValue(gray, gray, gray);
        }

        var q = light < 0.5 ? light * (1 + sat) : light + sat - light * sat;
        var p = 2 * light - q;
        return new ColorValue(Channel(p, q, hue + 1d / 3d), Channel(p, q, hue), Channel(p, q, hue - 1d / 3d));
    }

    private static byte Channel(double p, double q, double t)
    {
        if (t < 0) t += 1;
        if (t > 1) t -= 1;
        double value;
        if (t < 1d / 6d) value = p + (q - p) * 6d * t;
        else if (t < 1d / 2d) value = q;
        else if (t < 2d / 3d) value = p + (q - p) * (2d / 3d - t) * 6d;
        else value = p;
        return (byte)Math.Round(value * 255d, MidpointRounding.AwayFromZero);
    }

    private static string[] Split(string value) =>
        value.Split(',', StringSplitOptions.TrimEntries);
}
```

In `src/Toolkit.Core/SettingsDocument.cs`, add the property after `LastConnectionFilter`:

```csharp
public List<string> ColorHistory { get; set; } = new();
```

In `FromJson`, after `document.LastConnectionFilter ??= "";`:

```csharp
document.ColorHistory ??= new List<string>();
var colors = new List<string>();
foreach (var entry in document.ColorHistory)
{
    if (entry is null)
        continue;
    var parsed = ColorService.Parse(entry);
    if (!parsed.Ok)
        continue;
    var hex = parsed.Value!.Hex;
    if (!colors.Contains(hex))
        colors.Add(hex);
    if (colors.Count == 20)
        break;
}
document.ColorHistory = colors;
```

- [ ] **Step 4: Run the tests and confirm they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "ColorServiceTests|Color_history"`

Expected: PASS

- [ ] **Step 5: Run the full suite**

Run: `dotnet test`

Expected: PASS

- [ ] **Step 6: Commit**

```bash
git add src/Toolkit.Core/ColorValue.cs src/Toolkit.Core/ColorService.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/ColorServiceTests.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: add color parsing, conversion, and history"
```

Set the author environment variables from Global Constraints on that commit.

---

### Task 2: Screen source and color picker view

**Files:**
- Create: `src/Toolkit.App/Tools/ColorPicker/IScreenColorSource.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/WindowsScreenColorSource.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/ColorPickerViewModel.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/ColorPickerView.xaml`
- Create: `src/Toolkit.App/Tools/ColorPicker/ColorPickerView.xaml.cs`
- Create: `src/Toolkit.App/Tools/ColorPicker/ColorPickerToolModule.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `ColorValue`, `ColorService.Parse`, `ColorService.FromRgb`, `ColorService.Remember`, `SettingsDocument.ColorHistory`, `ISettingsStore`, `ViewModelBase`, `RelayCommand`
- Produces: sidebar tool `color-picker` / Color Picker and Palette

- [ ] **Step 1: Write the screen source**

Create `src/Toolkit.App/Tools/ColorPicker/IScreenColorSource.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.ColorPicker;

public interface IScreenColorSource
{
    CoreResult<ColorValue> Pick();
}
```

Create `src/Toolkit.App/Tools/ColorPicker/WindowsScreenColorSource.cs`:

```csharp
using System.Runtime.InteropServices;
using System.Windows;
using Toolkit.Core;

namespace Toolkit.App.Tools.ColorPicker;

public sealed class WindowsScreenColorSource : IScreenColorSource
{
    private const int VkLButton = 0x01;
    private const int VkEscape = 0x1B;
    private const uint ClrInvalid = 0xFFFFFFFF;

    public CoreResult<ColorValue> Pick()
    {
        var window = Application.Current.MainWindow;
        if (window is null)
            return CoreResult<ColorValue>.Fail("The screen color could not be read.");

        window.Hide();
        try
        {
            while ((GetAsyncKeyState(VkLButton) & 0x8000) != 0)
                Thread.Sleep(10);

            while (true)
            {
                if ((GetAsyncKeyState(VkEscape) & 0x8000) != 0)
                    return CoreResult<ColorValue>.Fail("The pick was canceled.");

                if ((GetAsyncKeyState(VkLButton) & 0x8000) != 0)
                {
                    if (!GetCursorPos(out var point))
                        return CoreResult<ColorValue>.Fail("The screen color could not be read.");
                    var hdc = GetDC(IntPtr.Zero);
                    if (hdc == IntPtr.Zero)
                        return CoreResult<ColorValue>.Fail("The screen color could not be read.");
                    try
                    {
                        var pixel = GetPixel(hdc, point.X, point.Y);
                        if (pixel == ClrInvalid)
                            return CoreResult<ColorValue>.Fail("The screen color could not be read.");
                        var r = (byte)(pixel & 0xFF);
                        var g = (byte)((pixel >> 8) & 0xFF);
                        var b = (byte)((pixel >> 16) & 0xFF);
                        return CoreResult<ColorValue>.Success(ColorService.FromRgb(r, g, b));
                    }
                    finally
                    {
                        ReleaseDC(IntPtr.Zero, hdc);
                    }
                }

                Thread.Sleep(10);
            }
        }
        finally
        {
            window.Show();
            window.Activate();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern uint GetPixel(IntPtr hdc, int x, int y);
}
```

- [ ] **Step 2: Write the view model**

Create `src/Toolkit.App/Tools/ColorPicker/ColorPickerViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.ColorPicker;

public sealed class ColorPickerViewModel : ViewModelBase
{
    private readonly SettingsDocument _settings;
    private readonly ISettingsStore _store;
    private readonly IScreenColorSource _source;
    private ColorValue _current;
    private string _input = "";
    private string _hex = "";
    private string _rgbText = "";
    private string _hslText = "";
    private Brush _swatch = Brushes.Black;

    public ColorPickerViewModel(SettingsDocument settings, ISettingsStore store, IScreenColorSource source)
    {
        _settings = settings;
        _store = store;
        _source = source;
        History = new ObservableCollection<string>(settings.ColorHistory);
        _current = History.Count > 0 && ColorService.Parse(History[0]) is { Ok: true, Value: { } first }
            ? first
            : ColorService.FromRgb(0, 0, 0);
        Show(_current, writeInput: false);
        PickCommand = new RelayCommand(Pick, OnError);
        ApplyCommand = new RelayCommand(Apply, OnError);
        CopyHexCommand = new RelayCommand(() => Copy(Hex), OnError);
        CopyRgbCommand = new RelayCommand(() => Copy(RgbText), OnError);
        CopyHslCommand = new RelayCommand(() => Copy(HslText), OnError);
    }

    public ObservableCollection<string> History { get; }
    public string Input { get => _input; set => Set(ref _input, value); }
    public string Hex { get => _hex; private set => Set(ref _hex, value); }
    public string RgbText { get => _rgbText; private set => Set(ref _rgbText, value); }
    public string HslText { get => _hslText; private set => Set(ref _hslText, value); }
    public Brush Swatch { get => _swatch; private set => Set(ref _swatch, value); }
    public ICommand PickCommand { get; }
    public ICommand ApplyCommand { get; }
    public ICommand CopyHexCommand { get; }
    public ICommand CopyRgbCommand { get; }
    public ICommand CopyHslCommand { get; }

    public void SelectHistory(string hex)
    {
        var parsed = ColorService.Parse(hex);
        if (!parsed.Ok)
            return;
        Accept(parsed.Value!);
    }

    private void Pick()
    {
        var picked = _source.Pick();
        if (!picked.Ok)
        {
            if (picked.Error != "The pick was canceled.")
                Status = picked.Error!;
            return;
        }

        Accept(picked.Value!);
    }

    private void Apply()
    {
        var parsed = ColorService.Parse(Input);
        if (!parsed.Ok)
        {
            Status = parsed.Error!;
            return;
        }

        Accept(parsed.Value!);
    }

    private void Accept(ColorValue color)
    {
        _current = color;
        Show(color, writeInput: true);
        var remembered = ColorService.Remember(_settings.ColorHistory, color.Hex);
        _settings.ColorHistory = remembered.ToList();
        History.Clear();
        foreach (var item in remembered)
            History.Add(item);
        var saved = _store.Save();
        if (!CopyHex())
            return;
        Status = saved ? "" : "Settings could not be saved.";
    }

    private void Show(ColorValue color, bool writeInput)
    {
        Hex = color.Hex;
        RgbText = color.RgbText;
        HslText = color.HslText;
        Swatch = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        if (writeInput)
            Input = color.Hex;
    }

    private bool CopyHex() => Copy(Hex);

    private bool Copy(string text)
    {
        try
        {
            System.Windows.Clipboard.SetText(text);
            return true;
        }
        catch (Exception)
        {
            Status = "The color could not be copied.";
            return false;
        }
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

The view calls `SelectHistory` from the list selection handler.

- [ ] **Step 3: Write the view and module**

Create `src/Toolkit.App/Tools/ColorPicker/ColorPickerView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.ColorPicker.ColorPickerView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Margin="0,0,0,8">
      <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
        <Button Content="Pick" Command="{Binding PickCommand}" Padding="12,4" />
        <TextBox Width="220" Margin="8,0,0,0" Text="{Binding Input, UpdateSourceTrigger=PropertyChanged}" />
        <Button Content="Apply" Command="{Binding ApplyCommand}" Margin="8,0,0,0" Padding="12,4" />
      </StackPanel>
      <Border x:Name="Swatch" Height="36" BorderBrush="Gray" BorderThickness="1" Background="{Binding Swatch}" />
      <StackPanel Orientation="Horizontal" Margin="0,8,0,0">
        <TextBlock Width="220" VerticalAlignment="Center" Text="{Binding Hex}" />
        <Button Content="Copy Hex" Command="{Binding CopyHexCommand}" Padding="8,4" />
      </StackPanel>
      <StackPanel Orientation="Horizontal" Margin="0,8,0,0">
        <TextBlock Width="220" VerticalAlignment="Center" Text="{Binding RgbText}" />
        <Button Content="Copy RGB" Command="{Binding CopyRgbCommand}" Padding="8,4" />
      </StackPanel>
      <StackPanel Orientation="Horizontal" Margin="0,8,0,0">
        <TextBlock Width="220" VerticalAlignment="Center" Text="{Binding HslText}" />
        <Button Content="Copy HSL" Command="{Binding CopyHslCommand}" Padding="8,4" />
      </StackPanel>
    </StackPanel>
    <ListBox ItemsSource="{Binding History}" SelectionChanged="History_SelectionChanged" />
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/ColorPicker/ColorPickerView.xaml.cs`:

```csharp
using System.Windows.Controls;

namespace Toolkit.App.Tools.ColorPicker;

public partial class ColorPickerView : UserControl
{
    private readonly ColorPickerViewModel _model;

    public ColorPickerView(ColorPickerViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void History_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: string hex })
            _model.SelectHistory(hex);
    }
}
```

Create `src/Toolkit.App/Tools/ColorPicker/ColorPickerToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.ColorPicker;

public sealed class ColorPickerToolModule : IToolModule
{
    public string Id => "color-picker";
    public string Title => "Color Picker and Palette";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ColorPickerView(new ColorPickerViewModel(settings, store, new WindowsScreenColorSource()));
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.ColorPicker;` and register `new ColorPickerToolModule()` after `new ConnectionToolModule()`.

- [ ] **Step 4: Build and test**

Run: `dotnet test`

Expected: PASS

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: success with 0 errors.

- [ ] **Step 5: Check the view by hand**

Run the app. Select Color Picker and Palette. Type `#3366CC`, press Apply, and confirm the swatch, `#3366CC`, `51, 102, 204`, and `220, 60%, 50%`. Confirm the hex is on the clipboard. Pick a screen pixel and confirm the readouts change. Start another pick, press Escape, and confirm the previous color stays. Click a history color and confirm it becomes current. Leave the tool, come back, and confirm history is restored. Do not commit `toolkit-settings.json`.

- [ ] **Step 6: Commit**

```bash
git add src/Toolkit.App/Tools/ColorPicker src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the color picker and palette"
```

Set the author environment variables from Global Constraints on that commit.
