using Toolkit.Core;

namespace Toolkit.App.Tools.ColorPicker;

public interface IScreenColorSource
{
    CoreResult<ColorValue> Pick();
}
