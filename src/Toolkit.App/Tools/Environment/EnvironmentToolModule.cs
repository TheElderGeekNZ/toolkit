using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Environment;

public sealed class EnvironmentToolModule : IToolModule
{
    public string Id => "environment";
    public string Title => "Environment Variables";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new EnvironmentView(new EnvironmentViewModel(new EnvironmentService(new WindowsEnvironmentStore())));
}
