using Slutty.App.Models;

namespace Slutty.App.Services;

public interface IAudioRecorder : IDisposable
{
    event Action<float>? AudioLevelChanged;

    bool IsRecording { get; }

    void StartRecording();

    AudioRecordingResult StopRecording();
}
