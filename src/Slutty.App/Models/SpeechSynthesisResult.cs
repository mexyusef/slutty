namespace Slutty.App.Models;

public sealed class SpeechSynthesisResult
{
    public required string FilePath { get; init; }

    public required int ByteCount { get; init; }
}
