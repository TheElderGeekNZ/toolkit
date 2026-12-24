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
