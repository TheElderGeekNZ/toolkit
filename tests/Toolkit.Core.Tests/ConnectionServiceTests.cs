using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ConnectionServiceTests
{
    private sealed class FakeSource : IConnectionSource
    {
        public CoreResult<IReadOnlyList<ConnectionEntry>> ListResult { get; set; } =
            CoreResult<IReadOnlyList<ConnectionEntry>>.Success([]);

        public CoreResult<IReadOnlyList<ConnectionEntry>> List() => ListResult;
    }

    private static ConnectionEntry Row(
        string protocol,
        string name,
        int pid,
        string local,
        string remote,
        string state) =>
        new(protocol, name, pid, local, remote, state);

    [Fact]
    public void Rows_sort_by_name_pid_protocol_and_endpoints()
    {
        var source = new FakeSource
        {
            ListResult = CoreResult<IReadOnlyList<ConnectionEntry>>.Success(
            [
                Row("TCP", "beta", 2, "10.0.0.8:1", "10.0.0.9:2", "ESTABLISHED"),
                Row("UDP", "Alpha", 9, "10.0.0.1:53", "-", "-"),
                Row("TCP", "Alpha", 3, "10.0.0.2:80", "10.0.0.3:1", "LISTEN"),
                Row("TCP", "Alpha", 3, "10.0.0.1:80", "10.0.0.4:2", "ESTABLISHED"),
                Row("TCP", "Alpha", 3, "10.0.0.1:80", "10.0.0.4:1", "ESTABLISHED")
            ])
        };

        var listed = ConnectionService.List(source);

        Assert.True(listed.Ok);
        Assert.Equal(
            ["10.0.0.4:1", "10.0.0.4:2", "10.0.0.3:1", "-", "10.0.0.9:2"],
            listed.Value!.Select(row => row.Remote));
        Assert.Equal(["Alpha", "Alpha", "Alpha", "Alpha", "beta"], listed.Value.Select(row => row.ProcessName));
        Assert.Equal([3, 3, 3, 9, 2], listed.Value.Select(row => row.Pid));
    }

    [Fact]
    public void Empty_filter_keeps_every_row()
    {
        var rows = new[]
        {
            Row("TCP", "chrome", 10, "127.0.0.1:1", "127.0.0.1:2", "ESTABLISHED"),
            Row("UDP", "dns", 11, "0.0.0.0:53", "-", "-")
        };

        var filtered = ConnectionService.Filter(rows, "");

        Assert.Equal(2, filtered.Count);
    }

    [Fact]
    public void Filter_matches_name_pid_and_endpoint_ignoring_case()
    {
        var rows = new[]
        {
            Row("TCP", "Chrome", 42, "127.0.0.1:5000", "10.0.0.8:443", "ESTABLISHED"),
            Row("UDP", "dns", 7, "[::]:53", "-", "-")
        };

        Assert.Equal(["Chrome"], ConnectionService.Filter(rows, "chrome").Select(row => row.ProcessName));
        Assert.Equal([42], ConnectionService.Filter(rows, "42").Select(row => row.Pid));
        Assert.Equal(["Chrome"], ConnectionService.Filter(rows, ":443").Select(row => row.ProcessName));
        Assert.Equal(["dns"], ConnectionService.Filter(rows, "[::]").Select(row => row.ProcessName));
    }

    [Fact]
    public void Filter_is_not_trimmed()
    {
        var rows = new[]
        {
            Row("TCP", "chrome", 10, "127.0.0.1:1", "127.0.0.1:2", "ESTABLISHED")
        };

        Assert.Empty(ConnectionService.Filter(rows, " chrome"));
    }

    [Fact]
    public void Source_failure_is_returned_unchanged()
    {
        var source = new FakeSource
        {
            ListResult = CoreResult<IReadOnlyList<ConnectionEntry>>.Fail("socket table missing")
        };

        var listed = ConnectionService.List(source);

        Assert.False(listed.Ok);
        Assert.Equal("socket table missing", listed.Error);
    }
}