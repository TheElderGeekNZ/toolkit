using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Snippets;

public sealed class TextExpanderToolModule : IToolModule
{
    public string Id => "snippets";
    public string Title => "Text Expander";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new TextExpanderView(new TextExpanderViewModel(settings, store));
}