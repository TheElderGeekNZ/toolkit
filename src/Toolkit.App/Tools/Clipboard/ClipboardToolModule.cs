using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Clipboard;

public sealed class ClipboardToolModule : IToolModule
{
    private readonly ClipboardCatalog _catalog;
    private readonly IClipboardSource _source;

    public ClipboardToolModule(ClipboardCatalog catalog, IClipboardSource source)
    {
        _catalog = catalog;
        _source = source;
    }

    public string Id => "clipboard";
    public string Title => "Clipboard History";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ClipboardView(new ClipboardViewModel(_catalog, store, _source));
}
