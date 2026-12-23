using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public sealed class WindowLayoutRow : ViewModelBase
{
    private bool _selected;

    public WindowLayoutRow(WindowSnapshot snapshot)
    {
        Snapshot = snapshot;
    }

    public WindowSnapshot Snapshot { get; }
    public string ProcessName => Snapshot.ProcessName;
    public string Title => Snapshot.Title;
    public bool Selected { get => _selected; set => Set(ref _selected, value); }
}