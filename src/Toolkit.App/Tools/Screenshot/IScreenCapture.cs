using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public interface IScreenCapture
{
    CoreResult<CapturedImage> CaptureRegion();
    CoreResult<CapturedImage> CaptureWindow();
    CoreResult<CapturedImage> CaptureFullScreen();
}
