using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Ping;

public sealed class PingToolModule : IToolModule
{
    public string Id => "ping";
    public string Title => "Ping";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new PingView(new PingViewModel(settings, store, new WindowsPingProbe()));
}
