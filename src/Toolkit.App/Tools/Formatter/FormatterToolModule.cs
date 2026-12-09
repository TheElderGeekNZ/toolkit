using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Formatter;

public sealed class FormatterToolModule : IToolModule
{
    public string Id => "formatter";
    public string Title => "Formatter";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new FormatterView(new FormatterViewModel(settings, store));
}
