using System.Diagnostics;

namespace Toolkit.Core;

public static class ResourceHistory
{
    public const int Capacity = 60;

    public static ResourceUpdate Next(ResourceCounters previous, ResourceCounters current)
    {
        var elapsed = (current.TimestampTicks - previous.TimestampTicks) / (double)Stopwatch.Frequency;
        if (elapsed <= 0)
            return new ResourceUpdate(null, null);
        if (current.MemoryTotal <= 0)
            return new ResourceUpdate(null, "The resource sample could not be read.");

        var totalDelta = (current.CpuKernel + current.CpuUser) - (previous.CpuKernel + previous.CpuUser);
        var idleDelta = current.CpuIdle - previous.CpuIdle;
        var diskDelta = current.DiskBytes - previous.DiskBytes;
        var networkDelta = current.NetworkBytes - previous.NetworkBytes;
        if (totalDelta <= 0 || idleDelta < 0 || diskDelta < 0 || networkDelta < 0)
            return new ResourceUpdate(null, null);

        var cpu = 100.0 * (totalDelta - idleDelta) / totalDelta;
        if (cpu < 0)
            cpu = 0;
        if (cpu > 100)
            cpu = 100;

        var memory = 100.0 * current.MemoryUsed / current.MemoryTotal;
        if (memory < 0)
            memory = 0;
        if (memory > 100)
            memory = 100;

        return new ResourceUpdate(
            new ResourcePoint(cpu, memory, diskDelta / elapsed, networkDelta / elapsed),
            null);
    }

    public static IReadOnlyList<ResourcePoint> Append(IReadOnlyList<ResourcePoint> history, ResourcePoint point)
    {
        var next = new List<ResourcePoint>(history.Count + 1);
        next.AddRange(history);
        next.Add(point);
        while (next.Count > Capacity)
            next.RemoveAt(0);
        return next;
    }
}