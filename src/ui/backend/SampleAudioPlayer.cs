using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using NAudio.Wave;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;

internal sealed class SampleAudioPlayer
{
    private readonly object playbackLock = new();
    private WindowsPlayback? windowsPlayback;
    private Process? macPlayback;

    public Task Play(FileIdentifier sample, int volumePercent)
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS())
        {
            throw new PlatformNotSupportedException("Sample playback is currently supported on Windows and macOS.");
        }

        if (!File.Exists(sample.FullPath))
        {
            throw new FileNotFoundException("The selected sample could not be found.", sample.FullPath);
        }

        Stop();

        var volume = Math.Clamp(volumePercent, 0, 100) / 100f;
        return OperatingSystem.IsWindows() ? PlayOnWindows(sample, volume) : PlayOnMac(sample, volume);
    }

    [SupportedOSPlatform("windows")]
    private Task PlayOnWindows(FileIdentifier sample, float volume)
    {
        AudioFileReader? source = null;
        WasapiPlayer? output = null;
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var errorMessage = $"Windows could not play the sample '{sample.FileName}'.";
        try
        {
            source = new AudioFileReader(sample.FullPath) { Volume = volume };
            output = new WasapiPlayerBuilder().Build();
            output.PlaybackStopped += (_, args) =>
            {
                if (args.Exception is { } error)
                {
                    stopped.TrySetException(new InvalidOperationException(errorMessage, error));
                }
                else
                {
                    stopped.TrySetResult();
                }
            };
            output.Init(source);
            output.Play();
        }
        catch (Exception exception)
        {
            try
            {
                output?.Dispose();
            }
            finally
            {
                source?.Dispose();
            }

            throw new InvalidOperationException(errorMessage, exception);
        }

        var playback = new WindowsPlayback(output, source, stopped);
        lock (playbackLock)
        {
            windowsPlayback = playback;
        }

        return WaitForWindowsPlaybackAsync(playback);
    }

    [SupportedOSPlatform("windows")]
    private async Task WaitForWindowsPlaybackAsync(WindowsPlayback playback)
    {
        try
        {
            await playback.Stopped.Task.ConfigureAwait(false);
        }
        finally
        {
            lock (playbackLock)
            {
                if (ReferenceEquals(windowsPlayback, playback))
                {
                    StopWindowsPlayback(playback);
                }
            }
        }
    }

    public void Stop()
    {
        if (OperatingSystem.IsWindows())
        {
            lock (playbackLock)
            {
                if (windowsPlayback is { } playback)
                {
                    StopWindowsPlayback(playback);
                }
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            StopOnMac();
        }
    }

    // Dispose the output before releasing the file so that deleting a duplicate can proceed immediately.
    [SupportedOSPlatform("windows")]
    private void StopWindowsPlayback(WindowsPlayback playback)
    {
        windowsPlayback = null;
        playback.Stopped.TrySetResult();
        playback.Dispose();
    }

    [SupportedOSPlatform("windows")]
    private sealed record WindowsPlayback(WasapiPlayer Output, AudioFileReader Source, TaskCompletionSource Stopped)
        : IDisposable
    {
        public void Dispose()
        {
            try
            {
                Output.Dispose();
            }
            finally
            {
                Source.Dispose();
            }
        }
    }

    private Task PlayOnMac(FileIdentifier sample, float volume)
    {
        var startInfo = new ProcessStartInfo("/usr/bin/afplay") { UseShellExecute = false };
        startInfo.ArgumentList.Add("-v");
        startInfo.ArgumentList.Add(volume.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add(sample.FullPath);

        Process process;
        try
        {
            process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("macOS could not start sample playback.");
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException("macOS could not start sample playback.", exception);
        }

        lock (playbackLock)
        {
            macPlayback = process;
        }

        return WaitForMacPlaybackAsync(process, sample.FileName);
    }

    private async Task WaitForMacPlaybackAsync(Process process, string fileName)
    {
        using (process)
        {
            try
            {
                await process.WaitForExitAsync().ConfigureAwait(false);
                lock (playbackLock)
                {
                    if (ReferenceEquals(macPlayback, process) && process.ExitCode != 0)
                    {
                        throw new InvalidOperationException($"macOS could not play the sample '{fileName}'.");
                    }
                }
            }
            finally
            {
                lock (playbackLock)
                {
                    if (ReferenceEquals(macPlayback, process))
                    {
                        macPlayback = null;
                    }
                }
            }
        }
    }

    private void StopOnMac()
    {
        lock (playbackLock)
        {
            if (macPlayback is not { } process)
            {
                return;
            }

            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch (Win32Exception) when (process.HasExited)
            {
                // Playback finished between checking and stopping the process.
            }
            catch (Win32Exception exception)
            {
                throw new InvalidOperationException("macOS could not stop sample playback.", exception);
            }

            macPlayback = null;
        }
    }
}
