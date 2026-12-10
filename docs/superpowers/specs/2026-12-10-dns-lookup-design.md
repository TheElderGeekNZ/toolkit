# DNS lookup

Date: 2026-12-10
Status: Draft

## Purpose

Add one tool for looking up a DNS name. The user enters one name and sees the A, AAAA, CNAME, MX, NS, and TXT records returned by the PC's own DNS servers.

This is F018 from the backlog. The first version is DNS only.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the query and the parser. `Toolkit.App` owns the view.
- There is no new package. The assembly version stays `0.1.0`.
- Tests feed saved response bytes to the parser and a fake transport to the service. They never open a socket.
- `WindowsDnsTransport` and `WindowsDnsResolverList` are the only types that use sockets or read network adapters.
- The transport sends UDP. When that response is truncated, the transport retries the same query over TCP before it returns bytes to the service.
- The lookup uses the PC's DNS servers. It does not use a fixed public resolver.
- Whois stays out.

## Scope

In:

- Sidebar entry `dns` / DNS Lookup, after the last tool already registered.
- One name box and a Lookup action.
- The six record types A, AAAA, CNAME, MX, NS, and TXT.
- Remembering the last name.

Out:

- Whois.
- Record types other than those six.
- Choosing a DNS server in the view.
- Saving the result list.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public enum DnsRecordType { A, Aaaa, Cname, Mx, Ns, Txt }

public sealed record DnsRecord(DnsRecordType Type, string Name, int Ttl, string Data);

public sealed record DnsAnswer(IReadOnlyList<DnsRecord> Records);

public interface IDnsTransport
{
    byte[] Query(IPAddress server, byte[] request, int timeoutMilliseconds);
}

public interface IDnsResolverList
{
    IReadOnlyList<IPAddress> GetServers();
}

public static class DnsMessage
{
    public static byte[] CreateQuery(string asciiName, DnsRecordType type, ushort id);
    public static CoreResult<DnsAnswer> Parse(byte[] response, ushort id);
}

public sealed class DnsLookupService
{
    public DnsLookupService(IDnsTransport transport, IDnsResolverList resolvers);
    public CoreResult<DnsAnswer> Lookup(string name);
}
```

`A` data is a dotted IPv4 address. `AAAA` data is IPv6 text. `CNAME` and `NS` data are the target name. `MX` data is the preference, a space, and the mail host, such as `10 mail.example.com`. `TXT` data is the character-strings of the record joined with nothing between them, so `v=spf1` and `-all` become `v=spf1-all`.

`WindowsDnsTransport` implements `IDnsTransport`. `WindowsDnsResolverList` implements `IDnsResolverList` by reading DNS addresses from the network adapters and skipping an adapter that has none.

`Lookup` trims the name and converts it with `IdnMapping.GetAscii`. One trailing dot is removed before that conversion. The query name is the ASCII form.

`SettingsDocument` gains `LastDnsName`, default `""`. The JSON name is `lastDnsName`. A null loads as `""`.

`Toolkit.App` adds `DnsToolModule`, `DnsViewModel`, and `DnsView`. The module id is `dns` and the title is `DNS Lookup`. The view has the name box, a Lookup button, the record list, and the existing one-line status area. Enter in the name box runs Lookup.

On the branch this work starts from, the sidebar order is:

| Order | Title | Id |
| --- | --- | --- |
| 1 | Hash & Encoding | `hash-encoding` |
| 2 | Formatter | `formatter` |
| 3 | Subnet Calculator | `subnet` |
| 4 | Timestamp Converter | `timestamp` |
| 5 | Regex Tester | `regex` |
| 6 | DNS Lookup | `dns` |

If Environment Variables is already registered, it stays ahead of DNS Lookup.

## Data flow

Opening the tool restores `LastDnsName` and leaves the record list empty. Nothing is queried. A successful open leaves the status line empty.

Lookup trims the name. The saved name is that trimmed text, not the ASCII form. The six types are requested in this order: A, AAAA, CNAME, MX, NS, TXT.

The service asks the first DNS server for A. Each query waits 3 seconds. A timeout or a socket failure tries the next server. `SERVFAIL` and `REFUSED` also try the next server. A normal response selects that server for the remaining types. `NXDOMAIN` on A does not try another server and does not query the other types. It succeeds with no records. `NOERROR`, including zero A records, continues with the other five types on that server.

The list order is A, then AAAA, then CNAME, then MX, then NS, then TXT. Records of the same type keep the order from the response.

A success replaces the record list. Zero records shows `No records.` One record shows `1 record.` More than one shows `N records.` The trimmed name is saved. A failure leaves the list and the saved name unchanged.

## Error handling

Expected failures return a `CoreResult` and do not throw. The window stays open.

| Condition | Status |
| --- | --- |
| Blank name, or a name that is only spaces | `Enter a name.` |
| Name that cannot be converted to ASCII, an empty label, a label longer than 63 characters, or a name longer than 253 characters | `Enter a valid DNS name.` |
| No DNS servers | `No DNS servers were found.` |
| Every server times out or fails the socket | `The DNS server did not respond.` |
| Response too short, wrong id, or not parseable | `The DNS response could not be read.` |
| `SERVFAIL` from every server | `The DNS server failed the query.` |
| `REFUSED` from every server | `The DNS server refused the query.` |
| `NXDOMAIN` or zero records | `No records.` |
| One record | `1 record.` |
| More than one record | `N records.` |
| Success that cannot be saved | `Settings could not be saved.` |

A name that is only a dot becomes empty after the trailing dot is removed, so it fails with `Enter a valid DNS name.`

## Testing

`tests/Toolkit.Core.Tests/DnsMessageTests.cs` covers the parser. `tests/Toolkit.Core.Tests/DnsLookupServiceTests.cs` covers the service through a fake transport and a fake server list. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `lastDnsName`. There is no app test project. `WindowsDnsTransport` and `WindowsDnsResolverList` are not unit tested.

- A response for `example.com` whose id matches the query returns one A record, data `93.184.216.34`, ttl 60.
- The AAAA data is `2606:2800:220:1:248:1893:25c8:1946`.
- The CNAME data is `www.example.com`.
- The MX data is `10 mail.example.com`.
- The NS data is `ns1.example.com`.
- A TXT record made of `v=spf1` and `-all` has data `v=spf1-all`.
- A compressed name pointer is followed.
- `NXDOMAIN` succeeds with no records.
- A response that is too short, or whose id does not match, fails with `The DNS response could not be read.`
- `""` and `"   "` fail with `Enter a name.` and do not query.
- `bad..name` fails with `Enter a valid DNS name.`
- No servers fails with `No DNS servers were found.`
- When the first server throws and the second returns an A record, the result is that A record, and the other types are asked of the second server only.
- When every server throws, the result is `The DNS server did not respond.`
- `LastDnsName` round-trips, and a null `lastDnsName` loads as `""`.

The view is checked by hand on a machine that can resolve `example.com`. Lookup shows an A or AAAA record. The status is `1 record.` when one record comes back, and `N records.` when more than one comes back. Close, launch again, and the name `example.com` is restored while the record list starts empty.

## Done when

- `dotnet test` passes.
- The manual view check above passes.
