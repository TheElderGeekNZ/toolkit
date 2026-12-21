using Toolkit.Core;

namespace Toolkit.App.Tools.Clipboard;

public sealed class WindowsClipboardSource : IClipboardSource
{
    public CoreResult<string> ReadText()
    {
        try
        {
            if (!System.Windows.Clipboard.ContainsText())
                return CoreResult<string>.Success("");
            return CoreResult<string>.Success(System.Windows.Clipboard.GetText());
        }
        catch (Exception)
        {
            return CoreResult<string>.Fail("The clipboard could not be read.");
        }
    }

    public CoreResult<bool> WriteText(string text)
    {
        try
        {
            System.Windows.Clipboard.SetText(text);
            return CoreResult<bool>.Success(true);
        }
        catch (Exception)
        {
            return CoreResult<bool>.Fail("The clipboard could not be written.");
        }
    }
}
