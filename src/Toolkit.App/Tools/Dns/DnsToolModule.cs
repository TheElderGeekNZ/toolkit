using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Dns;

public sealed class DnsToolModule : IToolModule
{
    public string Id => "dns";
    public string Title => "DNS Lookup";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new DnsView(new DnsViewModel(
            settings,
            store,
            new DnsLookupService(new WindowsDnsTransport(), new WindowsDnsResolverList())));
}
