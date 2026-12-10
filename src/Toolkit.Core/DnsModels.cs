using System.Net;

namespace Toolkit.Core;

public enum DnsRecordType { A, Aaaa, Cname, Mx, Ns, Txt }

public sealed record DnsRecord(DnsRecordType Type, string Name, int Ttl, string Data);

public sealed record DnsAnswer(IReadOnlyList<DnsRecord> Records, int Rcode);

public interface IDnsTransport
{
    byte[] Query(IPAddress server, byte[] request, int timeoutMilliseconds);
}

public interface IDnsResolverList
{
    IReadOnlyList<IPAddress> GetServers();
}
