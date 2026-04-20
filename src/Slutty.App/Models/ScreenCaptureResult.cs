namespace Slutty.App.Models;

public sealed class ScreenCaptureResult
{
    public required string WindowTitle { get; init; }

    public required string FilePath { get; init; }

    public required int WindowLeft { get; init; }

    public required int WindowTop { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }
}
