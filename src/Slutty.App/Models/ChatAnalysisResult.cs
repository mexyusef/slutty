namespace Slutty.App.Models;

public sealed class ChatAnalysisResult
{
    public required string ResponseText { get; init; }

    public required string Model { get; init; }

    public bool WasStreamed { get; init; }

    public PointHint? PointHint { get; init; }
}
