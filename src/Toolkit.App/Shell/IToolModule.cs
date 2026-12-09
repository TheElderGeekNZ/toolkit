using System.Windows;
using Toolkit.Core;

namespace Toolkit.App.Shell;

public interface IToolModule
{
    string Id { get; }
    string Title { get; }
    FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store);
}
