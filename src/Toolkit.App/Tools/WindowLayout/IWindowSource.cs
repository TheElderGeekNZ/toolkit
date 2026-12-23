using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public interface IWindowSource
{
    CoreResult<IReadOnlyList<WindowSnapshot>> List();
    CoreResult<IReadOnlyList<ScreenRect>> Screens();
    CoreResult<bool> Move(WindowSnapshot window, ScreenRect bounds);
}