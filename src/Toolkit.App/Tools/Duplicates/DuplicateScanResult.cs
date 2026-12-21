using Toolkit.Core;

namespace Toolkit.App.Tools.Duplicates;

public sealed record DuplicateScanResult(
    IReadOnlyList<DuplicateFile> Files,
    int Skipped,
    bool FolderUnreadable);
