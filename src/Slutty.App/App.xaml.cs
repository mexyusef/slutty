using Slutty.App.Services;
using Slutty.App.ViewModels;

namespace Slutty.App;

public partial class App : System.Windows.Application
{
    private CompanionRuntime? _companionRuntime;
    private TrayIconManager? _trayIconManager;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        var appSettingsStore = new JsonAppSettingsStore();
        var initialSettings = appSettingsStore.Load();
        var hotkeyMonitor = new WindowsGlobalHotkeyMonitor();
        var userIdleMonitor = new WindowsUserIdleMonitor();
        var audioRecorder = new WindowsAudioRecorder();
        var audioPlaybackService = new WindowsAudioPlaybackService();
        var screenCaptureService = new WindowsScreenCaptureService();
        var httpClient = new System.Net.Http.HttpClient();
        var aiTransport = new WorkerAiTransport(
            httpClient,
            "http://localhost:8787");
        var updateHttpClient = new System.Net.Http.HttpClient();
        var updateService = new GithubUpdateService(
            updateHttpClient,
            typeof(App).Assembly.GetName().Version ?? new Version(0, 1, 0));
        var audioTranscriptionService = new SelectableAudioTranscriptionService(
            new AssemblyAiStreamingTranscriptionService(httpClient, () => aiTransport.WorkerBaseUrl),
            new WindowsSpeechTranscriptionService(initialSettings.SpeechCulture),
            () => _companionRuntime?.TranscriptionMode ?? initialSettings.TranscriptionMode);
        var overlayWindowManager = new OverlayWindowManager();

        _companionRuntime = new CompanionRuntime(appSettingsStore, hotkeyMonitor, userIdleMonitor, audioRecorder, audioPlaybackService, audioTranscriptionService, screenCaptureService, aiTransport, overlayWindowManager, updateService);

        var mainWindow = new MainWindow
        {
            DataContext = new MainWindowViewModel(_companionRuntime)
        };

        MainWindow = mainWindow;
        mainWindow.Show();
        _trayIconManager = new TrayIconManager(mainWindow);
        _trayIconManager.ShowBalloon("slutty", "slutty is running in the tray. Close the window to hide it.");
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        _trayIconManager?.Dispose();
        _companionRuntime?.Dispose();
        base.OnExit(e);
    }
}
