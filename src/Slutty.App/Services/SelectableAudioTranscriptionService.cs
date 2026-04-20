using System;
using System.Threading;
using System.Threading.Tasks;
using Slutty.App.Models;

namespace Slutty.App.Services;

public sealed class SelectableAudioTranscriptionService : IAudioTranscriptionService
{
    private readonly IAudioTranscriptionService _assemblyAiService;
    private readonly IAudioTranscriptionService _windowsSpeechService;
    private readonly Func<string> _modeAccessor;

    public SelectableAudioTranscriptionService(
        IAudioTranscriptionService assemblyAiService,
        IAudioTranscriptionService windowsSpeechService,
        Func<string> modeAccessor)
    {
        _assemblyAiService = assemblyAiService;
        _windowsSpeechService = windowsSpeechService;
        _modeAccessor = modeAccessor;
    }

    public async Task<TranscriptionResult> TranscribeAsync(string audioFilePath, CancellationToken cancellationToken)
    {
        var mode = (_modeAccessor() ?? "Auto").Trim();

        if (string.Equals(mode, "WindowsSpeech", StringComparison.OrdinalIgnoreCase))
        {
            return await _windowsSpeechService.TranscribeAsync(audioFilePath, cancellationToken);
        }

        if (string.Equals(mode, "AssemblyAI", StringComparison.OrdinalIgnoreCase))
        {
            return await _assemblyAiService.TranscribeAsync(audioFilePath, cancellationToken);
        }

        try
        {
            return await _assemblyAiService.TranscribeAsync(audioFilePath, cancellationToken);
        }
        catch
        {
            var fallback = await _windowsSpeechService.TranscribeAsync(audioFilePath, cancellationToken);
            return new TranscriptionResult
            {
                Text = fallback.Text,
                ProviderName = $"{fallback.ProviderName} (fallback)"
            };
        }
    }
}
