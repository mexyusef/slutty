using Slutty.App.Models;

namespace Slutty.App.Services;

public interface IScreenCaptureService
{
    string CaptureMode { get; }

    string DescribeCurrentStrategy();

    ScreenCaptureResult CaptureForegroundWindow();

    ScreenCaptureResult CaptureRegion(System.Drawing.Rectangle region, string title);
}
