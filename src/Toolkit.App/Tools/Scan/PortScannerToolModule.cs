using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Scan;

public sealed class PortScannerToolModule : IToolModule
{
    public string Id => "scan";
    public string Title => "Port Scanner";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new PortScannerView(new PortScannerViewModel(settings, store, new WindowsPortProbe()));
}
