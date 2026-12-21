using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Duplicates;

public sealed class DuplicateFinderToolModule : IToolModule
{
    public string Id => "duplicates";
    public string Title => "Duplicate Finder";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new DuplicateFinderView(new DuplicateFinderViewModel(settings, store, new WindowsDuplicateScan()));
}
