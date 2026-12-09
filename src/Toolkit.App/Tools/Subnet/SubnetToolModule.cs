using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Subnet;

public sealed class SubnetToolModule : IToolModule
{
    public string Id => "subnet";
    public string Title => "Subnet Calculator";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new SubnetView(new SubnetViewModel(settings, store));
}
