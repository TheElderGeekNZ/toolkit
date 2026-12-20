namespace Toolkit.Core;

public sealed record TraceHop(
    int Hop,
    string Address,
    long RoundtripMilliseconds,
    bool TimedOut,
    bool Reached);