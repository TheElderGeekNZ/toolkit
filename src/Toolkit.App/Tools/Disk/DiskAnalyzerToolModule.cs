using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Disk;

public sealed class DiskAnalyzerToolModule : IToolModule
{
    public string Id => "disk";
    public string Title => "Disk Analyzer";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new DiskAnalyzerView(new DiskAnalyzerViewModel(settings, store, new WindowsFolderListing()));
}
