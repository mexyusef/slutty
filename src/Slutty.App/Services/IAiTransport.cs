using System.Threading;
using System.Threading.Tasks;
using Slutty.App.Models;

namespace Slutty.App.Services;

public interface IAiTransport
{
    string WorkerRouteSummary { get; }

    string WorkerBaseUrl { get; set; }

    string SelectedModel { get; set; }

    string DescribeContract();

    Task<ChatAnalysisResult> AnalyzeForegroundWindowAsync(
        ScreenCaptureResult captureResult,
        string userPrompt,
        string? transcriptText,
        IReadOnlyList<ConversationTurn> conversationHistory,
        Action<string>? onStreamingText,
        CancellationToken cancellationToken);

    Task<WorkerDiagnosticsResult> GetWorkerDiagnosticsAsync(CancellationToken cancellationToken);

    Task<SpeechSynthesisResult> SynthesizeSpeechAsync(
        string text,
        CancellationToken cancellationToken);
}
