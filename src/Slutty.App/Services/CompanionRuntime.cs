using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using NAudio.Wave;
using Slutty.App.Models;
using Slutty.App.Views;

namespace Slutty.App.Services;

public sealed class CompanionRuntime : IDisposable
{
    private readonly IAppSettingsStore _appSettingsStore;
    private readonly IHotkeyMonitor _hotkeyMonitor;
    private readonly IUserIdleMonitor _userIdleMonitor;
    private readonly IAudioRecorder _audioRecorder;
    private readonly IAudioPlaybackService _audioPlaybackService;
    private readonly IAudioTranscriptionService _audioTranscriptionService;
    private readonly IScreenCaptureService _screenCaptureService;
    private readonly IAiTransport _aiTransport;
    private readonly OverlayWindowManager _overlayWindowManager;
    private readonly IUpdateService _updateService;
    private readonly List<ConversationTurn> _conversationHistory = [];

    public CompanionRuntime(
        IAppSettingsStore appSettingsStore,
        IHotkeyMonitor hotkeyMonitor,
        IUserIdleMonitor userIdleMonitor,
        IAudioRecorder audioRecorder,
        IAudioPlaybackService audioPlaybackService,
        IAudioTranscriptionService audioTranscriptionService,
        IScreenCaptureService screenCaptureService,
        IAiTransport aiTransport,
        OverlayWindowManager overlayWindowManager,
        IUpdateService updateService)
    {
        _appSettingsStore = appSettingsStore;
        _hotkeyMonitor = hotkeyMonitor;
        _userIdleMonitor = userIdleMonitor;
        _audioRecorder = audioRecorder;
        _audioPlaybackService = audioPlaybackService;
        _audioTranscriptionService = audioTranscriptionService;
        _screenCaptureService = screenCaptureService;
        _aiTransport = aiTransport;
        _overlayWindowManager = overlayWindowManager;
        _updateService = updateService;

        _hotkeyMonitor.PushToTalkPressed += OnPushToTalkPressed;
        _hotkeyMonitor.PushToTalkReleased += OnPushToTalkReleased;
        _userIdleMonitor.UserBecameIdle += OnUserBecameIdle;
        _audioRecorder.AudioLevelChanged += OnAudioLevelChanged;

        var settings = _appSettingsStore.Load();
        _aiTransport.WorkerBaseUrl = settings.WorkerBaseUrl;
        _aiTransport.SelectedModel = settings.SelectedModel;
        AnalysisPrompt = settings.AnalysisPrompt;
        IsTutorModeEnabled = settings.IsTutorModeEnabled;
        AutoAnalyzeOnPushToTalk = settings.AutoAnalyzeOnPushToTalk;
        SelectedModel = settings.SelectedModel;
        AutoCopyResponseEnabled = settings.AutoCopyResponseEnabled;
        TranscriptionMode = settings.TranscriptionMode;
        SpeechCulture = settings.SpeechCulture;
        CurrentVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0";
    }

    public event EventHandler? RuntimeStateChanged;

    private readonly List<SessionEvent> _sessionEvents = [];

    public IReadOnlyList<SessionEvent> SessionEvents => _sessionEvents;

    public CompanionVoiceState VoiceState { get; private set; } = CompanionVoiceState.Idle;

    public bool IsTutorModeEnabled { get; private set; }

    public bool IsStarted { get; private set; }

    public bool IsOverlayVisible => _overlayWindowManager.IsVisible;

    public string LastCaptureSummary { get; private set; } = "no capture yet";

    public string LastAnalysisSummary { get; private set; } = "no worker response yet";

    public string LastWorkerDiagnosticsSummary { get; private set; } = "no worker diagnostics yet";

    public string LastTtsSummary { get; private set; } = "no synthesized speech yet";

    public string LastRecordingSummary { get; private set; } = "no microphone recording yet";

    public string LastTranscriptSummary { get; private set; } = "no transcript yet";

    public string LastPointHintSummary { get; private set; } = "no point target";

    public string CurrentInputDraft { get; private set; } = "hold Ctrl + Alt to speak";

    public float LiveAudioLevel { get; private set; }

    public string StreamingResponseText { get; private set; } = string.Empty;

    public string SelectedModel { get; private set; } = "claude-sonnet-4-6";

    public bool AutoCopyResponseEnabled { get; private set; }

    public string LastUpdateSummary { get; private set; } = "update status not checked yet";

    public string CurrentVersion { get; }

    public string ElementQuery { get; private set; } = "the primary action button";

    public string TranscriptionMode { get; private set; } = "Auto";

    public string SpeechCulture { get; private set; } = "en-US";

    public string PlaybackSummary => _audioPlaybackService.IsPlaying ? "playing" : "stopped";

    public bool AutoAnalyzeOnPushToTalk { get; private set; }

    public int ConversationTurnCount => _conversationHistory.Count;

    private bool _isBackgroundTutorObservationRunning;
    private DateTimeOffset _lastTutorObservationAt = DateTimeOffset.MinValue;

    public string WorkerBaseUrl
    {
        get => _aiTransport.WorkerBaseUrl;
        set
        {
            _aiTransport.WorkerBaseUrl = value.Trim();
            SaveSettings();
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private string _analysisPrompt =
        "Describe what you see in this window and tell me the next concrete action I should take.";

    public string AnalysisPrompt
    {
        get => _analysisPrompt;
        set
        {
            _analysisPrompt = value;
            SaveSettings();
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string HotkeySummary => "global push-to-talk: ctrl + alt";

    public string SelectedModelSummary => SelectedModel;

    public string OnboardingSummary =>
        "1. Start the runtime." + Environment.NewLine +
        "2. Confirm your worker URL." + Environment.NewLine +
        "3. Toggle the overlay." + Environment.NewLine +
        "4. Try Analyze Foreground Window or select a region." + Environment.NewLine +
        "5. Hold Ctrl + Alt for push-to-talk.";

    public string ReadinessSummary =>
        $"runtime: {(IsStarted ? "ready" : "not started")} | worker: {(string.IsNullOrWhiteSpace(WorkerBaseUrl) ? "missing" : "configured")} | mic: {(WaveIn.DeviceCount > 0 ? "detected" : "not detected")} | overlay: {(IsOverlayVisible ? "visible" : "hidden")}";

    public string RuntimeSummary =>
        "Keep overlay, voice, tutor mode, and AI orchestration here.";

    public string AssumptionsSummary =>
        "The first Windows milestone should validate global hotkeys, focused-window capture, an always-on-top overlay, and the worker-backed chat/TTS/transcription loop before any feature parity work.";

    public string PortingNotes =>
        string.Join(
            Environment.NewLine + Environment.NewLine,
            "1. Reuse Windows techniques, not product structure.",
            "2. Start with explicit seams: hotkey monitor, capture service, overlay manager, dictation pipeline, AI transport.",
            $"3. Capture strategy: {_screenCaptureService.DescribeCurrentStrategy()}",
            $"4. Worker strategy: {_aiTransport.DescribeContract()}");

    public string WorkerContractState => _aiTransport.WorkerRouteSummary;

    public void SetSelectedModel(string model)
    {
        if (string.IsNullOrWhiteSpace(model) || string.Equals(SelectedModel, model, StringComparison.Ordinal))
        {
            return;
        }

        SelectedModel = model.Trim();
        _aiTransport.SelectedModel = SelectedModel;
        SaveSettings();
        AddSessionEvent($"model set to {SelectedModel}");
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleAutoCopyResponse()
    {
        AutoCopyResponseEnabled = !AutoCopyResponseEnabled;
        SaveSettings();
        AddSessionEvent($"auto copy {(AutoCopyResponseEnabled ? "enabled" : "disabled")}");
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetElementQuery(string query)
    {
        ElementQuery = string.IsNullOrWhiteSpace(query) ? "the primary action button" : query.Trim();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetTranscriptionMode(string mode)
    {
        var normalized = string.IsNullOrWhiteSpace(mode) ? "Auto" : mode.Trim();
        if (TranscriptionMode == normalized)
        {
            return;
        }

        TranscriptionMode = normalized;
        SaveSettings();
        AddSessionEvent($"transcription mode set to {TranscriptionMode}");
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetSpeechCulture(string culture)
    {
        var normalized = string.IsNullOrWhiteSpace(culture) ? "en-US" : culture.Trim();
        if (SpeechCulture == normalized)
        {
            return;
        }

        SpeechCulture = normalized;
        SaveSettings();
        AddSessionEvent($"speech culture set to {SpeechCulture}");
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleAutoAnalyzeOnPushToTalk()
    {
        AutoAnalyzeOnPushToTalk = !AutoAnalyzeOnPushToTalk;
        SaveSettings();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Start()
    {
        if (IsStarted)
        {
            return;
        }

        _hotkeyMonitor.Start();
        _userIdleMonitor.Start();
        IsStarted = true;
        VoiceState = CompanionVoiceState.Idle;
        AddSessionEvent("runtime started");
        CurrentInputDraft = "runtime ready";
        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
        _ = CheckForUpdatesAsync();
    }

    public void ToggleOverlay()
    {
        if (_overlayWindowManager.IsVisible)
        {
            _overlayWindowManager.Hide();
            AddSessionEvent("overlay hidden");
        }
        else
        {
            RefreshOverlayState();
            _overlayWindowManager.Show();
            AddSessionEvent("overlay shown");
        }

        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void CaptureForegroundWindow()
    {
        try
        {
            var captureResult = _screenCaptureService.CaptureForegroundWindow();
            LastCaptureSummary = $"{captureResult.WindowTitle} ({captureResult.Width}x{captureResult.Height}) saved to {captureResult.FilePath}";
            AddSessionEvent($"foreground capture saved: {captureResult.WindowTitle}");
        }
        catch (Exception ex)
        {
            LastCaptureSummary = $"capture failed: {ex.Message}";
            AddSessionEvent(LastCaptureSummary);
        }

        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task AnalyzeForegroundWindowAsync(CancellationToken cancellationToken = default)
    {
        if (!IsStarted)
        {
            LastAnalysisSummary = "runtime not started";
            AddSessionEvent(LastAnalysisSummary);
            RefreshOverlayState();
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        try
        {
            VoiceState = CompanionVoiceState.Processing;
            StreamingResponseText = string.Empty;
            RefreshOverlayState();
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);

            var captureResult = _screenCaptureService.CaptureForegroundWindow();
            LastCaptureSummary = $"{captureResult.WindowTitle} ({captureResult.Width}x{captureResult.Height}) saved to {captureResult.FilePath}";

            var transcriptText = LastTranscriptSummary == "no transcript yet"
                ? null
                : LastTranscriptSummary;
            var analysisResult = await _aiTransport.AnalyzeForegroundWindowAsync(
                captureResult,
                AnalysisPrompt,
                transcriptText,
                _conversationHistory,
                HandleStreamingText,
                cancellationToken);

            VoiceState = CompanionVoiceState.Responding;
            StreamingResponseText = analysisResult.ResponseText;
            LastAnalysisSummary = $"[{analysisResult.Model}] {analysisResult.ResponseText}";
            LastPointHintSummary = analysisResult.PointHint is null
                ? "no point target"
                : $"{analysisResult.PointHint.Label} at {analysisResult.PointHint.X:0},{analysisResult.PointHint.Y:0} on {analysisResult.PointHint.ScreenName}";
            _overlayWindowManager.UpdatePointHint(analysisResult.PointHint);
            _conversationHistory.Add(new ConversationTurn
            {
                UserText = string.IsNullOrWhiteSpace(transcriptText) ? AnalysisPrompt : $"{AnalysisPrompt}{Environment.NewLine}{Environment.NewLine}User said: {transcriptText}",
                AssistantText = analysisResult.ResponseText
            });
            if (_conversationHistory.Count > 12)
            {
                _conversationHistory.RemoveAt(0);
            }
            AddSessionEvent($"worker analysis completed with model {analysisResult.Model}");
            if (analysisResult.PointHint is not null)
            {
                AddSessionEvent($"point hint parsed: {analysisResult.PointHint.Label}");
            }
            if (AutoCopyResponseEnabled)
            {
                TryCopyResponse(analysisResult.ResponseText);
            }
            RefreshOverlayState();
        }
        catch (Exception ex)
        {
            LastAnalysisSummary = $"analysis failed: {ex.Message}";
            StreamingResponseText = string.Empty;
            LastPointHintSummary = "no point target";
            _overlayWindowManager.UpdatePointHint(null);
            AddSessionEvent(LastAnalysisSummary);
            RefreshOverlayState();
        }
        finally
        {
            VoiceState = CompanionVoiceState.Idle;
            RefreshOverlayState();
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task AnalyzeSelectedRegionAsync(CancellationToken cancellationToken = default)
    {
        if (!IsStarted)
        {
            LastAnalysisSummary = "runtime not started";
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        var selectionWindow = new RegionSelectionWindow();
        var result = selectionWindow.ShowDialog();
        if (result != true || selectionWindow.SelectedRegion is null)
        {
            AddSessionEvent("region selection cancelled");
            return;
        }

        var capture = _screenCaptureService.CaptureRegion(selectionWindow.SelectedRegion.Value, "Selected region");
        LastCaptureSummary = $"{capture.WindowTitle} ({capture.Width}x{capture.Height}) saved to {capture.FilePath}";
        await AnalyzeCaptureAsync(capture, AnalysisPrompt, cancellationToken);
    }

    public async Task LocateElementInForegroundAsync(CancellationToken cancellationToken = default)
    {
        if (!IsStarted)
        {
            LastAnalysisSummary = "runtime not started";
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        var capture = _screenCaptureService.CaptureForegroundWindow();
        LastCaptureSummary = $"{capture.WindowTitle} ({capture.Width}x{capture.Height}) saved to {capture.FilePath}";
        var prompt = $"Find the UI element that matches this request: {ElementQuery}. Briefly explain what it is. If visible, include a [POINT:x,y:label:screenN] tag.";
        await AnalyzeCaptureAsync(capture, prompt, cancellationToken);
    }

    public async Task CheckWorkerDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var diagnosticsResult = await _aiTransport.GetWorkerDiagnosticsAsync(cancellationToken);
            LastWorkerDiagnosticsSummary = $"transcription token preview: {diagnosticsResult.TokenPreview}";
            AddSessionEvent("worker transcription token fetched");
        }
        catch (Exception ex)
        {
            LastWorkerDiagnosticsSummary = $"worker diagnostics failed: {ex.Message}";
            AddSessionEvent(LastWorkerDiagnosticsSummary);
        }

        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task GenerateSpeechSampleAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var synthesisResult = await _aiTransport.SynthesizeSpeechAsync(
                "This is a Windows port test for worker text to speech route.",
                cancellationToken);
            _audioPlaybackService.PlayFile(synthesisResult.FilePath);
            LastTtsSummary = $"saved {synthesisResult.ByteCount} bytes to {synthesisResult.FilePath}";
            AddSessionEvent("tts sample generated and playback started");
        }
        catch (Exception ex)
        {
            LastTtsSummary = $"speech synthesis failed: {ex.Message}";
            AddSessionEvent(LastTtsSummary);
        }

        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleTutorMode()
    {
        IsTutorModeEnabled = !IsTutorModeEnabled;
        SaveSettings();
        AddSessionEvent($"tutor mode {(IsTutorModeEnabled ? "enabled" : "disabled")}");
        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SimulatePushToTalk()
    {
        OnPushToTalkPressed(this, EventArgs.Empty);
        OnPushToTalkReleased(this, EventArgs.Empty);
    }

    private void OnPushToTalkPressed(object? sender, EventArgs e)
    {
        if (!IsStarted)
        {
            return;
        }

        VoiceState = CompanionVoiceState.Listening;
        CurrentInputDraft = "listening... release Ctrl + Alt to transcribe";
        LiveAudioLevel = 0;
        try
        {
            _audioRecorder.StartRecording();
            LastRecordingSummary = "recording from default microphone...";
            AddSessionEvent("microphone recording started");
        }
        catch (Exception ex)
        {
            LastRecordingSummary = $"recording failed to start: {ex.Message}";
            VoiceState = CompanionVoiceState.Idle;
            AddSessionEvent(LastRecordingSummary);
        }

        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPushToTalkReleased(object? sender, EventArgs e)
    {
        if (!IsStarted || VoiceState != CompanionVoiceState.Listening)
        {
            return;
        }

        VoiceState = CompanionVoiceState.Processing;
        CurrentInputDraft = "transcribing recorded audio...";
        string? recordedAudioFilePath = null;
        try
        {
            if (_audioRecorder.IsRecording)
            {
                var recordingResult = _audioRecorder.StopRecording();
                LastRecordingSummary = $"saved {recordingResult.Duration.TotalSeconds:F1}s recording to {recordingResult.FilePath}";
                AddSessionEvent("microphone recording saved");
                recordedAudioFilePath = recordingResult.FilePath;
            }
        }
        catch (Exception ex)
        {
            LastRecordingSummary = $"recording failed to stop: {ex.Message}";
            AddSessionEvent(LastRecordingSummary);
        }

        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);

        VoiceState = CompanionVoiceState.Responding;
        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);

        VoiceState = CompanionVoiceState.Idle;
        CurrentInputDraft = "hold Ctrl + Alt to speak";
        LiveAudioLevel = 0;
        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);

        if (!string.IsNullOrWhiteSpace(recordedAudioFilePath))
        {
            _ = HandleCompletedPushToTalkAsync(recordedAudioFilePath);
        }
    }

    private void RefreshOverlayState()
    {
        var overlayText = VoiceState switch
        {
            CompanionVoiceState.Listening => "listening for push-to-talk input",
            CompanionVoiceState.Processing => "processing the current interaction",
            CompanionVoiceState.Responding when !string.IsNullOrWhiteSpace(StreamingResponseText) => StreamingResponseText,
            CompanionVoiceState.Responding when !string.IsNullOrWhiteSpace(LastAnalysisSummary) => LastAnalysisSummary,
            _ when !string.IsNullOrWhiteSpace(LastTranscriptSummary) && LastTranscriptSummary != "no transcript yet" => LastTranscriptSummary,
            _ when !string.IsNullOrWhiteSpace(LastAnalysisSummary) && LastAnalysisSummary != "no worker response yet" => LastAnalysisSummary,
            _ when !string.IsNullOrWhiteSpace(LastRecordingSummary) && LastRecordingSummary != "no microphone recording yet" => LastRecordingSummary,
            _ when !string.IsNullOrWhiteSpace(LastCaptureSummary) && LastCaptureSummary != "no capture yet" => LastCaptureSummary,
            _ => "ready for ctrl + alt"
        };

        _overlayWindowManager.UpdateCompanionState(VoiceState, overlayText);
        _overlayWindowManager.UpdateAudioLevel(LiveAudioLevel);
    }

    private void SaveSettings()
    {
        _appSettingsStore.Save(new AppSettings
        {
            WorkerBaseUrl = WorkerBaseUrl,
            AnalysisPrompt = AnalysisPrompt,
            IsTutorModeEnabled = IsTutorModeEnabled,
            AutoAnalyzeOnPushToTalk = AutoAnalyzeOnPushToTalk,
            SelectedModel = SelectedModel,
            AutoCopyResponseEnabled = AutoCopyResponseEnabled,
            TranscriptionMode = TranscriptionMode,
            SpeechCulture = SpeechCulture
        });
    }

    public async Task CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var updateResult = await _updateService.CheckForUpdatesAsync(cancellationToken);
            LastUpdateSummary = updateResult.IsUpdateAvailable
                ? $"{updateResult.Summary} ({updateResult.ReleaseUrl})"
                : updateResult.Summary;
            AddSessionEvent(updateResult.IsUpdateAvailable
                ? $"update available: {updateResult.LatestVersion}"
                : "update check completed");
        }
        catch (Exception ex)
        {
            LastUpdateSummary = $"update check failed: {ex.Message}";
            AddSessionEvent(LastUpdateSummary);
        }

        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task AnalyzeCaptureAsync(ScreenCaptureResult captureResult, string prompt, CancellationToken cancellationToken)
    {
        try
        {
            VoiceState = CompanionVoiceState.Processing;
            StreamingResponseText = string.Empty;
            RefreshOverlayState();
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);

            var transcriptText = LastTranscriptSummary == "no transcript yet" ? null : LastTranscriptSummary;
            var analysisResult = await _aiTransport.AnalyzeForegroundWindowAsync(
                captureResult,
                prompt,
                transcriptText,
                _conversationHistory,
                HandleStreamingText,
                cancellationToken);

            VoiceState = CompanionVoiceState.Responding;
            StreamingResponseText = analysisResult.ResponseText;
            LastAnalysisSummary = $"[{analysisResult.Model}] {analysisResult.ResponseText}";
            LastPointHintSummary = analysisResult.PointHint is null
                ? "no point target"
                : $"{analysisResult.PointHint.Label} at {analysisResult.PointHint.X:0},{analysisResult.PointHint.Y:0} on {analysisResult.PointHint.ScreenName}";
            _overlayWindowManager.UpdatePointHint(analysisResult.PointHint);
            AddSessionEvent($"analysis completed with model {analysisResult.Model}");
            if (analysisResult.PointHint is not null)
            {
                AddSessionEvent($"point hint parsed: {analysisResult.PointHint.Label}");
            }
            if (AutoCopyResponseEnabled)
            {
                TryCopyResponse(analysisResult.ResponseText);
            }
        }
        catch (Exception ex)
        {
            LastAnalysisSummary = $"analysis failed: {ex.Message}";
            StreamingResponseText = string.Empty;
            LastPointHintSummary = "no point target";
            _overlayWindowManager.UpdatePointHint(null);
            AddSessionEvent(LastAnalysisSummary);
        }
        finally
        {
            VoiceState = CompanionVoiceState.Idle;
            RefreshOverlayState();
            RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void HandleStreamingText(string accumulatedText)
    {
        VoiceState = CompanionVoiceState.Responding;
        StreamingResponseText = accumulatedText;
        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void TryCopyResponse(string responseText)
    {
        try
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() => System.Windows.Clipboard.SetText(responseText));
            AddSessionEvent("assistant response copied to clipboard");
        }
        catch (Exception ex)
        {
            AddSessionEvent($"clipboard copy failed: {ex.Message}");
        }
    }

    private void AddSessionEvent(string message)
    {
        _sessionEvents.Insert(0, new SessionEvent
        {
            Timestamp = DateTimeOffset.Now,
            Message = message
        });

        if (_sessionEvents.Count > 40)
        {
            _sessionEvents.RemoveAt(_sessionEvents.Count - 1);
        }
    }

    private async Task TranscribeRecordedAudioAsync(string audioFilePath)
    {
        try
        {
            var transcriptionResult = await _audioTranscriptionService.TranscribeAsync(audioFilePath, CancellationToken.None);
            LastTranscriptSummary = $"[{transcriptionResult.ProviderName}] {transcriptionResult.Text}";
            AddSessionEvent("audio transcription completed");
        }
        catch (Exception ex)
        {
            LastTranscriptSummary = $"transcription failed: {ex.Message}";
            AddSessionEvent(LastTranscriptSummary);
        }

        RefreshOverlayState();
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task HandleCompletedPushToTalkAsync(string audioFilePath)
    {
        await TranscribeRecordedAudioAsync(audioFilePath);

        if (AutoAnalyzeOnPushToTalk)
        {
            AddSessionEvent("auto analyze started after transcription");
            await AnalyzeForegroundWindowAsync();
        }
    }

    private void OnUserBecameIdle(object? sender, EventArgs e)
    {
        if (!IsStarted
            || !IsTutorModeEnabled
            || _isBackgroundTutorObservationRunning
            || VoiceState != CompanionVoiceState.Idle
            || _audioRecorder.IsRecording
            || _audioPlaybackService.IsPlaying
            || DateTimeOffset.Now - _lastTutorObservationAt < TimeSpan.FromSeconds(12))
        {
            return;
        }

        _ = RunTutorObservationAsync();
    }

    private async Task RunTutorObservationAsync()
    {
        _isBackgroundTutorObservationRunning = true;
        _lastTutorObservationAt = DateTimeOffset.Now;
        AddSessionEvent("tutor idle observation started");

        var previousPrompt = AnalysisPrompt;

        try
        {
            AnalysisPrompt =
                "The user is idle after interacting with this app. Briefly describe what is on screen and suggest the next single concrete action they should try.";
            await AnalyzeForegroundWindowAsync();
        }
        finally
        {
            AnalysisPrompt = previousPrompt;
            _isBackgroundTutorObservationRunning = false;
        }
    }

    private void OnAudioLevelChanged(float level)
    {
        LiveAudioLevel = level;
        RuntimeStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _hotkeyMonitor.PushToTalkPressed -= OnPushToTalkPressed;
        _hotkeyMonitor.PushToTalkReleased -= OnPushToTalkReleased;
        _userIdleMonitor.UserBecameIdle -= OnUserBecameIdle;
        _audioRecorder.AudioLevelChanged -= OnAudioLevelChanged;
        _hotkeyMonitor.Dispose();
        _userIdleMonitor.Dispose();
        _audioRecorder.Dispose();
        _audioPlaybackService.Dispose();
        _overlayWindowManager.Dispose();
    }
}
