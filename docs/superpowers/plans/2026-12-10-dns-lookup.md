# DNS Lookup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that looks up one DNS name for A, AAAA, CNAME, MX, NS, and TXT on the PC's own DNS servers.

**Architecture:** `DnsMessage` parses DNS bytes. `DnsLookupService` asks `IDnsResolverList` for servers and `IDnsTransport` for each query. `WindowsDnsTransport` sends UDP and retries a truncated response over TCP. The view remembers the last name and does not query until Lookup.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Net.Sockets`, `System.Net.NetworkInformation`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns the query and the parser. `Toolkit.App` owns the view.
- There is no new package. The assembly version stays `0.1.0`.
- Tests feed saved response bytes to the parser and a fake transport to the service. They never open a socket.
- `WindowsDnsTransport` and `WindowsDnsResolverList` are the only types that use sockets or read network adapters.
- The transport sends UDP. When that response is truncated, the transport retries the same query over TCP before it returns bytes to the service.
- The lookup uses the PC's DNS servers. It does not use a fixed public resolver.
- Whois stays out.
- Sidebar entry `dns` / DNS Lookup, after the last tool already registered. If Environment Variables is already registered, it stays ahead of DNS Lookup.
- One name box and a Lookup action. Enter in the name box runs Lookup.
- The six record types are A, AAAA, CNAME, MX, NS, and TXT.
- `LastDnsName` defaults to `""`. The JSON name is `lastDnsName`. A null loads as `""`. The result list is not saved.
- Blank name, or a name that is only spaces: `Enter a name.`
- A name that cannot be converted to ASCII, an empty label, a label longer than 63 characters, or a name longer than 253 characters: `Enter a valid DNS name.`
- A name that is only a dot: `Enter a valid DNS name.`
- No DNS servers: `No DNS servers were found.`
- Every server times out or fails the socket: `The DNS server did not respond.`
- A response that is too short, has the wrong id, or cannot be parsed: `The DNS response could not be read.`
- `SERVFAIL` from every server: `The DNS server failed the query.`
- `REFUSED` from every server: `The DNS server refused the query.`
- `NXDOMAIN` on A succeeds with no records and does not query the other types.
- `NOERROR`, including zero A records, continues with the other five types on that server.
- Zero records: `No records.` One record: `1 record.` More than one: `N records.`
- A success that cannot be saved: `Settings could not be saved.`
- Each query waits 3 seconds.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks.

`DnsAnswer` carries `Rcode` as well as `Records`. The spec record had only `Records`. Lookup needs the code to tell `NXDOMAIN` from an empty `NOERROR`, and to tell `SERVFAIL` from `REFUSED`.

## File structure

- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `LastDnsName`.
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` — round-trip and null name.
- Create: `src/Toolkit.Core/DnsModels.cs` — records, enums, and the two interfaces.
- Create: `src/Toolkit.Core/DnsMessage.cs` — `CreateQuery` and `Parse`.
- Create: `tests/Toolkit.Core.Tests/DnsPackets.cs` — response bytes for the tests.
- Create: `tests/Toolkit.Core.Tests/DnsMessageTests.cs` — parser cases.
- Create: `src/Toolkit.Core/DnsLookupService.cs` — server choice and the six queries.
- Create: `tests/Toolkit.Core.Tests/DnsLookupServiceTests.cs` — fake transport cases.
- Create: `src/Toolkit.Core/WindowsDnsTransport.cs` — UDP, then TCP when truncated.
- Create: `src/Toolkit.Core/WindowsDnsResolverList.cs` — adapter DNS addresses.
- Create: `src/Toolkit.App/Tools/Dns/DnsToolModule.cs`
- Create: `src/Toolkit.App/Tools/Dns/DnsViewModel.cs`
- Create: `src/Toolkit.App/Tools/Dns/DnsView.xaml`
- Create: `src/Toolkit.App/Tools/Dns/DnsView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register the module after Regex Tester.

---

### Task 1: DNS name setting

**Files:**
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Test: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `SettingsDocument.FromJson` and `ToJson`.
- Produces: `LastDnsName` (`string`, default `""`). `FromJson` changes a null `lastDnsName` to `""`.

- [ ] **Step 1: Write the failing test**

Add this test to `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Last_dns_name_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastDnsName = "example.com" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastDnsName":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal("example.com", loaded.Value!.LastDnsName);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastDnsName);
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter Last_dns_name_round_trips_and_null_loads_empty -v q`

Expected: FAIL because `LastDnsName` is not defined.

- [ ] **Step 3: Write the implementation**

In `src/Toolkit.Core/SettingsDocument.cs`, add this property after `RegexSingleline`:

```csharp
public string LastDnsName { get; set; } = "";
```

In `FromJson`, after `document.LastRegexPattern ??= "";`, add:

```csharp
document.LastDnsName ??= "";
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter Last_dns_name_round_trips_and_null_loads_empty -v q`

Expected: PASS

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/SettingsDocument.cs tests/Toolkit.Core.Tests/SettingsDocumentTests.cs
git commit -m "feat: remember the last DNS name"
```

---

### Task 2: DNS message parser

**Files:**
- Create: `src/Toolkit.Core/DnsModels.cs`
- Create: `src/Toolkit.Core/DnsMessage.cs`
- Create: `tests/Toolkit.Core.Tests/DnsPackets.cs`
- Test: `tests/Toolkit.Core.Tests/DnsMessageTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`.
- Produces: `DnsRecordType`, `DnsRecord`, `DnsAnswer(Records, Rcode)`, `IDnsTransport`, `IDnsResolverList`, `DnsMessage.CreateQuery`, `DnsMessage.Parse`, and `DnsPackets.Response`.

- [ ] **Step 1: Write the failing test**

Create `tests/Toolkit.Core.Tests/DnsPackets.cs`:

```csharp
using System.Text;

namespace Toolkit.Core.Tests;

public static class DnsPackets
{
    public static byte[] Response(ushort id, int rcode, DnsRecordType type, byte[] rdata, bool compressName = true)
    {
        var name = Encoding.ASCII.GetBytes("example.com");
        using var message = new MemoryStream();
        void U16(ushort value)
        {
            message.WriteByte((byte)(value >> 8));
            message.WriteByte((byte)value);
        }

        U16(id);
        message.WriteByte(0x81);
        message.WriteByte((byte)(0x80 | rcode));
        U16(1);
        U16(rcode == 3 ? (ushort)0 : (ushort)1);
        U16(0);
        U16(0);
        message.WriteByte(7);
        message.Write(name, 0, 7);
        message.WriteByte(3);
        message.Write(name, 8, 3);
        message.WriteByte(0);
        U16(Code(type));
        U16(1);
        if (rcode == 3)
            return message.ToArray();

        if (compressName)
        {
            message.WriteByte(0xC0);
            message.WriteByte(0x0C);
        }
        else
        {
            message.WriteByte(7);
            message.Write(name, 0, 7);
            message.WriteByte(3);
            message.Write(name, 8, 3);
            message.WriteByte(0);
        }

        U16(Code(type));
        U16(1);
        message.WriteByte(0);
        message.WriteByte(0);
        message.WriteByte(0);
        message.WriteByte(60);
        U16((ushort)rdata.Length);
        message.Write(rdata);
        return message.ToArray();
    }

    public static ushort Code(DnsRecordType type) => type switch
    {
        DnsRecordType.A => 1,
        DnsRecordType.Ns => 2,
        DnsRecordType.Cname => 5,
        DnsRecordType.Mx => 15,
        DnsRecordType.Txt => 16,
        DnsRecordType.Aaaa => 28,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static byte[] Name(string value)
    {
        using var message = new MemoryStream();
        foreach (var label in value.Split('.'))
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            message.WriteByte((byte)bytes.Length);
            message.Write(bytes);
        }

        message.WriteByte(0);
        return message.ToArray();
    }
}
```

Create `tests/Toolkit.Core.Tests/DnsMessageTests.cs`:

```csharp
using System.Net;
using System.Text;

namespace Toolkit.Core.Tests;

public class DnsMessageTests
{
    [Fact]
    public void A_record_returns_the_address_and_ttl()
    {
        var packet = DnsPackets.Response(0x1234, 0, DnsRecordType.A, [93, 184, 216, 34]);

        var result = DnsMessage.Parse(packet, 0x1234);

        Assert.True(result.Ok);
        var record = Assert.Single(result.Value!.Records);
        Assert.Equal(DnsRecordType.A, record.Type);
        Assert.Equal("example.com", record.Name);
        Assert.Equal(60, record.Ttl);
        Assert.Equal("93.184.216.34", record.Data);
        Assert.Equal(0, result.Value.Rcode);
    }

    [Fact]
    public void Aaaa_record_returns_ipv6_text()
    {
        var address = IPAddress.Parse("2606:2800:220:1:248:1893:25c8:1946");
        var result = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Aaaa, address.GetAddressBytes()), 1);

        Assert.Equal("2606:2800:220:1:248:1893:25c8:1946", Assert.Single(result.Value!.Records).Data);
    }

    [Fact]
    public void Cname_ns_mx_and_txt_return_their_data()
    {
        var cname = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Cname, DnsPackets.Name("www.example.com")), 1);
        var ns = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Ns, DnsPackets.Name("ns1.example.com")), 1);
        var mxData = new byte[] { 0, 10 }.Concat(DnsPackets.Name("mail.example.com")).ToArray();
        var mx = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Mx, mxData), 1);
        var txt = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Txt, Txt("v=spf1", "-all")), 1);

        Assert.Equal("www.example.com", Assert.Single(cname.Value!.Records).Data);
        Assert.Equal("ns1.example.com", Assert.Single(ns.Value!.Records).Data);
        Assert.Equal("10 mail.example.com", Assert.Single(mx.Value!.Records).Data);
        Assert.Equal("v=spf1-all", Assert.Single(txt.Value!.Records).Data);
    }

    [Fact]
    public void Compressed_name_pointer_is_followed()
    {
        var result = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.A, [93, 184, 216, 34], compressName: true), 1);

        Assert.Equal("example.com", Assert.Single(result.Value!.Records).Name);
    }

    [Fact]
    public void Nxdomain_succeeds_with_no_records()
    {
        var result = DnsMessage.Parse(DnsPackets.Response(1, 3, DnsRecordType.A, []), 1);

        Assert.True(result.Ok);
        Assert.Empty(result.Value!.Records);
        Assert.Equal(3, result.Value.Rcode);
    }

    [Fact]
    public void Short_response_and_wrong_id_cannot_be_read()
    {
        var packet = DnsPackets.Response(0x1234, 0, DnsRecordType.A, [93, 184, 216, 34]);

        Assert.Equal("The DNS response could not be read.", DnsMessage.Parse(new byte[11], 1).Error);
        Assert.Equal("The DNS response could not be read.", DnsMessage.Parse(packet, 1).Error);
    }

    [Fact]
    public void Null_mx_shows_the_root()
    {
        var result = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Mx, [0, 0, 0]), 1);

        Assert.Equal("0 .", Assert.Single(result.Value!.Records).Data);
    }

    private static byte[] Txt(params string[] parts)
    {
        using var message = new MemoryStream();
        foreach (var part in parts)
        {
            var bytes = Encoding.ASCII.GetBytes(part);
            message.WriteByte((byte)bytes.Length);
            message.Write(bytes);
        }

        return message.ToArray();
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter DnsMessageTests -v q`

Expected: FAIL because `DnsMessage` is not defined.

- [ ] **Step 3: Write the implementation**

Create `src/Toolkit.Core/DnsModels.cs`:

```csharp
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
```

Create `src/Toolkit.Core/DnsMessage.cs`:

```csharp
using System.Net;
using System.Text;

namespace Toolkit.Core;

public static class DnsMessage
{
    private const string BadResponse = "The DNS response could not be read.";

    public static byte[] CreateQuery(string asciiName, DnsRecordType type, ushort id)
    {
        using var message = new MemoryStream();
        WriteU16(message, id);
        WriteU16(message, 0x0100);
        WriteU16(message, 1);
        WriteU16(message, 0);
        WriteU16(message, 0);
        WriteU16(message, 0);
        foreach (var label in asciiName.Split('.'))
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            message.WriteByte((byte)bytes.Length);
            message.Write(bytes);
        }

        message.WriteByte(0);
        WriteU16(message, Code(type));
        WriteU16(message, 1);
        return message.ToArray();
    }

    public static CoreResult<DnsAnswer> Parse(byte[] response, ushort id)
    {
        if (response.Length < 12 || ReadU16(response, 0) != id || (response[2] & 0x80) == 0)
            return CoreResult<DnsAnswer>.Fail(BadResponse);

        var offset = 12;
        var questions = ReadU16(response, 4);
        var answers = ReadU16(response, 6);
        for (var index = 0; index < questions; index++)
        {
            if (!TrySkipName(response, ref offset) || offset + 4 > response.Length)
                return CoreResult<DnsAnswer>.Fail(BadResponse);
            offset += 4;
        }

        var records = new List<DnsRecord>();
        for (var index = 0; index < answers; index++)
        {
            if (!TryReadName(response, ref offset, out var owner))
                return CoreResult<DnsAnswer>.Fail(BadResponse);
            if (offset + 10 > response.Length)
                return CoreResult<DnsAnswer>.Fail(BadResponse);
            var typeCode = ReadU16(response, offset);
            var ttlValue = ((uint)response[offset + 4] << 24) | ((uint)response[offset + 5] << 16) | ((uint)response[offset + 6] << 8) | response[offset + 7];
            var ttl = ttlValue > int.MaxValue ? int.MaxValue : (int)ttlValue;
            var length = ReadU16(response, offset + 8);
            offset += 10;
            if (offset + length > response.Length)
                return CoreResult<DnsAnswer>.Fail(BadResponse);
            if (TryReadData(response, offset, length, typeCode, out var data) && TryType(typeCode, out var type))
                records.Add(new DnsRecord(type, owner, ttl, data));
            offset += length;
        }

        return CoreResult<DnsAnswer>.Success(new DnsAnswer(records, response[3] & 0x0F));
    }

    public static ushort Code(DnsRecordType type) => type switch
    {
        DnsRecordType.A => 1,
        DnsRecordType.Ns => 2,
        DnsRecordType.Cname => 5,
        DnsRecordType.Mx => 15,
        DnsRecordType.Txt => 16,
        DnsRecordType.Aaaa => 28,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static bool TryReadData(byte[] message, int offset, int length, int typeCode, out string data)
    {
        data = "";
        if (typeCode == 1 && length == 4)
        {
            data = new IPAddress(message.AsSpan(offset, 4)).ToString();
            return true;
        }

        if (typeCode == 28 && length == 16)
        {
            data = new IPAddress(message.AsSpan(offset, 16)).ToString();
            return true;
        }

        if (typeCode is 2 or 5)
            return TryReadDataName(message, offset, length, out data);

        if (typeCode == 15 && length >= 2)
        {
            var preference = ReadU16(message, offset);
            if (!TryReadDataName(message, offset + 2, length - 2, out var host))
                return false;
            data = preference + " " + host;
            return true;
        }

        if (typeCode == 16)
        {
            var cursor = offset;
            var end = offset + length;
            var text = new StringBuilder();
            while (cursor < end)
            {
                var count = message[cursor];
                cursor++;
                if (cursor + count > end)
                    return false;
                text.Append(Encoding.Latin1.GetString(message, cursor, count));
                cursor += count;
            }

            data = text.ToString();
            return true;
        }

        return false;
    }

    private static bool TryReadDataName(byte[] message, int offset, int length, out string name)
    {
        var end = offset + length;
        var cursor = offset;
        return TryReadName(message, ref cursor, out name) && cursor == end;
    }

    private static bool TrySkipName(byte[] message, ref int offset) => TryReadName(message, ref offset, out _);

    private static bool TryReadName(byte[] message, ref int offset, out string name)
    {
        name = "";
        var labels = new List<string>();
        var position = offset;
        var end = -1;
        var guard = 0;
        while (position < message.Length && guard++ < 64)
        {
            var length = message[position];
            if (length == 0)
            {
                if (end < 0)
                    end = position + 1;
                name = labels.Count == 0 ? "." : string.Join('.', labels);
                offset = end;
                return true;
            }

            if ((length & 0xC0) == 0xC0)
            {
                if (position + 1 >= message.Length)
                    return false;
                if (end < 0)
                    end = position + 2;
                position = ((length & 0x3F) << 8) | message[position + 1];
                continue;
            }

            if ((length & 0xC0) != 0 || position + 1 + length > message.Length)
                return false;
            labels.Add(Encoding.ASCII.GetString(message, position + 1, length));
            position += length + 1;
        }

        return false;
    }

    private static bool TryType(int code, out DnsRecordType type)
    {
        type = code switch
        {
            1 => DnsRecordType.A,
            2 => DnsRecordType.Ns,
            5 => DnsRecordType.Cname,
            15 => DnsRecordType.Mx,
            16 => DnsRecordType.Txt,
            28 => DnsRecordType.Aaaa,
            _ => default
        };
        return code is 1 or 2 or 5 or 15 or 16 or 28;
    }

    private static int ReadU16(byte[] message, int offset) => (message[offset] << 8) | message[offset + 1];

    private static void WriteU16(Stream message, ushort value)
    {
        message.WriteByte((byte)(value >> 8));
        message.WriteByte((byte)value);
    }
}
```

- [ ] **Step 4: Run the test to verify it passes**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter DnsMessageTests -v q`

Expected: PASS

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/DnsModels.cs src/Toolkit.Core/DnsMessage.cs tests/Toolkit.Core.Tests/DnsPackets.cs tests/Toolkit.Core.Tests/DnsMessageTests.cs
git commit -m "feat: add DNS message parsing"
```

---

### Task 3: DNS lookup service

**Files:**
- Create: `src/Toolkit.Core/DnsLookupService.cs`
- Test: `tests/Toolkit.Core.Tests/DnsLookupServiceTests.cs`

**Interfaces:**
- Consumes: `DnsMessage.CreateQuery`, `DnsMessage.Parse`, `DnsAnswer`, `IDnsTransport`, `IDnsResolverList`, and `DnsPackets.Response`.
- Produces: `DnsLookupService.Lookup(string name)` returning `CoreResult<DnsAnswer>`.

- [ ] **Step 1: Write the failing test**

Create `tests/Toolkit.Core.Tests/DnsLookupServiceTests.cs`:

```csharp
using System.Net;

namespace Toolkit.Core.Tests;

public class DnsLookupServiceTests
{
    private static readonly IPAddress First = IPAddress.Parse("192.0.2.1");
    private static readonly IPAddress Second = IPAddress.Parse("192.0.2.2");

    [Fact]
    public void Blank_name_does_not_query()
    {
        var transport = new FakeTransport();
        var service = new DnsLookupService(transport, new FakeResolvers(First));

        Assert.Equal("Enter a name.", service.Lookup("").Error);
        Assert.Equal("Enter a name.", service.Lookup("   ").Error);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public void Invalid_names_do_not_query()
    {
        var transport = new FakeTransport();
        var service = new DnsLookupService(transport, new FakeResolvers(First));

        Assert.Equal("Enter a valid DNS name.", service.Lookup("bad..name").Error);
        Assert.Equal("Enter a valid DNS name.", service.Lookup(".").Error);
        Assert.Equal("Enter a valid DNS name.", service.Lookup(new string('a', 64) + ".com").Error);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public void No_servers_fails_before_a_query()
    {
        var transport = new FakeTransport();
        var result = new DnsLookupService(transport, new FakeResolvers()).Lookup("example.com");

        Assert.Equal("No DNS servers were found.", result.Error);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public void Second_server_answers_and_receives_the_other_types()
    {
        var transport = new FakeTransport { FailServers = { First } };
        var service = new DnsLookupService(transport, new FakeResolvers(First, Second));

        var result = service.Lookup("example.com");

        Assert.True(result.Ok);
        Assert.Equal("93.184.216.34", Assert.Single(result.Value!.Records).Data);
        Assert.Equal([DnsRecordType.A], transport.Calls.Where(call => call.Server.Equals(First)).Select(call => call.Type));
        Assert.Equal(
            [DnsRecordType.A, DnsRecordType.Aaaa, DnsRecordType.Cname, DnsRecordType.Mx, DnsRecordType.Ns, DnsRecordType.Txt],
            transport.Calls.Where(call => call.Server.Equals(Second)).Select(call => call.Type));
    }

    [Fact]
    public void Every_server_throwing_does_not_respond()
    {
        var transport = new FakeTransport { FailServers = { First, Second } };
        var result = new DnsLookupService(transport, new FakeResolvers(First, Second)).Lookup("example.com");

        Assert.Equal("The DNS server did not respond.", result.Error);
        Assert.All(transport.Calls, call => Assert.Equal(DnsRecordType.A, call.Type));
    }

    [Fact]
    public void Servfail_from_every_server_uses_the_failure_message()
    {
        var transport = new FakeTransport { Rcode = 2 };
        var result = new DnsLookupService(transport, new FakeResolvers(First)).Lookup("example.com");

        Assert.Equal("The DNS server failed the query.", result.Error);
    }

    [Fact]
    public void Refused_from_every_server_uses_the_refused_message()
    {
        var transport = new FakeTransport { Rcode = 5 };
        var result = new DnsLookupService(transport, new FakeResolvers(First)).Lookup("example.com");

        Assert.Equal("The DNS server refused the query.", result.Error);
    }

    [Fact]
    public void Nxdomain_on_a_stops_before_the_other_types()
    {
        var transport = new FakeTransport { Rcode = 3 };
        var result = new DnsLookupService(transport, new FakeResolvers(First)).Lookup("example.com");

        Assert.True(result.Ok);
        Assert.Empty(result.Value!.Records);
        Assert.Equal([DnsRecordType.A], transport.Calls.Select(call => call.Type));
    }

    [Fact]
    public void A_bad_response_is_not_read()
    {
        var transport = new FakeTransport { BadResponse = true };
        var result = new DnsLookupService(transport, new FakeResolvers(First, Second)).Lookup("example.com");

        Assert.Equal("The DNS response could not be read.", result.Error);
        Assert.Single(transport.Calls);
    }

    private sealed class FakeResolvers(params IPAddress[] servers) : IDnsResolverList
    {
        public IReadOnlyList<IPAddress> GetServers() => servers;
    }

    private sealed class FakeTransport : IDnsTransport
    {
        public List<IPAddress> FailServers { get; } = [];
        public List<(IPAddress Server, DnsRecordType Type)> Calls { get; } = [];
        public int Rcode { get; init; }
        public bool BadResponse { get; init; }

        public byte[] Query(IPAddress server, byte[] request, int timeoutMilliseconds)
        {
            var type = TypeOf(request);
            Calls.Add((server, type));
            if (FailServers.Contains(server))
                throw new IOException("down");
            if (BadResponse)
                return [0, 1];
            var id = (ushort)((request[0] << 8) | request[1]);
            var rdata = type == DnsRecordType.A ? new byte[] { 93, 184, 216, 34 } : [];
            if (type != DnsRecordType.A && Rcode == 0)
                return Empty(id);
            return DnsPackets.Response(id, Rcode, type, rdata);
        }

        private static byte[] Empty(ushort id)
        {
            var packet = DnsPackets.Response(id, 0, DnsRecordType.A, [1, 2, 3, 4]);
            packet[6] = 0;
            packet[7] = 0;
            return packet[..^16];
        }

        private static DnsRecordType TypeOf(byte[] request)
        {
            var code = (request[^4] << 8) | request[^3];
            return code switch
            {
                1 => DnsRecordType.A,
                28 => DnsRecordType.Aaaa,
                5 => DnsRecordType.Cname,
                15 => DnsRecordType.Mx,
                2 => DnsRecordType.Ns,
                16 => DnsRecordType.Txt,
                _ => throw new InvalidOperationException("type")
            };
        }
    }
}
```

`Empty` removes the 16-byte answer from a normal A response and sets ANCOUNT to 0. `Parse` then returns `Rcode` 0 and no records.

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter DnsLookupServiceTests -v q`

Expected: FAIL because `DnsLookupService` is not defined.

- [ ] **Step 3: Write the implementation**

Create `src/Toolkit.Core/DnsLookupService.cs`:

```csharp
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
```

A mixed set of timeout, `SERVFAIL`, and `REFUSED` uses `The DNS server did not respond.` unless every failure is the same server message.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter DnsLookupServiceTests -v q`

Expected: PASS

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/DnsLookupService.cs tests/Toolkit.Core.Tests/DnsLookupServiceTests.cs
git commit -m "feat: add DNS lookup"
```

---

### Task 4: DNS lookup view

**Files:**
- Create: `src/Toolkit.Core/WindowsDnsTransport.cs`
- Create: `src/Toolkit.Core/WindowsDnsResolverList.cs`
- Create: `src/Toolkit.App/Tools/Dns/DnsToolModule.cs`
- Create: `src/Toolkit.App/Tools/Dns/DnsViewModel.cs`
- Create: `src/Toolkit.App/Tools/Dns/DnsView.xaml`
- Create: `src/Toolkit.App/Tools/Dns/DnsView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `DnsLookupService`, `IDnsTransport`, `IDnsResolverList`, `DnsRecord`, and `LastDnsName`.
- Produces: module id `dns`, title `DNS Lookup`, appended after the current last module.

- [ ] **Step 1: Add the transport, resolver, module, and view**

Create `src/Toolkit.Core/WindowsDnsTransport.cs`:

```csharp
using System.Net;
using System.Net.Sockets;

namespace Toolkit.Core;

public sealed class WindowsDnsTransport : IDnsTransport
{
    public byte[] Query(IPAddress server, byte[] request, int timeoutMilliseconds)
    {
        var deadline = Environment.TickCount64 + timeoutMilliseconds;
        using var udp = new UdpClient(server.AddressFamily);
        udp.Connect(server, 53);
        var receive = Remaining(deadline);
        udp.Client.ReceiveTimeout = receive;
        udp.Client.SendTimeout = receive;
        udp.Send(request, request.Length);
        var any = server.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any;
        var remote = new IPEndPoint(any, 0);
        var response = udp.Receive(ref remote);
        if (response.Length >= 3 && (response[2] & 0x02) != 0)
            return QueryTcp(server, request, deadline);
        return response;
    }

    private static byte[] QueryTcp(IPAddress server, byte[] request, long deadline)
    {
        using var client = new TcpClient(server.AddressFamily);
        var receive = Remaining(deadline);
        client.ReceiveTimeout = receive;
        client.SendTimeout = receive;
        ConnectWithin(client, server, receive);
        var stream = client.GetStream();
        stream.WriteByte((byte)(request.Length >> 8));
        stream.WriteByte((byte)request.Length);
        stream.Write(request);
        var lengthBytes = ReadExact(stream, 2, deadline);
        var length = (lengthBytes[0] << 8) | lengthBytes[1];
        return ReadExact(stream, length, deadline);
    }

    private static void ConnectWithin(TcpClient client, IPAddress server, int timeoutMilliseconds)
    {
        using var cancel = new CancellationTokenSource(timeoutMilliseconds);
        var connect = client.ConnectAsync(server, 53, cancel.Token).AsTask();
        try
        {
            if (!connect.Wait(timeoutMilliseconds))
            {
                cancel.Cancel();
                Observe(connect);
                throw new TimeoutException("The DNS server did not respond.");
            }
        }
        catch (AggregateException ex) when (ex.InnerException is OperationCanceledException)
        {
            throw new TimeoutException("The DNS server did not respond.");
        }
        catch (AggregateException ex) when (ex.InnerException is IOException or SocketException or TimeoutException)
        {
            throw ex.InnerException;
        }
    }

    private static void Observe(Task connect)
    {
        connect.ContinueWith(
            task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private static byte[] ReadExact(NetworkStream stream, int length, long deadline)
    {
        var buffer = new byte[length];
        var read = 0;
        while (read < length)
        {
            stream.ReadTimeout = Remaining(deadline);
            var count = stream.Read(buffer, read, length - read);
            if (count == 0)
                throw new IOException("The DNS server did not respond.");
            read += count;
        }

        return buffer;
    }

    private static int Remaining(long deadline)
    {
        var left = deadline - Environment.TickCount64;
        if (left <= 0)
            throw new TimeoutException("The DNS server did not respond.");
        return left > int.MaxValue ? int.MaxValue : (int)left;
    }
}
```

Create `src/Toolkit.Core/WindowsDnsResolverList.cs`:

```csharp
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
```

Create `src/Toolkit.App/Tools/Dns/DnsToolModule.cs`:

```csharp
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
```

Create `src/Toolkit.App/Tools/Dns/DnsViewModel.cs`:

```csharp
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Dns;

public sealed record DnsRow(string Type, string Name, string Ttl, string Data);

public sealed class DnsViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly DnsLookupService _service;
    private string _name;
    private IReadOnlyList<DnsRow> _rows = [];
    private int _busy;

    public DnsViewModel(SettingsDocument settings, ISettingsStore store, DnsLookupService service)
    {
        _store = store;
        _service = service;
        _name = settings.LastDnsName;
        LookupCommand = new RelayCommand(Lookup, OnError);
    }

    public string Name { get => _name; set => Set(ref _name, value); }
    public IReadOnlyList<DnsRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ICommand LookupCommand { get; }

    private void Lookup()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        var name = Name;
        Task.Run(() =>
        {
            CoreResult<DnsAnswer> result;
            try
            {
                result = _service.Lookup(name);
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
                return;
            }

            Post(() => Apply(name, result));
        });
    }

    private void Apply(string name, CoreResult<DnsAnswer> result)
    {
        try
        {
            if (!result.Ok)
            {
                Status = result.Error!;
                return;
            }

            var trimmed = name.Trim();
            Name = trimmed;
            Rows = result.Value!.Records.Select(record => new DnsRow(
                Display(record.Type),
                record.Name,
                record.Ttl.ToString(CultureInfo.InvariantCulture),
                record.Data)).ToList();
            _store.Current.LastDnsName = trimmed;
            Status = Rows.Count switch
            {
                0 => "No records.",
                1 => "1 record.",
                _ => $"{Rows.Count} records."
            };
            if (!_store.Save())
                Status = "Settings could not be saved.";
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private static void Post(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action);
    }

    private static string Display(DnsRecordType type) => type switch
    {
        DnsRecordType.A => "A",
        DnsRecordType.Aaaa => "AAAA",
        DnsRecordType.Cname => "CNAME",
        DnsRecordType.Mx => "MX",
        DnsRecordType.Ns => "NS",
        DnsRecordType.Txt => "TXT",
        _ => type.ToString()
    };

    private void OnError(Exception ex) => Status = ex.Message;
}
```

Create `src/Toolkit.App/Tools/Dns/DnsView.xaml`:

```xml
<UserControl x:Class="Toolkit.App.Tools.Dns.DnsView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <DockPanel Margin="12">
    <TextBlock DockPanel.Dock="Bottom" Margin="0,8,0,0" Text="{Binding Status}" />
    <StackPanel DockPanel.Dock="Top" Orientation="Horizontal" Margin="0,0,0,8">
      <TextBlock Text="Name" VerticalAlignment="Center" />
      <TextBox Width="360" Margin="8,0,8,0" Text="{Binding Name, UpdateSourceTrigger=PropertyChanged}">
        <TextBox.InputBindings>
          <KeyBinding Key="Enter" Command="{Binding LookupCommand}" />
        </TextBox.InputBindings>
      </TextBox>
      <Button Content="Lookup" Command="{Binding LookupCommand}" />
    </StackPanel>
    <ListBox ItemsSource="{Binding Rows}">
      <ListBox.ItemTemplate>
        <DataTemplate>
          <TextBlock>
            <Run Text="{Binding Type, Mode=OneWay}" />
            <Run Text=" " />
            <Run Text="{Binding Name, Mode=OneWay}" />
            <Run Text=" " />
            <Run Text="{Binding Ttl, Mode=OneWay}" />
            <Run Text=" " />
            <Run Text="{Binding Data, Mode=OneWay}" />
          </TextBlock>
        </DataTemplate>
      </ListBox.ItemTemplate>
    </ListBox>
  </DockPanel>
</UserControl>
```

Create `src/Toolkit.App/Tools/Dns/DnsView.xaml.cs`:

```csharp
using System.Windows.Controls;

namespace Toolkit.App.Tools.Dns;

public partial class DnsView : UserControl
{
    public DnsView(DnsViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
```

In `src/Toolkit.App/MainWindow.xaml.cs`, add `using Toolkit.App.Tools.Dns;` and append the module after `RegexToolModule`. This branch's list ends with Regex Tester. Leave any module that is already ahead of that in place, and keep DNS Lookup last:

```csharp
_modules =
[
    new HashToolModule(),
    new FormatterToolModule(),
    new SubnetToolModule(),
    new TimestampToolModule(),
    new RegexToolModule(),
    new DnsToolModule()
];
```

- [ ] **Step 2: Build and test**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`

Expected: Build succeeded.

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 3: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core/WindowsDnsTransport.cs src/Toolkit.Core/WindowsDnsResolverList.cs src/Toolkit.App/Tools/Dns src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the DNS lookup view"
```

Do not stage the plan file. This task does not include it.

---

### Task 5: Manual check

**Files:**
- Check the running app. Do not add a project or package.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 2: Check the window**

Run: `dotnet run --project src/Toolkit.App`

Drive the real window. Record the observed text.

- The sidebar order ends with DNS Lookup. On this branch the order is Hash & Encoding, Formatter, Subnet Calculator, Timestamp Converter, Regex Tester, DNS Lookup.
- Look up `example.com`. The list shows an A or AAAA record. The status is `1 record.` when one record comes back, and `N records.` when more than one comes back.
- Close the app and run it again. DNS Lookup is selected, the name is `example.com`, and the record list is empty.

Close the window when the checks are done. `toolkit-settings.json` beside the debug executable may record the last tool and the last name. Do not commit that file.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix:

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core src/Toolkit.App/Tools/Dns src/Toolkit.App/MainWindow.xaml.cs tests/Toolkit.Core.Tests
git commit -m "fix: correct the DNS lookup manual check"
```
