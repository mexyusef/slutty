namespace Slutty.App.Models;

public sealed class AppSettings
{
    public string WorkerBaseUrl { get; set; } = "http://localhost:8787";

    public string AnalysisPrompt { get; set; } =
        "Describe what you see in this window and tell me the next concrete action I should take.";

    public bool IsTutorModeEnabled { get; set; }

    public bool AutoAnalyzeOnPushToTalk { get; set; } = true;

    public string SelectedModel { get; set; } = "claude-sonnet-4-6";

    public bool AutoCopyResponseEnabled { get; set; }

    public string TranscriptionMode { get; set; } = "Auto";

    public string SpeechCulture { get; set; } = "en-US";
}
