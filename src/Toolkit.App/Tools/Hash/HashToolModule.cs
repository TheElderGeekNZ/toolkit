using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Hash;

public sealed class HashToolModule : IToolModule
{
    public string Id => "hash-encoding";
    public string Title => "Hash & Encoding";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store)
    {
        var model = new HashViewModel(settings, store);
        return new HashView(model);
    }
}
