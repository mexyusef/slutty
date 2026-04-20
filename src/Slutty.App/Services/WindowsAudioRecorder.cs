using System;
using System.IO;
using NAudio.Wave;
using Slutty.App.Models;

namespace Slutty.App.Services;

public sealed class WindowsAudioRecorder : IAudioRecorder
{
    public event Action<float>? AudioLevelChanged;

    private WaveInEvent? _waveIn;
    private WaveFileWriter? _waveWriter;
    private string? _currentFilePath;
    private DateTimeOffset _recordingStartedAt;

    public bool IsRecording { get; private set; }

    public void StartRecording()
    {
        if (IsRecording)
        {
            return;
        }

        _currentFilePath = Path.Combine(Path.GetTempPath(), $"slutty-recording-{DateTime.UtcNow:yyyyMMddHHmmssfff}.wav");
        _recordingStartedAt = DateTimeOffset.UtcNow;

        _waveIn = new WaveInEvent
        {
            WaveFormat = new WaveFormat(16000, 1),
            BufferMilliseconds = 100
        };
        _waveWriter = new WaveFileWriter(_currentFilePath, _waveIn.WaveFormat);
        _waveIn.DataAvailable += OnDataAvailable;
        _waveIn.RecordingStopped += OnRecordingStopped;
        _waveIn.StartRecording();
        IsRecording = true;
    }

    public AudioRecordingResult StopRecording()
    {
        if (!IsRecording || _waveIn is null || _currentFilePath is null)
        {
            throw new InvalidOperationException("Audio recording is not active.");
        }

        _waveIn.StopRecording();
        IsRecording = false;

        var duration = DateTimeOffset.UtcNow - _recordingStartedAt;
        return new AudioRecordingResult
        {
            FilePath = _currentFilePath,
            Duration = duration
        };
    }

    public void Dispose()
    {
        DisposeRecorderObjects();
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        _waveWriter?.Write(e.Buffer, 0, e.BytesRecorded);
        _waveWriter?.Flush();
        AudioLevelChanged?.Invoke(CalculateLevel(e.Buffer, e.BytesRecorded));
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        DisposeRecorderObjects();
    }

    private void DisposeRecorderObjects()
    {
        if (_waveIn is not null)
        {
            _waveIn.DataAvailable -= OnDataAvailable;
            _waveIn.RecordingStopped -= OnRecordingStopped;
            _waveIn.Dispose();
            _waveIn = null;
        }

        _waveWriter?.Dispose();
        _waveWriter = null;
    }

    private static float CalculateLevel(byte[] buffer, int bytesRecorded)
    {
        if (bytesRecorded <= 0)
        {
            return 0f;
        }

        double sumSquares = 0;
        var sampleCount = bytesRecorded / 2;
        for (var i = 0; i < bytesRecorded - 1; i += 2)
        {
            var sample = BitConverter.ToInt16(buffer, i) / 32768f;
            sumSquares += sample * sample;
        }

        var rms = Math.Sqrt(sumSquares / Math.Max(1, sampleCount));
        return (float)Math.Clamp(rms * 6.5, 0, 1);
    }
}
