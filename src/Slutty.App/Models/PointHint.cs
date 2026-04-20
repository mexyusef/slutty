namespace Slutty.App.Models;

public sealed class PointHint
{
    public required double X { get; init; }

    public required double Y { get; init; }

    public required double SourceWidth { get; init; }

    public required double SourceHeight { get; init; }

    public required double WindowLeft { get; init; }

    public required double WindowTop { get; init; }

    public required string Label { get; init; }

    public required string ScreenName { get; init; }
}
