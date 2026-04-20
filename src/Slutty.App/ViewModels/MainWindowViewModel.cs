using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Slutty.App.Infrastructure;
using Slutty.App.Models;
using Slutty.App.Services;
using Slutty.App.Views;

namespace Slutty.App.ViewModels;

public sealed class MainWindowViewModel : BindableBase
{
    private readonly CompanionRuntime _companionRuntime;

    public MainWindowViewModel(CompanionRuntime companionRuntime)
    {
        _companionRuntime = companionRuntime;
        _companionRuntime.RuntimeStateChanged += OnRuntimeStateChanged;

        StartRuntimeCommand = new RelayCommand(StartRuntime);
        ToggleTutorModeCommand = new RelayCommand(ToggleTutorMode);
        ToggleAutoAnalyzeOnPushToTalkCommand = new RelayCommand(ToggleAutoAnalyzeOnPushToTalk);
        SimulateHotkeyPressCommand = new RelayCommand(SimulateHotkeyPress);
        ToggleOverlayCommand = new RelayCommand(ToggleOverlay);
        CaptureForegroundWindowCommand = new RelayCommand(CaptureForegroundWindow);
        AnalyzeForegroundWindowCommand = new RelayCommand(AnalyzeForegroundWindow);
        CheckWorkerDiagnosticsCommand = new RelayCommand(CheckWorkerDiagnostics);
        GenerateSpeechSampleCommand = new RelayCommand(GenerateSpeechSample);
        ToggleAutoCopyResponseCommand = new RelayCommand(ToggleAutoCopyResponse);
        CheckForUpdatesCommand = new RelayCommand(CheckForUpdates);
        AnalyzeSelectedRegionCommand = new RelayCommand(AnalyzeSelectedRegion);
        LocateElementCommand = new RelayCommand(LocateElement);
        OpenSettingsCommand = new RelayCommand(OpenSettings);

        PlannedWorkItems = new ObservableCollection<PlannedWorkItem>
        {
            new()
            {
                Title = "Global Push-to-Talk",
                Description = "Create modifier-based shortcut handling to Windows with a proper low-level keyboard hook or raw input path."
            },
            new()
            {
                Title = "Focused Window Capture",
                Description = "Implement Graphics Capture for the active window and keep a desktop fallback when the target app cannot be isolated."
            },
            new()
            {
                Title = "Overlay Companion",
                Description = "Build a click-through topmost overlay window for the companion cursor, response bubble, and pointing animation."
            },
            new()
            {
                Title = "Worker Integration",
                Description = "Create Cloudflare worker routes for Claude chat, ElevenLabs TTS, and AssemblyAI token exchange."
            }
        };

        Refresh();
    }

    public RelayCommand StartRuntimeCommand { get; }

    public RelayCommand ToggleTutorModeCommand { get; }

    public RelayCommand ToggleAutoAnalyzeOnPushToTalkCommand { get; }

    public RelayCommand SimulateHotkeyPressCommand { get; }

    public RelayCommand ToggleOverlayCommand { get; }

    public RelayCommand CaptureForegroundWindowCommand { get; }

    public RelayCommand AnalyzeForegroundWindowCommand { get; }

    public RelayCommand CheckWorkerDiagnosticsCommand { get; }

    public RelayCommand GenerateSpeechSampleCommand { get; }

    public RelayCommand ToggleAutoCopyResponseCommand { get; }

    public RelayCommand CheckForUpdatesCommand { get; }

    public RelayCommand AnalyzeSelectedRegionCommand { get; }

    public RelayCommand LocateElementCommand { get; }

    public RelayCommand OpenSettingsCommand { get; }

    public ObservableCollection<PlannedWorkItem> PlannedWorkItems { get; }

    public ObservableCollection<SessionEvent> SessionEvents { get; } = [];

    public string StatusBadgeText => _companionRuntime.IsStarted ? "runtime bootstrapped" : "scaffold only";

    public string StreamingResponseSummary => string.IsNullOrWhiteSpace(_companionRuntime.StreamingResponseText)
        ? "waiting for streamed response..."
        : _companionRuntime.StreamingResponseText;

    public string RuntimeSummary => _companionRuntime.RuntimeSummary;

    public string OnboardingSummary => _companionRuntime.OnboardingSummary;

    public string ReadinessSummary => _companionRuntime.ReadinessSummary;

    public double LiveAudioLevelPercent => _companionRuntime.LiveAudioLevel * 100.0;

    public string CurrentInputDraft => _companionRuntime.CurrentInputDraft;

    public string GettingStartedSummary =>
        "1. Set Worker Base Url to your running worker or local wrangler instance." + Environment.NewLine +
        "2. Click Start Runtime so hotkeys, idle detection, and audio services are live." + Environment.NewLine +
        "3. Click Toggle Overlay if you want the floating companion visible on the desktop." + Environment.NewLine +
        "4. Click Analyze Foreground Window for the fastest demo, or hold Ctrl + Alt to test push-to-talk.";

    public string NextStepSummary
    {
        get
        {
            if (!_companionRuntime.IsStarted)
            {
                return "Start the runtime first. Until then the buttons only change local state.";
            }

            if (string.IsNullOrWhiteSpace(WorkerBaseUrl))
            {
                return "Set Worker Base Url. Analyze, token, and TTS features need a live worker.";
            }

            if (!_companionRuntime.IsOverlayVisible)
            {
                return "Turn on the overlay if you want visible desktop feedback instead of just session logs.";
            }

            if (_companionRuntime.LastAnalysisSummary.StartsWith("analysis failed:", StringComparison.OrdinalIgnoreCase))
            {
                return "Analysis failed. Check the worker URL and use Check Worker Token to confirm the backend is reachable.";
            }

            if (_companionRuntime.LastAnalysisSummary == "no worker response yet")
            {
                return "Open any target window, then click Analyze Foreground Window to see the full capture-to-worker loop.";
            }

            return "The app is live. Use Ctrl + Alt for push-to-talk, or keep tutor mode enabled and go idle to trigger a proactive observation.";
        }
    }

    public string RuntimeReadinessSummary
    {
        get
        {
            var runtime = _companionRuntime.IsStarted ? "runtime started" : "runtime stopped";
            var worker = string.IsNullOrWhiteSpace(WorkerBaseUrl) ? "worker not configured" : $"worker set to {WorkerBaseUrl}";
            var overlay = _companionRuntime.IsOverlayVisible ? "overlay visible" : "overlay hidden";
            var autoAnalyze = _companionRuntime.AutoAnalyzeOnPushToTalk ? "auto analyze on" : "auto analyze off";
            return $"{runtime} | {worker} | {overlay} | {autoAnalyze}";
        }
    }

    public string LastActionSummary =>
        _companionRuntime.SessionEvents.FirstOrDefault()?.Message ?? "no actions yet";

    public string CurrentVoiceState => _companionRuntime.VoiceState.ToString().ToLowerInvariant();

    public string TutorModeState => _companionRuntime.IsTutorModeEnabled ? "enabled" : "disabled";

    public string WorkerContractState => _companionRuntime.WorkerContractState;

    public string PortingNotes => _companionRuntime.PortingNotes;

    public string AssumptionsSummary => _companionRuntime.AssumptionsSummary;

    public string OverlayState => _companionRuntime.IsOverlayVisible ? "visible" : "hidden";

    public string LastCaptureSummary => _companionRuntime.LastCaptureSummary;

    public string HotkeySummary => _companionRuntime.HotkeySummary;

    public string WorkerBaseUrl
    {
        get => _companionRuntime.WorkerBaseUrl;
        set
        {
            if (_companionRuntime.WorkerBaseUrl == value)
            {
                return;
            }

            _companionRuntime.WorkerBaseUrl = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WorkerContractState));
        }
    }

    public string AnalysisPrompt
    {
        get => _companionRuntime.AnalysisPrompt;
        set
        {
            if (_companionRuntime.AnalysisPrompt == value)
            {
                return;
            }

            _companionRuntime.AnalysisPrompt = value;
            OnPropertyChanged();
        }
    }

    public string LastAnalysisSummary => _companionRuntime.LastAnalysisSummary;

    public string LastUpdateSummary => _companionRuntime.LastUpdateSummary;

    public string LastWorkerDiagnosticsSummary => _companionRuntime.LastWorkerDiagnosticsSummary;

    public string LastTtsSummary => _companionRuntime.LastTtsSummary;

    public string LastRecordingSummary => _companionRuntime.LastRecordingSummary;

    public string PlaybackSummary => _companionRuntime.PlaybackSummary;

    public string AutoAnalyzeState => _companionRuntime.AutoAnalyzeOnPushToTalk ? "enabled" : "disabled";

    public string LastTranscriptSummary => _companionRuntime.LastTranscriptSummary;

    public string LastPointHintSummary => _companionRuntime.LastPointHintSummary;

    public string ConversationSummary => $"{_companionRuntime.ConversationTurnCount} turn(s)";

    public string SelectedModel
    {
        get => _companionRuntime.SelectedModel;
        set
        {
            if (_companionRuntime.SelectedModel == value)
            {
                return;
            }

            _companionRuntime.SetSelectedModel(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedModelSummary));
        }
    }

    public string SelectedModelSummary => _companionRuntime.SelectedModelSummary;

    public string AutoCopyResponseState => _companionRuntime.AutoCopyResponseEnabled ? "enabled" : "disabled";

    public string ElementQuery
    {
        get => _companionRuntime.ElementQuery;
        set
        {
            if (_companionRuntime.ElementQuery == value)
            {
                return;
            }

            _companionRuntime.SetElementQuery(value);
            OnPropertyChanged();
        }
    }

    public string TranscriptionMode
    {
        get => _companionRuntime.TranscriptionMode;
        set
        {
            if (_companionRuntime.TranscriptionMode == value)
            {
                return;
            }

            _companionRuntime.SetTranscriptionMode(value);
            OnPropertyChanged();
        }
    }

    public string SpeechCulture
    {
        get => _companionRuntime.SpeechCulture;
        set
        {
            if (_companionRuntime.SpeechCulture == value)
            {
                return;
            }

            _companionRuntime.SetSpeechCulture(value);
            OnPropertyChanged();
        }
    }

    private void StartRuntime()
    {
        _companionRuntime.Start();
        Refresh();
    }

    private void ToggleTutorMode()
    {
        _companionRuntime.ToggleTutorMode();
        Refresh();
    }

    private void ToggleAutoAnalyzeOnPushToTalk()
    {
        _companionRuntime.ToggleAutoAnalyzeOnPushToTalk();
        Refresh();
    }

    private void SimulateHotkeyPress()
    {
        _companionRuntime.SimulatePushToTalk();
        Refresh();
    }

    private void ToggleOverlay()
    {
        _companionRuntime.ToggleOverlay();
        Refresh();
    }

    private void CaptureForegroundWindow()
    {
        _companionRuntime.CaptureForegroundWindow();
        Refresh();
    }

    private void AnalyzeForegroundWindow()
    {
        _ = AnalyzeForegroundWindowAsync();
    }

    private async Task AnalyzeForegroundWindowAsync()
    {
        await _companionRuntime.AnalyzeForegroundWindowAsync();
        Refresh();
    }

    private void CheckWorkerDiagnostics()
    {
        _ = CheckWorkerDiagnosticsAsync();
    }

    private async Task CheckWorkerDiagnosticsAsync()
    {
        await _companionRuntime.CheckWorkerDiagnosticsAsync();
        Refresh();
    }

    private void GenerateSpeechSample()
    {
        _ = GenerateSpeechSampleAsync();
    }

    private async Task GenerateSpeechSampleAsync()
    {
        await _companionRuntime.GenerateSpeechSampleAsync();
        Refresh();
    }

    private void ToggleAutoCopyResponse()
    {
        _companionRuntime.ToggleAutoCopyResponse();
        Refresh();
    }

    private void CheckForUpdates()
    {
        _ = CheckForUpdatesAsync();
    }

    private async Task CheckForUpdatesAsync()
    {
        await _companionRuntime.CheckForUpdatesAsync();
        Refresh();
    }

    private void AnalyzeSelectedRegion()
    {
        _ = AnalyzeSelectedRegionAsync();
    }

    private async Task AnalyzeSelectedRegionAsync()
    {
        await _companionRuntime.AnalyzeSelectedRegionAsync();
        Refresh();
    }

    private void LocateElement()
    {
        _ = LocateElementAsync();
    }

    private async Task LocateElementAsync()
    {
        await _companionRuntime.LocateElementInForegroundAsync();
        Refresh();
    }

    private void OpenSettings()
    {
        var settingsWindow = new SettingsWindow
        {
            Owner = System.Windows.Application.Current.MainWindow,
            DataContext = this
        };
        settingsWindow.ShowDialog();
        Refresh();
    }

    private void OnRuntimeStateChanged(object? sender, EventArgs e)
    {
        Refresh();
    }

    private void Refresh()
    {
        SessionEvents.Clear();
        foreach (var sessionEvent in _companionRuntime.SessionEvents)
        {
            SessionEvents.Add(sessionEvent);
        }

        OnPropertyChanged(nameof(StatusBadgeText));
        OnPropertyChanged(nameof(StreamingResponseSummary));
        OnPropertyChanged(nameof(RuntimeSummary));
        OnPropertyChanged(nameof(OnboardingSummary));
        OnPropertyChanged(nameof(ReadinessSummary));
        OnPropertyChanged(nameof(LiveAudioLevelPercent));
        OnPropertyChanged(nameof(CurrentInputDraft));
        OnPropertyChanged(nameof(GettingStartedSummary));
        OnPropertyChanged(nameof(NextStepSummary));
        OnPropertyChanged(nameof(RuntimeReadinessSummary));
        OnPropertyChanged(nameof(LastActionSummary));
        OnPropertyChanged(nameof(CurrentVoiceState));
        OnPropertyChanged(nameof(TutorModeState));
        OnPropertyChanged(nameof(WorkerContractState));
        OnPropertyChanged(nameof(PortingNotes));
        OnPropertyChanged(nameof(AssumptionsSummary));
        OnPropertyChanged(nameof(OverlayState));
        OnPropertyChanged(nameof(LastCaptureSummary));
        OnPropertyChanged(nameof(HotkeySummary));
        OnPropertyChanged(nameof(WorkerBaseUrl));
        OnPropertyChanged(nameof(AnalysisPrompt));
        OnPropertyChanged(nameof(LastAnalysisSummary));
        OnPropertyChanged(nameof(LastUpdateSummary));
        OnPropertyChanged(nameof(LastWorkerDiagnosticsSummary));
        OnPropertyChanged(nameof(LastTtsSummary));
        OnPropertyChanged(nameof(LastRecordingSummary));
        OnPropertyChanged(nameof(PlaybackSummary));
        OnPropertyChanged(nameof(AutoAnalyzeState));
        OnPropertyChanged(nameof(LastTranscriptSummary));
        OnPropertyChanged(nameof(LastPointHintSummary));
        OnPropertyChanged(nameof(ConversationSummary));
        OnPropertyChanged(nameof(SelectedModel));
        OnPropertyChanged(nameof(SelectedModelSummary));
        OnPropertyChanged(nameof(AutoCopyResponseState));
        OnPropertyChanged(nameof(ElementQuery));
        OnPropertyChanged(nameof(TranscriptionMode));
        OnPropertyChanged(nameof(SpeechCulture));
    }
}
