using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Resources;

public sealed class ResourceToolModule : IToolModule
{
    public string Id => "resources";
    public string Title => "System Resource Dashboard";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ResourceView(new ResourceViewModel(settings, store, new WindowsResourceProbe()));
}
