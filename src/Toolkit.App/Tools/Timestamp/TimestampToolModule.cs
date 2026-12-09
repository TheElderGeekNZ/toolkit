using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Timestamp;

public sealed class TimestampToolModule : IToolModule
{
    public string Id => "timestamp";
    public string Title => "Timestamp Converter";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new TimestampView(new TimestampViewModel(settings, store));
}
