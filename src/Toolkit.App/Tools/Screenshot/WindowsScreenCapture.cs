using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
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
    private const int DwmwaExtendedFrameBounds = 9;
    private const int DwmwaTransitionsForcedDisabled = 3;
    private static int _captureDepth;

    internal static bool IsCapturing => _captureDepth > 0;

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
                    if (hwnd == IntPtr.Zero || !TryGetVisibleRect(hwnd, out var rect))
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
        var outermost = _captureDepth == 0;
        if (outermost)
        {
            DisableTransitions(window);
            window.Hide();
        }
        _captureDepth++;
        try
        {
            if (outermost)
                DwmFlush();
            return capture();
        }
        catch (Exception)
        {
            return FailRead();
        }
        finally
        {
            _captureDepth--;
            if (_captureDepth == 0)
            {
                window.Show();
                window.Activate();
            }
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
            WindowStartupLocation = WindowStartupLocation.Manual,
            Cursor = Cursors.Cross,
            Focusable = true
        };
        var selection = new Rectangle
        {
            Stroke = Brushes.White,
            StrokeThickness = 1,
            Fill = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        var canvas = new Canvas();
        canvas.Children.Add(selection);
        overlay.Content = canvas;

        Point start = default;
        var dragging = false;

        void PlaceOverlay()
        {
            var hwnd = new WindowInteropHelper(overlay).Handle;
            if (hwnd == IntPtr.Zero)
                return;
            var dpi = VisualTreeHelper.GetDpi(overlay);
            overlay.Left = desktop.X / dpi.DpiScaleX;
            overlay.Top = desktop.Y / dpi.DpiScaleY;
            overlay.Width = desktop.Width / dpi.DpiScaleX;
            overlay.Height = desktop.Height / dpi.DpiScaleY;
            SetWindowPos(hwnd, new IntPtr(-1), desktop.X, desktop.Y, desktop.Width, desktop.Height, 0x0040);
        }

        void ShowSelection(Point from, Point to)
        {
            var hwnd = new WindowInteropHelper(overlay).Handle;
            if (hwnd == IntPtr.Zero)
                return;
            var a = from;
            var b = to;
            ScreenToClient(hwnd, ref a);
            ScreenToClient(hwnd, ref b);
            var dpi = VisualTreeHelper.GetDpi(overlay);
            var left = Math.Min(a.X, b.X) / dpi.DpiScaleX;
            var top = Math.Min(a.Y, b.Y) / dpi.DpiScaleY;
            Canvas.SetLeft(selection, left);
            Canvas.SetTop(selection, top);
            selection.Width = Math.Abs(b.X - a.X) / dpi.DpiScaleX;
            selection.Height = Math.Abs(b.Y - a.Y) / dpi.DpiScaleY;
            selection.Visibility = Visibility.Visible;
        }

        overlay.MouseLeftButtonDown += (_, _) =>
        {
            if (!GetCursorPos(out start))
                return;
            dragging = true;
            overlay.CaptureMouse();
            ShowSelection(start, start);
        };
        overlay.MouseMove += (_, _) =>
        {
            if (!dragging || !GetCursorPos(out var current))
                return;
            ShowSelection(start, current);
        };
        overlay.MouseLeftButtonUp += (_, _) =>
        {
            if (!dragging)
                return;
            dragging = false;
            overlay.ReleaseMouseCapture();
            if (!GetCursorPos(out var end))
            {
                overlay.Close();
                return;
            }

            selected = new ScreenshotRect(start.X, start.Y, end.X - start.X, end.Y - start.Y);
            overlay.Close();
        };
        overlay.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape)
                return;
            canceled = true;
            overlay.Close();
        };

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        timer.Tick += (_, _) =>
        {
            if (!KeyDown(VkEscape))
                return;
            canceled = true;
            overlay.Close();
        };

        overlay.SourceInitialized += (_, _) => PlaceOverlay();
        overlay.Loaded += (_, _) =>
        {
            PlaceOverlay();
            overlay.Activate();
            timer.Start();
        };
        overlay.ContentRendered += (_, _) => PlaceOverlay();
        overlay.Closed += (_, _) => timer.Stop();
        overlay.ShowDialog();
        timer.Stop();
        if (canceled || selected is null)
            return CoreResult<CapturedImage>.Fail("The capture was canceled.");
        var clamped = ScreenshotService.ClampRegion(selected, desktop);
        if (clamped.Width < 1 || clamped.Height < 1)
            return CoreResult<CapturedImage>.Fail("The capture was canceled.");
        return CopyScreen(clamped);
    }

    private static void DisableTransitions(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;
        var disabled = 1;
        DwmSetWindowAttribute(hwnd, DwmwaTransitionsForcedDisabled, ref disabled, sizeof(int));
    }

    private static bool TryGetVisibleRect(IntPtr hwnd, out Rect rect)
    {
        if (DwmGetWindowAttribute(hwnd, DwmwaExtendedFrameBounds, out rect, Marshal.SizeOf<Rect>()) == 0)
            return true;
        return GetWindowRect(hwnd, out rect);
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
        if (bitmap == IntPtr.Zero)
        {
            DeleteDC(hdcMem);
            ReleaseDC(IntPtr.Zero, hdcScreen);
            return FailRead();
        }

        if (bits == IntPtr.Zero)
        {
            DeleteObject(bitmap);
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
            for (var i = 3; i < pixels.Length; i += 4)
                pixels[i] = 255;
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
    private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out Rect pvAttribute, int cbAttribute);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();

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
