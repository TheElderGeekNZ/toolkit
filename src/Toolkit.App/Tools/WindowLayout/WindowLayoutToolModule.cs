using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public sealed class WindowLayoutToolModule : IToolModule
{
    public string Id => "window-layout";
    public string Title => "Window Layout Manager";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new WindowLayoutView(new WindowLayoutViewModel(settings, store, new WindowsWindowSource()));
}