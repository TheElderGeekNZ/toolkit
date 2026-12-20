namespace Toolkit.Core;

public sealed record PingEcho(
    string Address,
    long RoundtripMilliseconds,
    bool TimedOut,
    bool Reached);