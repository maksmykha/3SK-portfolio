using NAudio.Wave;
using System;
using System.Runtime.Versioning;

namespace audioDWTvisualisation.Audio;

internal sealed class WavPlaybackService : IDisposable
{
    private AudioFileReader? _audioFile;
    private WasapiPlayer? _player;
    private string? _currentPath;

    public string? Toggle(string path)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("WAV playback is currently available only on Windows.");

        if (string.Equals(_currentPath, path, StringComparison.OrdinalIgnoreCase)
            && _player?.PlaybackState == PlaybackState.Playing)
        {
            Stop();
            return null;
        }

        Stop();
        return StartWindowsPlayback(path);
    }

    public void Stop()
    {
        if (OperatingSystem.IsWindows())
        {
            _player?.Dispose();
            _player = null;
        }

        _audioFile?.Dispose();
        _audioFile = null;
        _currentPath = null;
    }

    public void Dispose() => Stop();

    [SupportedOSPlatform("windows")]
    private string StartWindowsPlayback(string path)
    {
        _audioFile = new AudioFileReader(path);
        _player = new WasapiPlayerBuilder().Build();
        _player.Init(_audioFile);
        _player.Play();
        _currentPath = path;
        return path;
    }
}