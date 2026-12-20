using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ProcessServiceTests
{
    private sealed class FakeSource : IProcessSource
    {
        public List<int> Ended { get; } = [];
        public CoreResult<IReadOnlyList<ProcessEntry>> ListResult { get; set; } =
            CoreResult<IReadOnlyList<ProcessEntry>>.Success([]);
        public CoreResult<bool> EndResult { get; set; } = CoreResult<bool>.Success(true);

        public CoreResult<IReadOnlyList<ProcessEntry>> List() => ListResult;

        public CoreResult<bool> End(int pid)
        {
            Ended.Add(pid);
            return EndResult;
        }
    }

    private static ProcessEntry Entry(string name, int pid, long bytes = 0) =>
        new(name, pid, bytes);

    [Fact]
    public void List_sorts_by_name_ignore_case_then_pid()
    {
        var source = new FakeSource
        {
            ListResult = CoreResult<IReadOnlyList<ProcessEntry>>.Success(
            [
                Entry("notepad", 30),
                Entry("Toolkit", 20),
                Entry("chrome", 10),
                Entry("toolkit", 5)
            ])
        };

        var result = ProcessService.List(source);

        Assert.True(result.Ok);
        Assert.Equal(["chrome", "notepad", "toolkit", "Toolkit"], result.Value!.Select(row => row.Name));
        Assert.Equal([10, 30, 5, 20], result.Value!.Select(row => row.Pid));
    }

    [Fact]
    public void Filter_matches_name_contains_ignore_case()
    {
        var rows = new[]
        {
            Entry("Toolkit", 1),
            Entry("MyToolkitHost", 2),
            Entry("notepad", 3)
        };

        var filtered = ProcessService.Filter(rows, "tool");
        var all = ProcessService.Filter(rows, "");

        Assert.Equal(["Toolkit", "MyToolkitHost"], filtered.Select(row => row.Name));
        Assert.Equal(3, all.Count);
    }

    [Fact]
    public void List_failure_uses_fixed_message()
    {
        var source = new FakeSource
        {
            ListResult = CoreResult<IReadOnlyList<ProcessEntry>>.Fail("ignored")
        };

        var result = ProcessService.List(source);

        Assert.False(result.Ok);
        Assert.Equal("The process list could not be read.", result.Error);
    }

    [Fact]
    public void End_refuses_own_pid_without_calling_source()
    {
        var source = new FakeSource();

        var result = ProcessService.End(source, 44, 44);

        Assert.False(result.Ok);
        Assert.Equal("Toolkit cannot end itself.", result.Error);
        Assert.Empty(source.Ended);
    }

    [Fact]
    public void End_success_records_pid()
    {
        var source = new FakeSource();

        var result = ProcessService.End(source, 77, 44);

        Assert.True(result.Ok);
        Assert.Equal([77], source.Ended);
    }

    [Fact]
    public void End_failure_uses_fixed_message()
    {
        var source = new FakeSource
        {
            EndResult = CoreResult<bool>.Fail("ignored")
        };

        var result = ProcessService.End(source, 77, 44);

        Assert.False(result.Ok);
        Assert.Equal("The process could not be ended.", result.Error);
        Assert.Equal([77], source.Ended);
    }
}
