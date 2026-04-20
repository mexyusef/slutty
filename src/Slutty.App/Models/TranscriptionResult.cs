namespace Slutty.App.Models;

public sealed class TranscriptionResult
{
    public required string Text { get; init; }

    public required string ProviderName { get; init; }
}
