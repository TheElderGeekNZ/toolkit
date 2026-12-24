using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Registry;

public sealed class RegistryToolModule : IToolModule
{
    public string Id => "registry";
    public string Title => "Registry Viewer";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new RegistryView(new RegistryViewModel(settings, store, new WindowsRegistrySource()));
}
