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
