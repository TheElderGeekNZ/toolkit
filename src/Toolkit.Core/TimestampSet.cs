namespace Toolkit.Core;

public sealed record TimestampSet(long UnixSeconds, long UnixMilliseconds, string IsoUtc, string IsoLocal);
