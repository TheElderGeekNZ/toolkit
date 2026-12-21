using Toolkit.Core;

namespace Toolkit.App.Tools.Clipboard;

public interface IClipboardSource
{
    CoreResult<string> ReadText();
    CoreResult<bool> WriteText(string text);
}
