namespace Toolkit.Core;

public sealed record ResourceCounters(
    long CpuIdle,
    long CpuKernel,
    long CpuUser,
    long MemoryUsed,
    long MemoryTotal,
    long DiskBytes,
    long NetworkBytes,
    long TimestampTicks);