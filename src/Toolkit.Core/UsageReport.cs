namespace Toolkit.Core;

public sealed record UsageReport(IReadOnlyList<UsageRow> Rows, int Skipped);
