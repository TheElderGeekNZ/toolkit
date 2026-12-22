namespace Toolkit.Core;

public sealed record ConnectionEntry(
    string Protocol,
    string ProcessName,
    int Pid,
    string Local,
    string Remote,
    string State);