# Color picker and palette

Date: 2026-12-23
Status: Draft

## Purpose

Add one tool that picks a screen color, converts a typed color among hex, RGB, and HSL, and keeps a short palette history.

This is F022 from the backlog. The first version stays inside the toolkit. It does not use a global hotkey, a magnifier, or named palettes.

## Decisions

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

## Scope

In:

- Sidebar entry `color-picker` / Color Picker and Palette, after Bandwidth and Connection Monitor.
- A Pick button, one input box, a current-color swatch, hex, RGB, and HSL readouts with Copy buttons, and a history list.
- Screen pick by hiding Toolkit and clicking a pixel.
- Escape to cancel a pick.
- Remembering the last 20 distinct colors.

Out:

- A global hotkey.
- A magnifier.
- Alpha or named colors.
- Named palettes, harmonies, and contrast checks.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record ColorValue(byte R, byte G, byte B)
{
    public string Hex { get; }
    public string RgbText { get; }
    public string HslText { get; }
}

public static class ColorService
{
    public static CoreResult<ColorValue> Parse(string text);
    public static ColorValue FromRgb(byte r, byte g, byte b);
    public static IReadOnlyList<string> Remember(IReadOnlyList<string> history, string hex);
}
```

`Hex` is uppercase `#RRGGBB`. `RgbText` is the three invariant decimal channels separated by comma and space. `HslText` is hue, saturation, and lightness as invariant whole numbers, with `%` after saturation and lightness, separated by comma and space.

`Parse` trims the text, then accepts one of these forms:

- `#` followed by 3 hex digits. Each digit is doubled, so `#36C` becomes `#3366CC`.
- `#` followed by 6 hex digits.
- Three invariant integers from 0 through 255, separated by commas, with optional spaces around the commas.
- Hue as an invariant integer from 0 through 360, then saturation and lightness as invariant integers from 0 through 100, each followed by `%`, separated by commas, with optional spaces around the commas. Hue 360 is stored as hue 0.

Any other text returns `The color could not be read.`

`FromRgb` builds the same `ColorValue` from three channels. HSL conversion uses the usual RGB and HSL formulas. Hue, saturation, and lightness are rounded to the nearest integer, with midpoint values rounded away from zero. A rounded hue of 360 becomes 0.

`Remember` puts the uppercase hex at the front, removes any earlier copy of that hex, and keeps at most 20 entries.

`SettingsDocument` adds `ColorHistory` as a list of hex strings. A missing or null list loads as empty. `FromJson` drops null or invalid entries, uppercases the rest, removes duplicates while keeping the first copy, and keeps at most 20.

`Toolkit.App` adds `IScreenColorSource` in the app, not in Core:

```csharp
public interface IScreenColorSource
{
    CoreResult<ColorValue> Pick();
}
```

`WindowsScreenColorSource` implements that interface. `Pick` hides the Toolkit window, waits for a left click or Escape, reads the pixel with `GetPixel` on the screen device context, then shows Toolkit again. Escape returns `The pick was canceled.` The view model treats that exact error as no change and does not show it. A failed pixel read returns `The screen color could not be read.`

`Toolkit.App` also adds `ColorPickerToolModule`, `ColorPickerViewModel`, and `ColorPickerView` in `Toolkit.App.Tools.ColorPicker`. The module id is `color-picker` and the title is `Color Picker and Palette`.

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
| 19 | Startup and Services | `startup` |
| 20 | System Resource Dashboard | `resources` |
| 21 | Bandwidth and Connection Monitor | `connections` |
| 22 | Color Picker and Palette | `color-picker` |

## Data flow

Opening the tool restores `ColorHistory`. The current color is the first history entry, or `#000000` when history is empty. The swatch, hex, RGB, and HSL readouts show that color. The input box starts empty.

Pick calls `IScreenColorSource.Pick`. A successful sample becomes the current color, updates history, saves settings, and copies the hex. Escape leaves the current color, history, and clipboard unchanged.

Applying the input box parses the text. A success becomes the current color, updates history, saves settings, and copies the hex. A failure sets `The color could not be read.` and leaves the current color and history unchanged.

Clicking a history color makes it current, updates the readouts, moves it to the front, saves settings, and copies the hex.

Each Copy button copies that readout's text. Copy Hex copies the uppercase hex. Copy RGB copies `RgbText`. Copy HSL copies `HslText`.

A successful current-color change also writes the hex into the input box.

## Error handling

Expected failures return a `CoreResult` or a status string and do not throw. The window stays open.

| Condition | Result |
| --- | --- |
| A successful pick, typed color, or history click | The swatch and readouts update. History updates. The hex is copied. |
| Typed text is not a valid color | `The color could not be read.` The current color and history stay. |
| Escape during a pick | `The pick was canceled.` is not shown. Toolkit comes back. The current color, history, and clipboard stay. |
| The screen pixel cannot be read | `The screen color could not be read.` Toolkit comes back. The current color stays. |
| The clipboard copy fails | `The color could not be copied.` The current color and history stay updated. |
| History cannot be saved | `Settings could not be saved.` |

## Testing

`tests/Toolkit.Core.Tests/ColorServiceTests.cs` covers `ColorService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `ColorHistory`. There is no app test project. The view model and `WindowsScreenColorSource` are not unit tested. Tests never read a screen pixel.

- `#36c` and `#3366CC` parse to the same color.
- `51, 102, 204` parses to `#3366CC`.
- A known RGB value converts to the expected HSL text.
- Invalid text returns `The color could not be read.`
- `Remember` puts a new color first, moves a repeated color to the front, and drops the oldest color after 20 distinct entries.
- `ColorHistory` round-trips, and a null list loads as empty.

The view is checked by hand. Select Color Picker and Palette. Type `#3366CC` and confirm the swatch, `#3366CC`, `51, 102, 204`, and the matching HSL text. Confirm the hex is on the clipboard. Pick a screen pixel and confirm the readouts change. Start another pick, press Escape, and confirm the previous color stays. Click a history color and confirm it becomes current. Leave the tool, come back, and confirm history is restored. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
