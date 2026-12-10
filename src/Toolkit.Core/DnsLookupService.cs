using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Toolkit.Core;

public sealed class DnsLookupService
{
    private const int TimeoutMilliseconds = 3000;
    private readonly IDnsTransport _transport;
    private readonly IDnsResolverList _resolvers;

    public DnsLookupService(IDnsTransport transport, IDnsResolverList resolvers)
    {
        _transport = transport;
        _resolvers = resolvers;
    }

    public CoreResult<DnsAnswer> Lookup(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
            return CoreResult<DnsAnswer>.Fail("Enter a name.");

        var bare = trimmed.EndsWith('.') ? trimmed[..^1] : trimmed;
        if (bare.Length == 0)
            return CoreResult<DnsAnswer>.Fail("Enter a valid DNS name.");

        string ascii;
        try
        {
            ascii = new IdnMapping().GetAscii(bare);
        }
        catch (ArgumentException)
        {
            return CoreResult<DnsAnswer>.Fail("Enter a valid DNS name.");
        }

        if (!Valid(ascii))
            return CoreResult<DnsAnswer>.Fail("Enter a valid DNS name.");

        var servers = _resolvers.GetServers();
        if (servers.Count == 0)
            return CoreResult<DnsAnswer>.Fail("No DNS servers were found.");

        var failures = new List<string>();
        IPAddress? selected = null;
        DnsAnswer? first = null;
        foreach (var server in servers)
        {
            var answer = Ask(server, ascii, DnsRecordType.A);
            if (!answer.Ok)
            {
                if (answer.Error == "The DNS response could not be read.")
                    return answer;
                failures.Add(answer.Error!);
                continue;
            }

            if (answer.Value!.Rcode is 2 or 5)
            {
                failures.Add(answer.Value.Rcode == 2
                    ? "The DNS server failed the query."
                    : "The DNS server refused the query.");
                continue;
            }

            selected = server;
            first = answer.Value;
            break;
        }

        if (selected is null || first is null)
            return CoreResult<DnsAnswer>.Fail(Failure(failures));
        if (first.Rcode == 3)
            return CoreResult<DnsAnswer>.Success(new DnsAnswer([], 3));

        var records = new List<DnsRecord>(first.Records);
        foreach (var type in new[] { DnsRecordType.Aaaa, DnsRecordType.Cname, DnsRecordType.Mx, DnsRecordType.Ns, DnsRecordType.Txt })
        {
            var answer = Ask(selected, ascii, type);
            if (!answer.Ok)
                return answer;
            if (answer.Value!.Rcode is 2 or 5)
            {
                return CoreResult<DnsAnswer>.Fail(answer.Value.Rcode == 2
                    ? "The DNS server failed the query."
                    : "The DNS server refused the query.");
            }

            if (answer.Value.Rcode != 3)
                records.AddRange(answer.Value.Records);
        }

        var ordered = records.OrderBy(record => record.Type).ToList();
        return CoreResult<DnsAnswer>.Success(new DnsAnswer(ordered, 0));
    }

    private CoreResult<DnsAnswer> Ask(IPAddress server, string asciiName, DnsRecordType type)
    {
        var id = (ushort)Random.Shared.Next(ushort.MaxValue + 1);
        var request = DnsMessage.CreateQuery(asciiName, type, id);
        try
        {
            var response = _transport.Query(server, request, TimeoutMilliseconds);
            return DnsMessage.Parse(response, id);
        }
        catch (Exception ex) when (ex is IOException or SocketException or TimeoutException)
        {
            return CoreResult<DnsAnswer>.Fail("The DNS server did not respond.");
        }
    }

    private static string Failure(IReadOnlyList<string> failures)
    {
        if (failures.All(failure => failure == "The DNS server failed the query."))
            return "The DNS server failed the query.";
        if (failures.All(failure => failure == "The DNS server refused the query."))
            return "The DNS server refused the query.";
        return "The DNS server did not respond.";
    }

    private static bool Valid(string ascii)
    {
        if (ascii.Length == 0 || ascii.Length > 253)
            return false;
        var labels = ascii.Split('.');
        return labels.All(label => label.Length is >= 1 and <= 63);
    }
}
