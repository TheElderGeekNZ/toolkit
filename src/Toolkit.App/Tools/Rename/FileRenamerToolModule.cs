using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Rename;

public sealed class FileRenamerToolModule : IToolModule
{
    public string Id => "rename";
    public string Title => "File Renamer";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new FileRenamerView(new FileRenamerViewModel(settings, store, new WindowsFolderRename()));
}