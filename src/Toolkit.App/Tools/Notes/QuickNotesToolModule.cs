using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Notes;

public sealed class QuickNotesToolModule : IToolModule
{
    public string Id => "notes";
    public string Title => "Quick Notes";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new QuickNotesView(new QuickNotesViewModel(settings, store));
}