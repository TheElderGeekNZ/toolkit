using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.CodeSnippets;

public sealed class CodeSnippetsToolModule : IToolModule
{
    public string Id => "code-snippets";
    public string Title => "Code Snippets";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new CodeSnippetsView(new CodeSnippetsViewModel(settings, store));
}
