using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Startup;

public sealed class StartupToolModule : IToolModule
{
    public string Id => "startup";
    public string Title => "Startup and Services";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new StartupView(new StartupViewModel(settings, store, new WindowsStartupSource(), new WindowsServiceSource()));
}
