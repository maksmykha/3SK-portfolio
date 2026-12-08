using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;

internal sealed class SampleAudioPlayer
{
    private const uint SoundFilename = 0x00020000;
    private const uint SoundNoDefault = 0x00000002;
    private readonly object playbackLock = new();
    private bool isPlaying;
    private Task? playbackTask;
    private Process? macPlayback;

    public Task Play(FileIdentifier sample)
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

        if (OperatingSystem.IsMacOS())
        {
            return PlayOnMac(sample);
        }

        var playbackStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var task = Task.Factory.StartNew(
            () =>
            {
                playbackStarted.SetResult(true);
                if (!PlaySound(sample.FullPath, IntPtr.Zero, SoundFilename | SoundNoDefault))
                {
                    throw new InvalidOperationException($"Windows could not play the sample '{sample.FileName}'.");
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        lock (playbackLock)
        {
            playbackTask = task;
            isPlaying = true;
        }

        playbackStarted.Task.GetAwaiter().GetResult();
        _ = task.ContinueWith(
            completedTask =>
            {
                lock (playbackLock)
                {
                    if (ReferenceEquals(playbackTask, completedTask))
                    {
                        playbackTask = null;
                        isPlaying = false;
                    }
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

        return task;
    }

    public void Stop()
    {
        if (OperatingSystem.IsMacOS())
        {
            StopOnMac();
            return;
        }

        Task? currentPlayback;
        lock (playbackLock)
        {
            if (!isPlaying)
            {
                return;
            }

            currentPlayback = playbackTask;
        }

        if (!PlaySound(null, IntPtr.Zero, 0))
        {
            if (currentPlayback?.IsCompleted == true)
            {
                return;
            }

            throw new InvalidOperationException("Windows could not stop sample playback.");
        }

        lock (playbackLock)
        {
            isPlaying = false;
            playbackTask = null;
        }
    }

    private Task PlayOnMac(FileIdentifier sample)
    {
        var startInfo = new ProcessStartInfo("/usr/bin/afplay") { UseShellExecute = false };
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

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string? sound, IntPtr module, uint flags);
}
