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
        var start = new System.Windows.Point();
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
