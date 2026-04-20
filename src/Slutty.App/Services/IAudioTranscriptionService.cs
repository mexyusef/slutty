using Slutty.App.Models;

namespace Slutty.App.Services;

public interface IAudioTranscriptionService
{
    Task<TranscriptionResult> TranscribeAsync(string audioFilePath, CancellationToken cancellationToken);
}
