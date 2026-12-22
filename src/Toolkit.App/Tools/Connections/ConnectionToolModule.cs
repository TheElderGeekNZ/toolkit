using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Connections;

public sealed class ConnectionToolModule : IToolModule
{
    public string Id => "connections";
    public string Title => "Bandwidth and Connection Monitor";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ConnectionView(new ConnectionViewModel(settings, store, new WindowsConnectionSource()));
}
