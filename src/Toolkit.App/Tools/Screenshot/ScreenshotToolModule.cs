using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public sealed class ScreenshotToolModule : IToolModule
{
    public string Id => "screenshot";
    public string Title => "Screenshot and Annotation";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ScreenshotView(new ScreenshotViewModel(settings, store, new WindowsScreenCapture()));
}
