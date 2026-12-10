using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Regex;

public sealed class RegexToolModule : IToolModule
{
    public string Id => "regex";
    public string Title => "Regex Tester";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new RegexView(new RegexViewModel(settings, store));
}
