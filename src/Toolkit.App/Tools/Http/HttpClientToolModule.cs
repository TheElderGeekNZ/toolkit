using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Http;

public sealed class HttpClientToolModule : IToolModule
{
    public string Id => "http";
    public string Title => "HTTP Client";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new HttpClientView(new HttpClientViewModel(settings, store, new WindowsHttpTransport()));
}
