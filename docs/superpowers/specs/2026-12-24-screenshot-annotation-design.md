# Screenshot and Annotation

Date: 2026-12-24
Status: Draft

## Purpose

Add one tool that captures a region, a window, or the full virtual desktop, lets the user mark up the image, then copies it and saves a PNG.

This is F021 from the backlog. The first version captures and annotates. It does not record video, scroll a window, or keep a screenshot history.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns markup records, region clamping, pixelate, file names, and color and thickness checks. `Toolkit.App` owns capture, the Print Screen hotkey, hiding the window, clipboard and file writes, and the view.
- There is no new package. The assembly version stays `0.1.0`.
- Tests clamp regions, pixelate a pixel buffer, build file names, and check color and thickness. They never capture the screen, and they never call `WindowsScreenCapture`.
- Capture modes are region, window, and full screen. Full screen and region use the whole virtual desktop, including every monitor.
- Print Screen starts a region capture while Toolkit is open, including when another tool is selected. A successful hotkey capture selects Screenshot and Annotation.
- Toolkit hides during capture and comes back afterward. Escape cancels region and window capture and leaves the previous image and marks. Full screen capture starts as soon as Toolkit is hidden.
- Window capture hides Toolkit, then waits for a click on a window. The capture is the screen pixels inside that window's visible rectangle.
- Markup tools are arrow, rectangle, freehand pen, text, highlight, and pixelate. Color choices are red, orange, yellow, green, blue, and black. Thickness choices are 2, 4, and 8 pixels.
- Highlight uses the current color at 40 percent opacity as a filled rectangle. Pixelate ignores color and thickness and uses 8-pixel blocks.
- Undo removes the most recent remaining mark and can be repeated. Clear removes every mark.
- Done flattens the marks, copies the image, and saves `Pictures\Screenshots\Screenshot-yyyyMMdd-HHmmss.png`, creating the folder if needed. If that name exists, `-2`, `-3`, and so on are appended before `.png`.
- Settings remember the last color and thickness only. The current image is not kept after Toolkit closes.
- A capture delay, video, scrolling capture, opening an existing image, a screenshot history, and blur are out of scope.

## Scope

In:

- Sidebar entry `screenshot` / Screenshot and Annotation, after Registry Viewer.
- Region, Window, Full screen, and Done on the top row.
- Markup tools, color, thickness, Undo, and Clear in a left column, with the canvas on the right.
- Print Screen region capture while Toolkit is open.
- Copying the marked image and saving a PNG under Pictures\Screenshots.
- Remembering the last color and thickness.

Out:

- A capture delay.
- Video or scrolling capture.
- Opening an existing image file.
- A screenshot history.
- Blur, crop, and redo.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record ScreenshotPoint(int X, int Y);

public sealed record ScreenshotRect(int X, int Y, int Width, int Height);

public sealed record ScreenshotMark(
    string Kind,
    string Color,
    int Thickness,
    IReadOnlyList<ScreenshotPoint> Points,
    string Text);

public static class ScreenshotService
{
    public static CoreResult<string> ParseColor(string color);
    public static CoreResult<int> ParseThickness(int thickness);
    public static ScreenshotRect ClampRegion(ScreenshotRect region, ScreenshotRect desktop);
    public static void Pixelate(
        byte[] pixels,
        int width,
        int height,
        int stride,
        ScreenshotRect region);
    public static string FileName(DateTime localTime, IReadOnlyCollection<string> existingNames);
    public static IReadOnlyList<ScreenshotMark> Undo(IReadOnlyList<ScreenshotMark> marks);
}
```

`ParseColor` accepts `Red`, `Orange`, `Yellow`, `Green`, `Blue`, and `Black`, ignoring case, and returns the canonical name. Any other text returns `That markup color is not supported.`

`ParseThickness` accepts 2, 4, and 8. Any other value returns `That markup thickness is not supported.`

`ClampRegion` orders the drag so width and height are positive, then clips the rectangle to `desktop`. A result with width or height less than 1 is still returned; the app treats that as a canceled capture.

`Pixelate` treats `pixels` as 32-bit BGRA with the given stride. It clips `region` to the image, then replaces each 8-by-8 block, and any leftover edge block, with the average B, G, R, and A of that block. Pixels outside the clipped region stay unchanged. A region with width or height less than 1 leaves the buffer unchanged.

`FileName` uses local time and returns `Screenshot-yyyyMMdd-HHmmss.png`. If that name is already in `existingNames`, ignoring case, it tries `Screenshot-yyyyMMdd-HHmmss-2.png`, then `-3`, and so on.

`Undo` returns the marks without the last item. An empty list stays empty.

`SettingsDocument` adds `ScreenshotColor` and `ScreenshotThickness`. A missing, null, or invalid color loads as `Red`. A missing or invalid thickness loads as `4`.

`Toolkit.App` adds `IScreenCapture` in the app, not in Core:

```csharp
public interface IScreenCapture
{
    CoreResult<CapturedImage> CaptureRegion();
    CoreResult<CapturedImage> CaptureWindow();
    CoreResult<CapturedImage> CaptureFullScreen();
}

public sealed record CapturedImage(int Width, int Height, byte[] Pixels);
```

`Pixels` is 32-bit BGRA, top-down, with stride `Width * 4`.

`WindowsScreenCapture` implements that interface. Each method hides the Toolkit window, captures, then shows Toolkit again. `CaptureRegion` covers the virtual desktop with a dim overlay and waits for a drag or Escape. `CaptureWindow` waits for a left click or Escape, then captures the visible rectangle of the top-level window under the cursor. A click that is not on a top-level window returns `The screenshot could not be taken.` `CaptureFullScreen` copies the virtual desktop. Escape returns `The capture was canceled.` The view model treats that exact error as no change and does not show it. Any other capture failure returns `The screenshot could not be taken.`

`PrintScreenHotkey` registers Print Screen with no modifiers while Toolkit is open. The hotkey starts the same region capture as the Region button. If registration fails, the buttons still work.

`Toolkit.App` also adds `ScreenshotToolModule`, `ScreenshotViewModel`, and `ScreenshotView` in `Toolkit.App.Tools.Screenshot`. The module id is `screenshot` and the title is `Screenshot and Annotation`.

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
| 23 | Window Layout Manager | `window-layout` |
| 24 | Registry Viewer | `registry` |
| 25 | Screenshot and Annotation | `screenshot` |

## Data flow

Opening Toolkit registers Print Screen. Opening the tool restores `ScreenshotColor` and `ScreenshotThickness`. The canvas starts empty. The default tool is Arrow.

Region, Print Screen, Window, or Full screen starts capture. A successful capture replaces the canvas with the new image and clears marks. Print Screen also selects this tool.

A mark is added when its drag finishes, or when text entry is confirmed with Enter. Text starts from a click on the canvas. Escape during text entry discards that unfinished text and keeps the image. Arrow, rectangle, pen, highlight, and pixelate use the drag from press to release. A drag that stays on one pixel still adds the mark, except pixelate, which ignores a region smaller than 2 by 2 pixels.

Undo removes the last mark. Clear removes every mark. Done with an image flattens the marks onto a copy of the pixels, copies that image to the clipboard, and saves the PNG. The canvas keeps the marked image after Done.

Leaving the tool saves color and thickness. Closing Toolkit unregisters Print Screen. The current image is discarded.

## Error handling

Expected failures return a `CoreResult` or a status string and do not throw. The window stays open.

| Condition | Result |
| --- | --- |
| Escape during region or window capture | `The capture was canceled.` is not shown. Toolkit comes back. The previous image and marks stay. |
| Capture fails, including a window click that hits no window | `The screenshot could not be taken.` The previous image stays. |
| Done with no image | `There is nothing to save.` |
| Clipboard copy fails | Save is still attempted. `The image could not be copied.` |
| Save fails | Copy is still kept if it succeeded. `The image could not be saved.` |
| Copy and save both fail | Both error sentences are shown. |
| Print Screen cannot be registered | The buttons still work. `The Print Screen hotkey is unavailable.` |
| Color or thickness cannot be saved | `Settings could not be saved.` |

## Testing

`tests/Toolkit.Core.Tests/ScreenshotServiceTests.cs` covers `ScreenshotService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `ScreenshotColor` and `ScreenshotThickness`. There is no app test project. The view model, `WindowsScreenCapture`, and `PrintScreenHotkey` are not unit tested. Tests never capture the screen.

- `ParseColor` accepts the six names ignoring case and rejects any other text.
- `ParseThickness` accepts 2, 4, and 8 and rejects any other value.
- `ClampRegion` normalizes a reverse drag and clips to the desktop.
- `Pixelate` averages an 8-by-8 block and leaves pixels outside the region unchanged.
- `FileName` uses the timestamp form and adds `-2` when the first name exists.
- `Undo` drops the last mark and leaves an empty list empty.
- `ScreenshotColor` and `ScreenshotThickness` round-trip, and invalid saved values load as `Red` and `4`.

The view is checked by hand. Select Screenshot and Annotation. Capture a region, draw an arrow, undo it, draw a rectangle, pixelate a small area, add text, then press Done. Confirm the image is on the clipboard and a PNG appears under Pictures\Screenshots. Start another region capture, press Escape, and confirm the previous image stays. Capture a window by clicking it. Capture the full screen. Press Print Screen from another tool and confirm a region capture starts. Leave the tool, come back, and confirm the last color and thickness are restored. Do not commit `toolkit-settings.json` or the saved PNG files.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
