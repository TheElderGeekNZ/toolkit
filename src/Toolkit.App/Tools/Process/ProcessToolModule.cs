using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Process;

public sealed class ProcessToolModule : IToolModule
{
    public string Id => "process";
    public string Title => "Process Manager";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ProcessView(new ProcessViewModel(settings, store, new WindowsProcessSource()));
}
