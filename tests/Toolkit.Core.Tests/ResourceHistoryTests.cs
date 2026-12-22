using System.Diagnostics;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ResourceHistoryTests
{
    private static long Second => Stopwatch.Frequency;

    private static ResourceCounters Sample(
        long idle,
        long kernel,
        long user,
        long used,
        long total,
        long disk,
        long network,
        long ticks) =>
        new(idle, kernel, user, used, total, disk, network, ticks);

    [Fact]
    public void One_second_interval_returns_percents_and_byte_rates()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 0, 100, 0, 0, 0),
            Sample(25, 75, 25, 40, 100, 2048, 1024, Second));

        Assert.True(update.Ok);
        Assert.False(update.Skip);
        Assert.Equal(75, update.Point!.CpuPercent);
        Assert.Equal(40, update.Point.MemoryPercent);
        Assert.Equal(2048, update.Point.DiskBytesPerSecond);
        Assert.Equal(1024, update.Point.NetworkBytesPerSecond);
    }

    [Fact]
    public void A_two_second_gap_halves_the_byte_rate()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 50, 100, 0, 0, 0),
            Sample(0, 50, 50, 50, 100, 2048, 1024, Second * 2));

        Assert.True(update.Ok);
        Assert.Equal(1024, update.Point!.DiskBytesPerSecond);
        Assert.Equal(512, update.Point.NetworkBytesPerSecond);
    }

    [Fact]
    public void Cpu_idle_above_the_total_clamps_to_zero()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 10, 100, 0, 0, 0),
            Sample(150, 50, 50, 10, 100, 0, 0, Second));

        Assert.True(update.Ok);
        Assert.Equal(0, update.Point!.CpuPercent);
    }

    [Fact]
    public void Memory_above_100_clamps_to_100_and_below_zero_clamps_to_zero()
    {
        var high = ResourceHistory.Next(
            Sample(0, 0, 0, 0, 100, 0, 0, 0),
            Sample(0, 50, 50, 150, 100, 0, 0, Second));
        var low = ResourceHistory.Next(
            Sample(0, 0, 0, 0, 100, 0, 0, 0),
            Sample(0, 50, 50, -5, 100, 0, 0, Second));

        Assert.Equal(100, high.Point!.MemoryPercent);
        Assert.Equal(0, low.Point!.MemoryPercent);
    }

    [Fact]
    public void Memory_total_zero_fails_without_a_point()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 0, 100, 0, 0, 0),
            Sample(0, 50, 50, 0, 0, 10, 10, Second));

        Assert.False(update.Ok);
        Assert.False(update.Skip);
        Assert.Null(update.Point);
        Assert.Equal("The resource sample could not be read.", update.Error);
    }

    [Fact]
    public void Disk_moving_backwards_skips()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 10, 100, 50, 0, 0),
            Sample(0, 50, 50, 10, 100, 40, 10, Second));

        Assert.True(update.Skip);
        Assert.Null(update.Point);
        Assert.Null(update.Error);
    }

    [Fact]
    public void Network_moving_backwards_skips()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 10, 100, 0, 50, 0),
            Sample(0, 50, 50, 10, 100, 10, 40, Second));

        Assert.True(update.Skip);
    }

    [Fact]
    public void Idle_moving_backwards_skips()
    {
        var update = ResourceHistory.Next(
            Sample(100, 100, 0, 10, 100, 0, 0, 0),
            Sample(0, 200, 0, 10, 100, 10, 10, Second));

        Assert.True(update.Skip);
    }

    [Fact]
    public void Cpu_total_that_does_not_advance_skips()
    {
        var update = ResourceHistory.Next(
            Sample(10, 20, 20, 10, 100, 0, 0, 0),
            Sample(10, 20, 20, 10, 100, 10, 10, Second));

        Assert.True(update.Skip);
    }

    [Fact]
    public void A_timestamp_that_does_not_advance_skips()
    {
        var update = ResourceHistory.Next(
            Sample(0, 0, 0, 10, 100, 0, 0, Second),
            Sample(0, 50, 50, 10, 100, 10, 10, Second));

        Assert.True(update.Skip);
    }

    [Fact]
    public void Append_keeps_60_points_and_drops_the_oldest()
    {
        IReadOnlyList<ResourcePoint> history = [];
        for (var i = 0; i < 61; i++)
            history = ResourceHistory.Append(history, new ResourcePoint(i, 0, 0, 0));

        Assert.Equal(ResourceHistory.Capacity, history.Count);
        Assert.Equal(60, history.Count);
        Assert.Equal(1, history[0].CpuPercent);
        Assert.Equal(60, history[^1].CpuPercent);
    }
}