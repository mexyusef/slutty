using System;
using System.Globalization;
using System.Speech.Recognition;
using System.Threading;
using System.Threading.Tasks;
using Slutty.App.Models;

namespace Slutty.App.Services;

public sealed class WindowsSpeechTranscriptionService : IAudioTranscriptionService
{
    private readonly CultureInfo _cultureInfo;

    public WindowsSpeechTranscriptionService(string cultureName = "en-US")
    {
        _cultureInfo = CultureInfo.GetCultureInfo(cultureName);
    }

    public Task<TranscriptionResult> TranscribeAsync(string audioFilePath, CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var speechEngine = new SpeechRecognitionEngine(_cultureInfo);
            speechEngine.LoadGrammar(new DictationGrammar());
            speechEngine.SetInputToWaveFile(audioFilePath);

            var recognitionResult = speechEngine.Recognize();
            var text = recognitionResult?.Text?.Trim() ?? string.Empty;

            return new TranscriptionResult
            {
                Text = string.IsNullOrWhiteSpace(text) ? "(no speech recognized)" : text,
                ProviderName = $"Windows Speech ({_cultureInfo.Name})"
            };
        }, cancellationToken);
    }
}
