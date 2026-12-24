# Screenshot and Annotation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that captures a region, a window, or the full virtual desktop, marks up the image, then copies it and saves a PNG.

**Architecture:** `ScreenshotService` in `Toolkit.Core` owns markup records, region clamping, pixelate, file names, undo, and color and thickness checks. `WindowsScreenCapture` in `Toolkit.App` is the only type that copies screen pixels. `PrintScreenHotkey` registers Print Screen while Toolkit is open. The view remembers the last color and thickness in settings.

**Tech Stack:** C# on .NET 10, WPF, xUnit, Win32 GDI and user32. No new packages.

## Global Constraints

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
- Sidebar entry `screenshot` / Screenshot and Annotation, after Registry Viewer.
- Escape during region or window capture returns `The capture was canceled.` That sentence is not shown. The previous image and marks stay.
- A failed capture, including a window click that hits no window, shows `The screenshot could not be taken.` The previous image stays.
- Done with no image shows `There is nothing to save.`
- A failed clipboard copy still tries to save and shows `The image could not be copied.`
- A failed save still keeps a successful copy and shows `The image could not be saved.`
- If copy and save both fail, both sentences are shown.
- If Print Screen cannot be registered, the buttons still work and the status shows `The Print Screen hotkey is unavailable.`
- A failed settings save shows `Settings could not be saved.`
- Work on branch `cursor/screenshot-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not commit `toolkit-settings.json` or saved PNG files.

## File structure

- Create: `src/Toolkit.Core/ScreenshotPoint.cs`
- Create: `src/Toolkit.Core/ScreenshotRect.cs`
- Create: `src/Toolkit.Core/ScreenshotMark.cs`
- Create: `src/Toolkit.Core/ScreenshotService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `ScreenshotColor`, `ScreenshotThickness`
- Create: `tests/Toolkit.Core.Tests/ScreenshotServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/CapturedImage.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/IScreenCapture.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/WindowsScreenCapture.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/PrintScreenHotkey.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotRenderer.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotToolModule.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotViewModel.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotView.xaml`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register the module, Print Screen, and hotkey capture

The WPF folder is `Tools/Screenshot` and the namespace is `Toolkit.App.Tools.Screenshot`.

---

### Task 1: ScreenshotService and markup settings

**Files:**
- Create: `src/Toolkit.Core/ScreenshotPoint.cs`
- Create: `src/Toolkit.Core/ScreenshotRect.cs`
- Create: `src/Toolkit.Core/ScreenshotMark.cs`
- Create: `src/Toolkit.Core/ScreenshotService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/ScreenshotServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `ScreenshotPoint`, `ScreenshotRect`, `ScreenshotMark`, `ScreenshotService.ParseColor`, `ScreenshotService.ParseThickness`, `ScreenshotService.ClampRegion`, `ScreenshotService.Pixelate`, `ScreenshotService.FileName`, `ScreenshotService.Undo`, `SettingsDocument.ScreenshotColor`, `SettingsDocument.ScreenshotThickness`

- [ ] **Step 1: Write the failing tests**

Add this fact to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`, after `Last_registry_path_round_trips_and_null_loads_empty`:

```csharp
[Fact]
public void Screenshot_style_round_trips_and_invalid_values_load_defaults()
{
    var document = new SettingsDocument { ScreenshotColor = "Blue", ScreenshotThickness = 8 };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"screenshotColor":null,"screenshotThickness":0}""");
    var invalid = SettingsDocument.FromJson("""{"screenshotColor":"Purple","screenshotThickness":3}""");

    Assert.True(loaded.Ok);
    Assert.Equal("Blue", loaded.Value!.ScreenshotColor);
    Assert.Equal(8, loaded.Value.ScreenshotThickness);
    Assert.True(missing.Ok);
    Assert.Equal("Red", missing.Value!.ScreenshotColor);
    Assert.Equal(4, missing.Value.ScreenshotThickness);
    Assert.True(invalid.Ok);
    Assert.Equal("Red", invalid.Value!.ScreenshotColor);
    Assert.Equal(4, invalid.Value.ScreenshotThickness);
}
```

Create `tests/Toolkit.Core.Tests/ScreenshotServiceTests.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ScreenshotServiceTests
{
    [Fact]
    public void Parse_color_accepts_the_six_names_and_rejects_others()
    {
        var red = ScreenshotService.ParseColor(" red ");
        var black = ScreenshotService.ParseColor("BLACK");
        var bad = ScreenshotService.ParseColor("Purple");

        Assert.True(red.Ok);
        Assert.Equal("Red", red.Value);
        Assert.True(black.Ok);
        Assert.Equal("Black", black.Value);
        Assert.False(bad.Ok);
        Assert.Equal("That markup color is not supported.", bad.Error);
    }

    [Fact]
    public void Parse_thickness_accepts_2_4_and_8()
    {
        Assert.True(ScreenshotService.ParseThickness(2).Ok);
        Assert.Equal(4, ScreenshotService.ParseThickness(4).Value);
        Assert.True(ScreenshotService.ParseThickness(8).Ok);
        var bad = ScreenshotService.ParseThickness(3);
        Assert.False(bad.Ok);
        Assert.Equal("That markup thickness is not supported.", bad.Error);
    }

    [Fact]
    public void Clamp_region_normalizes_a_reverse_drag_and_clips_to_the_desktop()
    {
        var desktop = new ScreenshotRect(0, 0, 100, 80);
        var reverse = ScreenshotService.ClampRegion(new ScreenshotRect(40, 30, -20, -10), desktop);
        var clipped = ScreenshotService.ClampRegion(new ScreenshotRect(-5, 70, 20, 20), desktop);

        Assert.Equal(new ScreenshotRect(20, 20, 20, 10), reverse);
        Assert.Equal(new ScreenshotRect(0, 70, 15, 10), clipped);
    }

    [Fact]
    public void Pixelate_averages_an_eight_by_eight_block_and_leaves_outside_pixels()
    {
        const int width = 10;
        const int height = 10;
        const int stride = width * 4;
        var pixels = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = y * stride + x * 4;
                pixels[i] = (byte)(x < 8 && y < 8 ? 0 : 255);
                pixels[i + 1] = (byte)(x < 8 && y < 8 ? 0 : 255);
                pixels[i + 2] = (byte)(x < 8 && y < 8 ? (x < 4 ? 0 : 100) : 255);
                pixels[i + 3] = 255;
            }
        }

        ScreenshotService.Pixelate(pixels, width, height, stride, new ScreenshotRect(0, 0, 8, 8));

        Assert.Equal(50, pixels[2]);
        Assert.Equal(50, pixels[4 * 4 + 2]);
        Assert.Equal(255, pixels[8 * 4 + 2]);
        Assert.Equal(255, pixels[9 * stride + 2]);
    }

    [Fact]
    public void File_name_uses_the_timestamp_and_adds_a_suffix_when_needed()
    {
        var time = new DateTime(2026, 12, 24, 15, 4, 5);
        var first = ScreenshotService.FileName(time, []);
        var second = ScreenshotService.FileName(time, ["Screenshot-20261224-150405.png"]);
        var third = ScreenshotService.FileName(
            time,
            ["screenshot-20261224-150405.png", "Screenshot-20261224-150405-2.png"]);

        Assert.Equal("Screenshot-20261224-150405.png", first);
        Assert.Equal("Screenshot-20261224-150405-2.png", second);
        Assert.Equal("Screenshot-20261224-150405-3.png", third);
    }

    [Fact]
    public void Undo_drops_the_last_mark_and_leaves_an_empty_list_empty()
    {
        var marks = new[]
        {
            new ScreenshotMark("Arrow", "Red", 4, [new ScreenshotPoint(0, 0), new ScreenshotPoint(4, 4)], ""),
            new ScreenshotMark("Rectangle", "Blue", 2, [new ScreenshotPoint(1, 1), new ScreenshotPoint(3, 3)], "")
        };

        var undone = ScreenshotService.Undo(marks);
        var empty = ScreenshotService.Undo([]);

        Assert.Single(undone);
        Assert.Equal("Arrow", undone[0].Kind);
        Assert.Empty(empty);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "FullyQualifiedName~Screenshot"`

Expected: FAIL because `ScreenshotService` and the settings properties do not exist.

- [ ] **Step 3: Write the Core implementation**

Create `src/Toolkit.Core/ScreenshotPoint.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ScreenshotPoint(int X, int Y);
```

Create `src/Toolkit.Core/ScreenshotRect.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ScreenshotRect(int X, int Y, int Width, int Height);
```

Create `src/Toolkit.Core/ScreenshotMark.cs`:

```csharp
namespace Toolkit.Core;

public sealed record ScreenshotMark(
    string Kind,
    string Color,
    int Thickness,
    IReadOnlyList<ScreenshotPoint> Points,
    string Text);
```

Create `src/Toolkit.Core/ScreenshotService.cs`:

```csharp
namespace Toolkit.Core;

public static class ScreenshotService
{
    private static readonly string[] Colors = ["Red", "Orange", "Yellow", "Green", "Blue", "Black"];

    public static CoreResult<string> ParseColor(string color)
    {
        var trimmed = color.Trim();
        foreach (var name in Colors)
        {
            if (name.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                return CoreResult<string>.Success(name);
        }

        return CoreResult<string>.Fail("That markup color is not supported.");
    }

    public static CoreResult<int> ParseThickness(int thickness)
    {
        if (thickness is 2 or 4 or 8)
            return CoreResult<int>.Success(thickness);
        return CoreResult<int>.Fail("That markup thickness is not supported.");
    }

    public static ScreenshotRect ClampRegion(ScreenshotRect region, ScreenshotRect desktop)
    {
        var left = region.Width < 0 ? region.X + region.Width : region.X;
        var top = region.Height < 0 ? region.Y + region.Height : region.Y;
        var right = region.Width < 0 ? region.X : region.X + region.Width;
        var bottom = region.Height < 0 ? region.Y : region.Y + region.Height;
        var desktopRight = desktop.X + desktop.Width;
        var desktopBottom = desktop.Y + desktop.Height;
        left = Math.Max(left, desktop.X);
        top = Math.Max(top, desktop.Y);
        right = Math.Min(right, desktopRight);
        bottom = Math.Min(bottom, desktopBottom);
        return new ScreenshotRect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    public static void Pixelate(
        byte[] pixels,
        int width,
        int height,
        int stride,
        ScreenshotRect region)
    {
        if (region.Width < 1 || region.Height < 1)
            return;

        var left = Math.Max(0, region.X);
        var top = Math.Max(0, region.Y);
        var right = Math.Min(width, region.X + region.Width);
        var bottom = Math.Min(height, region.Y + region.Height);
        if (right <= left || bottom <= top)
            return;

        for (var blockY = top; blockY < bottom; blockY += 8)
        {
            for (var blockX = left; blockX < right; blockX += 8)
            {
                var blockRight = Math.Min(blockX + 8, right);
                var blockBottom = Math.Min(blockY + 8, bottom);
                long b = 0, g = 0, r = 0, a = 0;
                var count = 0;
                for (var y = blockY; y < blockBottom; y++)
                {
                    for (var x = blockX; x < blockRight; x++)
                    {
                        var i = y * stride + x * 4;
                        b += pixels[i];
                        g += pixels[i + 1];
                        r += pixels[i + 2];
                        a += pixels[i + 3];
                        count++;
                    }
                }

                var avgB = (byte)(b / count);
                var avgG = (byte)(g / count);
                var avgR = (byte)(r / count);
                var avgA = (byte)(a / count);
                for (var y = blockY; y < blockBottom; y++)
                {
                    for (var x = blockX; x < blockRight; x++)
                    {
                        var i = y * stride + x * 4;
                        pixels[i] = avgB;
                        pixels[i + 1] = avgG;
                        pixels[i + 2] = avgR;
                        pixels[i + 3] = avgA;
                    }
                }
            }
        }
    }

    public static string FileName(DateTime localTime, IReadOnlyCollection<string> existingNames)
    {
        var stamp = localTime.ToString("yyyyMMdd-HHmmss");
        var first = "Screenshot-" + stamp + ".png";
        if (!ContainsName(existingNames, first))
            return first;

        for (var n = 2; ; n++)
        {
            var candidate = "Screenshot-" + stamp + "-" + n + ".png";
            if (!ContainsName(existingNames, candidate))
                return candidate;
        }
    }

    public static IReadOnlyList<ScreenshotMark> Undo(IReadOnlyList<ScreenshotMark> marks)
    {
        if (marks.Count == 0)
            return marks;
        var kept = new ScreenshotMark[marks.Count - 1];
        for (var i = 0; i < kept.Length; i++)
            kept[i] = marks[i];
        return kept;
    }

    private static bool ContainsName(IReadOnlyCollection<string> existingNames, string name)
    {
        foreach (var existing in existingNames)
        {
            if (existing.Equals(name, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
```

In `src/Toolkit.Core/SettingsDocument.cs`, add after `LastRegistryPath`:

```csharp
public string ScreenshotColor { get; set; } = "Red";
public int ScreenshotThickness { get; set; } = 4;
```

In `FromJson`, after `document.LastRegistryPath ??= "";`:

```csharp
var color = ScreenshotService.ParseColor(document.ScreenshotColor ?? "");
document.ScreenshotColor = color.Ok ? color.Value! : "Red";
var thickness = ScreenshotService.ParseThickness(document.ScreenshotThickness);
document.ScreenshotThickness = thickness.Ok ? thickness.Value : 4;
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test`

Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/Toolkit.Core/ScreenshotPoint.cs src/Toolkit.Core/ScreenshotRect.cs src/Toolkit.Core/ScreenshotMark.cs src/Toolkit.Core/ScreenshotService.cs src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/ScreenshotServiceTests.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: add screenshot markup rules"
```

Set the author environment variables from Global Constraints on that commit.

---

### Task 2: Capture, hotkey, and the screenshot view

**Files:**
- Create: `src/Toolkit.App/Tools/Screenshot/CapturedImage.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/IScreenCapture.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/WindowsScreenCapture.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/PrintScreenHotkey.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotRenderer.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotToolModule.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotViewModel.cs`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotView.xaml`
- Create: `src/Toolkit.App/Tools/Screenshot/ScreenshotView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `ScreenshotService`, `ScreenshotMark`, `ScreenshotPoint`, `ScreenshotRect`, `CapturedImage` is produced here, `SettingsDocument.ScreenshotColor`, `SettingsDocument.ScreenshotThickness`
- Produces: sidebar tool `screenshot`, Print Screen region capture while Toolkit is open

- [ ] **Step 1: Write capture, render, and hotkey types**

Create `src/Toolkit.App/Tools/Screenshot/CapturedImage.cs`:

```csharp
namespace Toolkit.App.Tools.Screenshot;

public sealed record CapturedImage(int Width, int Height, byte[] Pixels);
```

Create `src/Toolkit.App/Tools/Screenshot/IScreenCapture.cs`:

```csharp
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public interface IScreenCapture
{
    CoreResult<CapturedImage> CaptureRegion();
    CoreResult<CapturedImage> CaptureWindow();
    CoreResult<CapturedImage> CaptureFullScreen();
}
```

Create `src/Toolkit.App/Tools/Screenshot/WindowsScreenCapture.cs`. Hide `Application.Current.MainWindow` for every capture and show it again in `finally`. Use physical pixels from `GetSystemMetrics`. Copy pixels with `BitBlt` from the screen DC into a 32-bit top-down DIB. Region capture covers the virtual desktop with a dim topmost overlay, waits for a drag or Escape, then calls `ScreenshotService.ClampRegion`. A clamped region with width or height less than 1 returns `The capture was canceled.` Window capture waits for a left click or Escape, takes the root window under the cursor with `WindowFromPoint` and `GetAncestor(..., 2)`, and copies that window's visible rectangle. A click with no window returns `The screenshot could not be taken.` Full screen copies the virtual desktop immediately after hide. Escape returns `The capture was canceled.` Any other failure returns `The screenshot could not be taken.`

```csharp
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public sealed class WindowsScreenCapture : IScreenCapture
{
    private const int SmXVirtualScreen = 76;
    private const int SmYVirtualScreen = 77;
    private const int SmCxVirtualScreen = 78;
    private const int SmCyVirtualScreen = 79;
    private const int VkLButton = 0x01;
    private const int VkEscape = 0x1B;
    private const int SrcCopy = 0x00CC0020;
    private const uint DibRgbColors = 0;
    private const uint BiRgb = 0;

    public CoreResult<CapturedImage> CaptureRegion() =>
        CaptureHidden(() => DragRegion(VirtualDesktop()));

    public CoreResult<CapturedImage> CaptureWindow()
    {
        return CaptureHidden(() =>
        {
            WaitForRelease(VkLButton);
            while (true)
            {
                if (KeyDown(VkEscape))
                    return CoreResult<CapturedImage>.Fail("The capture was canceled.");
                if (KeyDown(VkLButton))
                {
                    if (!GetCursorPos(out var point))
                        return FailRead();
                    var hwnd = GetAncestor(WindowFromPoint(point), 2);
                    if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var rect))
                        return FailRead();
                    var region = new ScreenshotRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
                    if (region.Width < 1 || region.Height < 1)
                        return FailRead();
                    WaitForRelease(VkLButton);
                    return CopyScreen(region);
                }

                Thread.Sleep(10);
            }
        });
    }

    public CoreResult<CapturedImage> CaptureFullScreen() =>
        CaptureHidden(() => CopyScreen(VirtualDesktop()));

    private static CoreResult<CapturedImage> CaptureHidden(Func<CoreResult<CapturedImage>> capture)
    {
        var window = Application.Current.MainWindow;
        if (window is null)
            return FailRead();
        window.Hide();
        try
        {
            Thread.Sleep(50);
            return capture();
        }
        catch (Exception)
        {
            return FailRead();
        }
        finally
        {
            window.Show();
            window.Activate();
        }
    }

    private static CoreResult<CapturedImage> DragRegion(ScreenshotRect desktop)
    {
        ScreenshotRect? selected = null;
        var canceled = false;
        var overlay = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = new SolidColorBrush(Color.FromArgb(80, 0, 0, 0)),
            Topmost = true,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize,
            Left = desktop.X,
            Top = desktop.Y,
            Width = desktop.Width,
            Height = desktop.Height,
            Cursor = Cursors.Cross
        };
        var start = new Point();
        var dragging = false;
        overlay.MouseLeftButtonDown += (_, e) =>
        {
            dragging = true;
            start = e.GetPosition(overlay);
            overlay.CaptureMouse();
        };
        overlay.MouseLeftButtonUp += (_, e) =>
        {
            if (!dragging)
                return;
            dragging = false;
            overlay.ReleaseMouseCapture();
            var end = e.GetPosition(overlay);
            selected = new ScreenshotRect(
                desktop.X + (int)Math.Round(start.X),
                desktop.Y + (int)Math.Round(start.Y),
                (int)Math.Round(end.X - start.X),
                (int)Math.Round(end.Y - start.Y));
            overlay.Close();
        };
        overlay.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape)
                return;
            canceled = true;
            overlay.Close();
        };
        overlay.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(overlay).Handle;
            SetWindowPos(hwnd, new IntPtr(-1), desktop.X, desktop.Y, desktop.Width, desktop.Height, 0x0040);
        };
        overlay.Loaded += (_, _) => overlay.Activate();
        overlay.ShowDialog();
        if (canceled || selected is null)
            return CoreResult<CapturedImage>.Fail("The capture was canceled.");
        var clamped = ScreenshotService.ClampRegion(selected, desktop);
        if (clamped.Width < 1 || clamped.Height < 1)
            return CoreResult<CapturedImage>.Fail("The capture was canceled.");
        return CopyScreen(clamped);
    }

    private static CoreResult<CapturedImage> CopyScreen(ScreenshotRect region)
    {
        var hdcScreen = GetDC(IntPtr.Zero);
        if (hdcScreen == IntPtr.Zero)
            return FailRead();
        var hdcMem = CreateCompatibleDC(hdcScreen);
        if (hdcMem == IntPtr.Zero)
        {
            ReleaseDC(IntPtr.Zero, hdcScreen);
            return FailRead();
        }

        var info = new BitmapInfo
        {
            Header = new BitmapInfoHeader
            {
                Size = Marshal.SizeOf<BitmapInfoHeader>(),
                Width = region.Width,
                Height = -region.Height,
                Planes = 1,
                BitCount = 32,
                Compression = BiRgb
            }
        };
        var bits = IntPtr.Zero;
        var bitmap = CreateDIBSection(hdcMem, ref info, DibRgbColors, out bits, IntPtr.Zero, 0);
        if (bitmap == IntPtr.Zero || bits == IntPtr.Zero)
        {
            DeleteDC(hdcMem);
            ReleaseDC(IntPtr.Zero, hdcScreen);
            return FailRead();
        }

        var old = SelectObject(hdcMem, bitmap);
        try
        {
            if (!BitBlt(hdcMem, 0, 0, region.Width, region.Height, hdcScreen, region.X, region.Y, SrcCopy))
                return FailRead();
            var stride = region.Width * 4;
            var pixels = new byte[stride * region.Height];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            return CoreResult<CapturedImage>.Success(new CapturedImage(region.Width, region.Height, pixels));
        }
        finally
        {
            SelectObject(hdcMem, old);
            DeleteObject(bitmap);
            DeleteDC(hdcMem);
            ReleaseDC(IntPtr.Zero, hdcScreen);
        }
    }

    private static ScreenshotRect VirtualDesktop() =>
        new(
            GetSystemMetrics(SmXVirtualScreen),
            GetSystemMetrics(SmYVirtualScreen),
            GetSystemMetrics(SmCxVirtualScreen),
            GetSystemMetrics(SmCyVirtualScreen));

    private static void WaitForRelease(int key)
    {
        while (KeyDown(key))
            Thread.Sleep(10);
    }

    private static bool KeyDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    private static CoreResult<CapturedImage> FailRead() =>
        CoreResult<CapturedImage>.Fail("The screenshot could not be taken.");

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public uint Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ClrUsed;
        public int ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public BitmapInfoHeader Header;
        public uint Colors;
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int width, int height, IntPtr hdcSrc, int xSrc, int ySrc, int rop);
}
```

Create `src/Toolkit.App/Tools/Screenshot/PrintScreenHotkey.cs`:

```csharp
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Toolkit.App.Tools.Screenshot;

public sealed class PrintScreenHotkey : IDisposable
{
    private const int HotkeyId = 0x5321;
    private const int WmHotkey = 0x0312;
    private const uint VkSnapshot = 0x2C;
    private HwndSource? _source;
    private IntPtr _hwnd;
    private bool _registered;

    public event Action? Pressed;

    public bool Register(IntPtr hwnd)
    {
        Unregister();
        _hwnd = hwnd;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(Hook);
        _registered = RegisterHotKey(hwnd, HotkeyId, 0, VkSnapshot);
        return _registered;
    }

    public void Dispose() => Unregister();

    private void Unregister()
    {
        if (_registered)
            UnregisterHotKey(_hwnd, HotkeyId);
        _registered = false;
        _source?.RemoveHook(Hook);
        _source = null;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke();
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
```

Create `src/Toolkit.App/Tools/Screenshot/ScreenshotRenderer.cs`. Flatten marks onto a copy of the BGRA pixels and return a `BitmapSource`. Map colors as Red `(255,0,0)`, Orange `(255,140,0)`, Yellow `(255,215,0)`, Green `(0,160,0)`, Blue `(0,102,255)`, Black `(0,0,0)`. Draw arrow, rectangle, pen, and text with the mark thickness. Draw highlight as a filled rectangle at 40 percent opacity. For pixelate, call `ScreenshotService.Pixelate` on the working buffer using the mark's two corner points as the region.

```csharp
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public static class ScreenshotRenderer
{
    public static BitmapSource ToBitmap(CapturedImage image, IReadOnlyList<ScreenshotMark> marks)
    {
        var pixels = (byte[])image.Pixels.Clone();
        foreach (var mark in marks)
        {
            if (mark.Kind != "Pixelate" || mark.Points.Count < 2)
                continue;
            ScreenshotService.Pixelate(
                pixels,
                image.Width,
                image.Height,
                image.Width * 4,
                RegionOf(mark));
        }

        var bitmap = BitmapSource.Create(
            image.Width,
            image.Height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            image.Width * 4);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(bitmap, new Rect(0, 0, image.Width, image.Height));
            foreach (var mark in marks)
                Draw(dc, mark);
        }

        var rendered = new RenderTargetBitmap(image.Width, image.Height, 96, 96, PixelFormats.Pbgra32);
        rendered.Render(visual);
        rendered.Freeze();
        return rendered;
    }

    public static ScreenshotRect RegionOf(ScreenshotMark mark)
    {
        var a = mark.Points[0];
        var b = mark.Points[1];
        return new ScreenshotRect(a.X, a.Y, b.X - a.X, b.Y - a.Y);
    }

    private static void Draw(DrawingContext dc, ScreenshotMark mark)
    {
        if (mark.Kind == "Pixelate" || mark.Points.Count == 0)
            return;
        var color = ToColor(mark.Color);
        if (mark.Kind == "Highlight" && mark.Points.Count >= 2)
        {
            var region = ScreenshotService.ClampRegion(
                RegionOf(mark),
                new ScreenshotRect(0, 0, int.MaxValue / 4, int.MaxValue / 4));
            dc.DrawRectangle(
                new SolidColorBrush(Color.FromArgb(102, color.R, color.G, color.B)),
                null,
                new Rect(region.X, region.Y, region.Width, region.Height));
            return;
        }

        var pen = new Pen(new SolidColorBrush(color), mark.Thickness);
        if (mark.Kind == "Pen")
        {
            for (var i = 1; i < mark.Points.Count; i++)
            {
                dc.DrawLine(
                    pen,
                    new Point(mark.Points[i - 1].X, mark.Points[i - 1].Y),
                    new Point(mark.Points[i].X, mark.Points[i].Y));
            }

            return;
        }

        if (mark.Kind == "Text")
        {
            var text = new FormattedText(
                mark.Text,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                16 + mark.Thickness,
                new SolidColorBrush(color),
                1.25);
            dc.DrawText(text, new Point(mark.Points[0].X, mark.Points[0].Y));
            return;
        }

        if (mark.Points.Count < 2)
            return;
        var start = new Point(mark.Points[0].X, mark.Points[0].Y);
        var end = new Point(mark.Points[1].X, mark.Points[1].Y);
        if (mark.Kind == "Rectangle")
        {
            var region = ScreenshotService.ClampRegion(
                RegionOf(mark),
                new ScreenshotRect(0, 0, int.MaxValue / 4, int.MaxValue / 4));
            dc.DrawRectangle(null, pen, new Rect(region.X, region.Y, region.Width, region.Height));
            return;
        }

        dc.DrawLine(pen, start, end);
        var angle = Math.Atan2(end.Y - start.Y, end.X - start.X);
        var head = 8 + mark.Thickness;
        var left = new Point(
            end.X - head * Math.Cos(angle - Math.PI / 6),
            end.Y - head * Math.Sin(angle - Math.PI / 6));
        var right = new Point(
            end.X - head * Math.Cos(angle + Math.PI / 6),
            end.Y - head * Math.Sin(angle + Math.PI / 6));
        dc.DrawLine(pen, end, left);
        dc.DrawLine(pen, end, right);
    }

    private static Color ToColor(string name) => name switch
    {
        "Orange" => Color.FromRgb(255, 140, 0),
        "Yellow" => Color.FromRgb(255, 215, 0),
        "Green" => Color.FromRgb(0, 160, 0),
        "Blue" => Color.FromRgb(0, 102, 255),
        "Black" => Color.FromRgb(0, 0, 0),
        _ => Color.FromRgb(255, 0, 0)
    };
}
```

- [ ] **Step 2: Write the view model, view, and module**

Create `src/Toolkit.App/Tools/Screenshot/ScreenshotViewModel.cs`:

```csharp
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public sealed class ScreenshotViewModel : ViewModelBase
{
    private readonly SettingsDocument _settings;
    private readonly ISettingsStore _store;
    private readonly IScreenCapture _capture;
    private CapturedImage? _image;
    private readonly List<ScreenshotMark> _marks = [];
    private BitmapSource? _preview;
    private string _tool = "Arrow";
    private string _color;
    private int _thickness;
    private string _pendingText = "";
    private ScreenshotPoint? _textOrigin;

    public ScreenshotViewModel(SettingsDocument settings, ISettingsStore store, IScreenCapture capture)
    {
        _settings = settings;
        _store = store;
        _capture = capture;
        var color = ScreenshotService.ParseColor(settings.ScreenshotColor);
        _color = color.Ok ? color.Value! : "Red";
        var thickness = ScreenshotService.ParseThickness(settings.ScreenshotThickness);
        _thickness = thickness.Ok ? thickness.Value : 4;
        RegionCommand = new RelayCommand(() => Capture(_capture.CaptureRegion), OnError);
        WindowCommand = new RelayCommand(() => Capture(_capture.CaptureWindow), OnError);
        FullScreenCommand = new RelayCommand(() => Capture(_capture.CaptureFullScreen), OnError);
        DoneCommand = new RelayCommand(Done, OnError);
        UndoCommand = new RelayCommand(Undo, OnError);
        ClearCommand = new RelayCommand(Clear, OnError);
        ArrowCommand = new RelayCommand(() => Tool = "Arrow", OnError);
        RectangleCommand = new RelayCommand(() => Tool = "Rectangle", OnError);
        PenCommand = new RelayCommand(() => Tool = "Pen", OnError);
        TextCommand = new RelayCommand(() => Tool = "Text", OnError);
        HighlightCommand = new RelayCommand(() => Tool = "Highlight", OnError);
        PixelateCommand = new RelayCommand(() => Tool = "Pixelate", OnError);
    }

    public BitmapSource? Preview { get => _preview; private set => Set(ref _preview, value); }
    public string Tool { get => _tool; private set => Set(ref _tool, value); }
    public string Color { get => _color; set => SetColor(value); }
    public int Thickness { get => _thickness; set => SetThickness(value); }
    public string ThicknessChoice
    {
        get => Thickness.ToString();
        set
        {
            if (int.TryParse(value, out var thickness))
                Thickness = thickness;
        }
    }
    public string PendingText { get => _pendingText; set => Set(ref _pendingText, value); }
    public ICommand RegionCommand { get; }
    public ICommand WindowCommand { get; }
    public ICommand FullScreenCommand { get; }
    public ICommand DoneCommand { get; }
    public ICommand UndoCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand ArrowCommand { get; }
    public ICommand RectangleCommand { get; }
    public ICommand PenCommand { get; }
    public ICommand TextCommand { get; }
    public ICommand HighlightCommand { get; }
    public ICommand PixelateCommand { get; }

    public void CaptureRegion() => Capture(_capture.CaptureRegion);

    public void AddStroke(IReadOnlyList<ScreenshotPoint> points)
    {
        if (_image is null || points.Count == 0)
            return;
        if (Tool == "Text")
        {
            _textOrigin = points[0];
            PendingText = "";
            return;
        }

        if (Tool == "Pixelate")
        {
            if (points.Count < 2)
                return;
            var region = ScreenshotService.ClampRegion(
                ScreenshotRenderer.RegionOf(new ScreenshotMark("Pixelate", Color, Thickness, points, "")),
                new ScreenshotRect(0, 0, _image.Width, _image.Height));
            if (region.Width < 2 || region.Height < 2)
                return;
        }

        _marks.Add(new ScreenshotMark(Tool, Color, Thickness, points, ""));
        RefreshPreview();
    }

    public void CommitText()
    {
        if (_image is null || _textOrigin is null)
            return;
        var origin = _textOrigin.Value;
        var text = PendingText;
        _textOrigin = null;
        PendingText = "";
        if (text.Length == 0)
            return;
        _marks.Add(new ScreenshotMark("Text", Color, Thickness, [origin], text));
        RefreshPreview();
    }

    public void AcceptCapture(CapturedImage image)
    {
        _image = image;
        _marks.Clear();
        CancelText();
        RefreshPreview();
        Status = "";
    }

    public void CancelText()
    {
        _textOrigin = null;
        PendingText = "";
    }

    public void SaveStyle()
    {
        _settings.ScreenshotColor = Color;
        _settings.ScreenshotThickness = Thickness;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void Capture(Func<CoreResult<CapturedImage>> capture)
    {
        var result = capture();
        if (!result.Ok)
        {
            if (result.Error != "The capture was canceled.")
                Status = result.Error!;
            return;
        }

        AcceptCapture(result.Value!);
    }

    private void Undo()
    {
        var kept = ScreenshotService.Undo(_marks);
        _marks.Clear();
        _marks.AddRange(kept);
        RefreshPreview();
    }

    private void Clear()
    {
        _marks.Clear();
        RefreshPreview();
    }

    private void Done()
    {
        if (_image is null)
        {
            Status = "There is nothing to save.";
            return;
        }

        var flattened = ScreenshotRenderer.ToBitmap(_image, _marks);
        var copyFailed = false;
        var saveFailed = false;
        try
        {
            Clipboard.SetImage(flattened);
        }
        catch (Exception)
        {
            copyFailed = true;
        }

        try
        {
            var folder = Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures),
                "Screenshots");
            Directory.CreateDirectory(folder);
            var existing = Directory.GetFiles(folder).Select(Path.GetFileName).Where(name => name is not null).Cast<string>().ToArray();
            var path = Path.Combine(folder, ScreenshotService.FileName(DateTime.Now, existing));
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(flattened));
            using var stream = File.Create(path);
            encoder.Save(stream);
        }
        catch (Exception)
        {
            saveFailed = true;
        }

        if (copyFailed && saveFailed)
            Status = "The image could not be copied. The image could not be saved.";
        else if (copyFailed)
            Status = "The image could not be copied.";
        else if (saveFailed)
            Status = "The image could not be saved.";
        else
            Status = "Copied and saved.";
        Preview = flattened;
        _image = FromBitmap(flattened);
        _marks.Clear();
    }

    private void RefreshPreview()
    {
        if (_image is null)
        {
            Preview = null;
            return;
        }

        Preview = ScreenshotRenderer.ToBitmap(_image, _marks);
    }

    private void SetColor(string value)
    {
        var parsed = ScreenshotService.ParseColor(value);
        if (!parsed.Ok)
            return;
        Set(ref _color, parsed.Value!, nameof(Color));
    }

    private void SetThickness(int value)
    {
        var parsed = ScreenshotService.ParseThickness(value);
        if (!parsed.Ok)
            return;
        Set(ref _thickness, parsed.Value, nameof(Thickness));
    }

    private static CapturedImage FromBitmap(BitmapSource bitmap)
    {
        var converted = new FormatConvertedBitmap(bitmap, System.Windows.Media.PixelFormats.Bgra32, null, 0);
        var stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        return new CapturedImage(converted.PixelWidth, converted.PixelHeight, pixels);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/Screenshot/ScreenshotView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Screenshot.ScreenshotView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             Unloaded="OnUnloaded"
             Focusable="True">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <Button Content="Region" Command="{Binding RegionCommand}" Padding="12,4" Margin="0,0,8,0" />
      <Button Content="Window" Command="{Binding WindowCommand}" Padding="12,4" Margin="0,0,8,0" />
      <Button Content="Full screen" Command="{Binding FullScreenCommand}" Padding="12,4" Margin="0,0,8,0" />
      <Button Content="Done" Command="{Binding DoneCommand}" Padding="12,4" />
    </StackPanel>
    <DockPanel>
      <StackPanel DockPanel.Dock="Left" Width="110" Margin="0,0,8,0">
        <Button Content="Arrow" Command="{Binding ArrowCommand}" Margin="0,0,0,4" />
        <Button Content="Rectangle" Command="{Binding RectangleCommand}" Margin="0,0,0,4" />
        <Button Content="Pen" Command="{Binding PenCommand}" Margin="0,0,0,4" />
        <Button Content="Text" Command="{Binding TextCommand}" Margin="0,0,0,4" />
        <Button Content="Highlight" Command="{Binding HighlightCommand}" Margin="0,0,0,4" />
        <Button Content="Pixelate" Command="{Binding PixelateCommand}" Margin="0,0,0,8" />
        <ComboBox SelectedValue="{Binding Color}" SelectedValuePath="Content" Margin="0,0,0,4">
          <ComboBoxItem>Red</ComboBoxItem>
          <ComboBoxItem>Orange</ComboBoxItem>
          <ComboBoxItem>Yellow</ComboBoxItem>
          <ComboBoxItem>Green</ComboBoxItem>
          <ComboBoxItem>Blue</ComboBoxItem>
          <ComboBoxItem>Black</ComboBoxItem>
        </ComboBox>
        <ComboBox SelectedValue="{Binding ThicknessChoice}" SelectedValuePath="Content" Margin="0,0,0,8">
          <ComboBoxItem>2</ComboBoxItem>
          <ComboBoxItem>4</ComboBoxItem>
          <ComboBoxItem>8</ComboBoxItem>
        </ComboBox>
        <Button Content="Undo" Command="{Binding UndoCommand}" Margin="0,0,0,4" />
        <Button Content="Clear" Command="{Binding ClearCommand}" />
        <TextBox Margin="0,8,0,0" Text="{Binding PendingText, UpdateSourceTrigger=PropertyChanged}" KeyDown="OnTextKeyDown" />
      </StackPanel>
      <Border BorderBrush="Gray" BorderThickness="1" Background="#222">
        <Image x:Name="CanvasImage"
               Source="{Binding Preview}"
               Stretch="None"
               MouseLeftButtonDown="OnCanvasDown"
               MouseMove="OnCanvasMove"
               MouseLeftButtonUp="OnCanvasUp" />
      </Border>
    </DockPanel>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Screenshot/ScreenshotView.xaml.cs`:

```csharp
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public partial class ScreenshotView : UserControl
{
    private readonly ScreenshotViewModel _model;
    private readonly List<ScreenshotPoint> _points = [];
    private bool _drawing;

    public ScreenshotView(ScreenshotViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    public void CaptureRegion() => _model.CaptureRegion();

    public void AcceptCapture(CapturedImage image) => _model.AcceptCapture(image);

    private void OnCanvasDown(object sender, MouseButtonEventArgs e)
    {
        if (_model.Preview is null)
            return;
        _drawing = true;
        _points.Clear();
        _points.Add(PointOf(e));
        CanvasImage.CaptureMouse();
    }

    private void OnCanvasMove(object sender, MouseEventArgs e)
    {
        if (!_drawing || _model.Tool != "Pen")
            return;
        _points.Add(PointOf(e));
    }

    private void OnCanvasUp(object sender, MouseButtonEventArgs e)
    {
        if (!_drawing)
            return;
        _drawing = false;
        CanvasImage.ReleaseMouseCapture();
        if (_model.Tool != "Pen")
            _points.Add(PointOf(e));
        _model.AddStroke(_points.ToArray());
        _points.Clear();
    }

    private void OnTextKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            _model.CommitText();
        if (e.Key == Key.Escape)
            _model.CancelText();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => _model.SaveStyle();

    private ScreenshotPoint PointOf(MouseEventArgs e)
    {
        var point = e.GetPosition(CanvasImage);
        return new ScreenshotPoint((int)Math.Round(point.X), (int)Math.Round(point.Y));
    }
}
```

Create `src/Toolkit.App/Tools/Screenshot/ScreenshotToolModule.cs`:

```csharp
using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public sealed class ScreenshotToolModule : IToolModule
{
    public string Id => "screenshot";
    public string Title => "Screenshot and Annotation";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ScreenshotView(new ScreenshotViewModel(settings, store, new WindowsScreenCapture()));
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`:

- Add `using Toolkit.App.Tools.Screenshot;`
- Add fields `private readonly PrintScreenHotkey _printScreen = new();` and `private bool _hotkeyFailed;`
- Register `new ScreenshotToolModule()` after `new RegistryToolModule()`.
- In `OnLoaded`, after starting the clipboard watcher, call `_hotkeyFailed = !_printScreen.Register(hwnd);` and `_printScreen.Pressed += OnPrintScreen;`
- In `OnClosed`, call `_printScreen.Dispose();` before saving settings.
- Add:

```csharp
    private void OnPrintScreen()
    {
        var capture = new WindowsScreenCapture().CaptureRegion();
        if (!capture.Ok)
        {
            if (capture.Error != "The capture was canceled." &&
                ToolContent.Content is FrameworkElement { DataContext: ViewModelBase model })
                model.Status = capture.Error!;
            return;
        }

        var module = _modules.First(item => item.Id == "screenshot");
        if (!Equals(ToolList.SelectedItem, module))
            ToolList.SelectedItem = module;
        if (ToolContent.Content is ScreenshotView view)
            view.AcceptCapture(capture.Value!);
    }
```

- After `ShowModule`, if `_hotkeyFailed` and the screenshot tool is selected, set status `The Print Screen hotkey is unavailable.`

- [ ] **Step 3: Build and test**

Run: `dotnet test`

Expected: PASS

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: success with 0 errors.

- [ ] **Step 4: Check the view by hand**

Run the app. Select Screenshot and Annotation. Capture a region, draw an arrow, undo it, draw a rectangle, pixelate a small area, add text, then press Done. Confirm the image is on the clipboard and a PNG appears under Pictures\Screenshots. Start another region capture, press Escape, and confirm the previous image stays. Capture a window by clicking it. Capture the full screen. Press Print Screen from another tool and confirm a region capture starts. Leave the tool, come back, and confirm the last color and thickness are restored. Do not commit `toolkit-settings.json` or the saved PNG files.

- [ ] **Step 5: Commit**

```bash
git add src/Toolkit.App/Tools/Screenshot src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add screenshot and annotation"
```

Set the author environment variables from Global Constraints on that commit.
