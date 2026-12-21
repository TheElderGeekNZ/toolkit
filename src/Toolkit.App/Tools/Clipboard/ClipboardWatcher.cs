using System.Runtime.InteropServices;
using System.Windows.Interop;
using Toolkit.Core;

namespace Toolkit.App.Tools.Clipboard;

public sealed class ClipboardWatcher
{
    private const int WmClipboardUpdate = 0x031D;

    private readonly ClipboardCatalog _catalog;
    private readonly IClipboardSource _source;
    private readonly Action<bool> _onChanged;
    private HwndSource? _hwndSource;
    private IntPtr _hwnd;

    public ClipboardWatcher(ClipboardCatalog catalog, IClipboardSource source, Action<bool> onChanged)
    {
        _catalog = catalog;
        _source = source;
        _onChanged = onChanged;
    }

    public void Start(IntPtr hwnd)
    {
        if (_hwndSource is not null)
            return;

        _hwnd = hwnd;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(Hook);
        AddClipboardFormatListener(hwnd);
    }

    public void Stop()
    {
        if (_hwnd != IntPtr.Zero)
            RemoveClipboardFormatListener(_hwnd);
        _hwndSource?.RemoveHook(Hook);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmClipboardUpdate)
            return IntPtr.Zero;

        var read = _source.ReadText();
        if (!read.Ok)
        {
            _onChanged(false);
            return IntPtr.Zero;
        }

        _catalog.Add(read.Value ?? "", DateTimeOffset.UtcNow);
        _onChanged(true);
        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
}
