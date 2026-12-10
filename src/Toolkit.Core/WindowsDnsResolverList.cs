using System.Net;
using System.Net.NetworkInformation;

namespace Toolkit.Core;

public sealed class WindowsDnsResolverList : IDnsResolverList
{
    public IReadOnlyList<IPAddress> GetServers()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(adapter => adapter.GetIPProperties().DnsAddresses)
            .Where(address => !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any))
            .Distinct()
            .ToList();
    }
}
