using System.Collections.Concurrent;
using System.Globalization;

namespace Toolkit.Core;

public static class PortScanService
{
    public static CoreResult<IReadOnlyList<int>> Scan(
        IPortProbe probe,
        string host,
        string startPort,
        string endPort)
    {
        var trimmedHost = host.Trim();
        if (trimmedHost.Length == 0)
            return CoreResult<IReadOnlyList<int>>.Fail("Enter a host.");

        var kind = Uri.CheckHostName(trimmedHost);
        if (kind is not (UriHostNameType.IPv4 or UriHostNameType.Dns))
            return CoreResult<IReadOnlyList<int>>.Fail("Enter a hostname or IPv4 address.");

        if (!TryPort(startPort, out var start))
            return CoreResult<IReadOnlyList<int>>.Fail("Enter a start port from 1 to 65535.");
        if (!TryPort(endPort, out var end))
            return CoreResult<IReadOnlyList<int>>.Fail("Enter an end port from 1 to 65535.");
        if (start > end)
            return CoreResult<IReadOnlyList<int>>.Fail("Start port must be at most the end port.");

        var open = new ConcurrentBag<int>();
        var failed = 0;
        Parallel.For(start, end + 1, new ParallelOptions { MaxDegreeOfParallelism = 16 }, (port, state) =>
        {
            if (Volatile.Read(ref failed) != 0)
            {
                state.Stop();
                return;
            }

            var result = probe.Probe(trimmedHost, port, 1_000);
            if (!result.Ok)
            {
                Interlocked.Exchange(ref failed, 1);
                state.Stop();
                return;
            }

            if (result.Value)
                open.Add(port);
        });

        if (failed != 0)
            return CoreResult<IReadOnlyList<int>>.Fail("The host could not be reached.");

        var ports = open.ToList();
        ports.Sort();
        return CoreResult<IReadOnlyList<int>>.Success(ports);
    }

    private static bool TryPort(string text, out int port)
    {
        port = 0;
        if (!int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return false;
        if (parsed is < 1 or > 65535)
            return false;
        port = parsed;
        return true;
    }
}