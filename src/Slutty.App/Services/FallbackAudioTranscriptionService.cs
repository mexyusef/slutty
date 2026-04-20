using System;
using System.Threading;
using System.Threading.Tasks;
using Slutty.App.Models;

namespace Slutty.App.Services;

public sealed class FallbackAudioTranscriptionService : IAudioTranscriptionService
{
    private readonly IAudioTranscriptionService _primary;
    private readonly IAudioTranscriptionService _fallback;

    public FallbackAudioTranscriptionService(
        IAudioTranscriptionService primary,
        IAudioTranscriptionService fallback)
    {
        _primary = primary;
        _fallback = fallback;
    }

    public async Task<TranscriptionResult> TranscribeAsync(string audioFilePath, CancellationToken cancellationToken)
    {
        try
        {
            return await _primary.TranscribeAsync(audioFilePath, cancellationToken);
        }
        catch
        {
            var fallbackResult = await _fallback.TranscribeAsync(audioFilePath, cancellationToken);
            return new TranscriptionResult
            {
                Text = fallbackResult.Text,
                ProviderName = $"{fallbackResult.ProviderName} (fallback)"
            };
        }
    }
}
