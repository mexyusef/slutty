namespace Slutty.App.Models;

public sealed class AudioRecordingResult
{
    public required string FilePath { get; init; }

    public required TimeSpan Duration { get; init; }
}
