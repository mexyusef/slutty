using NAudio.Wave;

namespace Slutty.App.Services;

public sealed class WindowsAudioPlaybackService : IAudioPlaybackService
{
    private WaveOutEvent? _waveOut;
    private AudioFileReader? _audioFileReader;

    public bool IsPlaying => _waveOut?.PlaybackState == PlaybackState.Playing;

    public void PlayFile(string filePath)
    {
        Stop();

        _audioFileReader = new AudioFileReader(filePath);
        _waveOut = new WaveOutEvent();
        _waveOut.Init(_audioFileReader);
        _waveOut.PlaybackStopped += OnPlaybackStopped;
        _waveOut.Play();
    }

    public void Stop()
    {
        if (_waveOut is not null)
        {
            _waveOut.PlaybackStopped -= OnPlaybackStopped;
            _waveOut.Stop();
            _waveOut.Dispose();
            _waveOut = null;
        }

        _audioFileReader?.Dispose();
        _audioFileReader = null;
    }

    public void Dispose()
    {
        Stop();
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        Stop();
    }
}
