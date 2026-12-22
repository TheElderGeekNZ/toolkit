namespace Toolkit.Core;

public sealed record ResourcePoint(
    double CpuPercent,
    double MemoryPercent,
    double DiskBytesPerSecond,
    double NetworkBytesPerSecond);