namespace Slutty.App.Services;

public interface IAudioPlaybackService : IDisposable
{
    bool IsPlaying { get; }

    void PlayFile(string filePath);

    void Stop();
}
