namespace Toolkit.Core;

public sealed record RegexGroup(string Name, string Value, int Index, int Length);

public sealed record RegexMatch(int Index, int Length, string Value, IReadOnlyList<RegexGroup> Groups);

public sealed record RegexTest(IReadOnlyList<RegexMatch> Matches);
