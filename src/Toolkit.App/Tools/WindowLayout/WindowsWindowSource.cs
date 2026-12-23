using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public sealed class WindowsWindowSource : IWindowSource
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    public CoreResult<IReadOnlyList<WindowSnapshot>> List()
    {
        try
        {
            var rows = new List<WindowSnapshot>();
            EnumWindows((hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd))
                    return true;
                if ((GetWindowLong(hwnd, GwlExStyle) & WsExToolWindow) != 0)
                    return true;
                GetWindowThreadProcessId(hwnd, out var pid);
                if (pid == (uint)global::System.Environment.ProcessId)
                    return true;
                var title = ReadTitle(hwnd);
                if (title.Length == 0)
                    return true;
                if (!GetWindowRect(hwnd, out var rect))
                    return true;
                var process = ReadProcess((int)pid);
                if (process.Length == 0)
                    return true;
                rows.Add(new WindowSnapshot(
                    process,
                    title,
                    rect.Left,
                    rect.Top,
                    rect.Right - rect.Left,
                    rect.Bottom - rect.Top,
                    IsZoomed(hwnd),
                    IsIconic(hwnd)));
                return true;
            }, IntPtr.Zero);
            return CoreResult<IReadOnlyList<WindowSnapshot>>.Success(rows);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<WindowSnapshot>>.Fail("The windows could not be read.");
        }
    }

    public CoreResult<IReadOnlyList<ScreenRect>> Screens()
    {
        try
        {
            var screens = new List<ScreenRect>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
            {
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref info))
                {
                    screens.Add(new ScreenRect(
                        info.Monitor.Left,
                        info.Monitor.Top,
                        info.Monitor.Right - info.Monitor.Left,
                        info.Monitor.Bottom - info.Monitor.Top));
                }

                return true;
            }, IntPtr.Zero);
            return CoreResult<IReadOnlyList<ScreenRect>>.Success(screens);
        }
        catch (Exception)
        {
            return CoreResult<IReadOnlyList<ScreenRect>>.Fail("The windows could not be moved.");
        }
    }

    public CoreResult<bool> Move(WindowSnapshot window, ScreenRect bounds)
    {
        try
        {
            var hwnd = Find(window);
            if (hwnd == IntPtr.Zero)
                return CoreResult<bool>.Fail("The windows could not be moved.");
            if (!SetWindowPos(hwnd, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SwpNoZOrder | SwpNoActivate))
                return CoreResult<bool>.Fail("The windows could not be moved.");
            return CoreResult<bool>.Success(true);
        }
        catch (Exception)
        {
            return CoreResult<bool>.Fail("The windows could not be moved.");
        }
    }

    private static IntPtr Find(WindowSnapshot target)
    {
        var found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd))
                return true;
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == (uint)global::System.Environment.ProcessId)
                return true;
            var title = ReadTitle(hwnd);
            var process = ReadProcess((int)pid);
            if (string.Equals(process, target.ProcessName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(title, target.Title, StringComparison.Ordinal))
            {
                found = hwnd;
                return false;
            }

            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static string ReadTitle(IntPtr hwnd)
    {
        var length = GetWindowTextLength(hwnd);
        if (length <= 0)
            return "";
        var text = new StringBuilder(length + 1);
        return GetWindowText(hwnd, text, text.Capacity) > 0 ? text.ToString() : "";
    }

    private static string ReadProcess(int pid)
    {
        try
        {
            using var process = global::System.Diagnostics.Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch (Exception)
        {
            return "";
        }
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}