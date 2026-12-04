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

    public Task Play(FileIdentifier sample)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Sample playback is currently supported on Windows only.");
        }

        if (!File.Exists(sample.FullPath))
        {
            throw new FileNotFoundException("The selected sample could not be found.", sample.FullPath);
        }

        Stop();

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

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string? sound, IntPtr module, uint flags);
}
