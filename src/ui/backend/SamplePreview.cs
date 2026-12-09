using _3SK.DATA_CONTROL;
using Avalonia.Threading;

namespace _3SK.UI;

internal sealed class SamplePreview
{
    private readonly SampleAudioPlayer audioPlayer = new();
    private long playbackGeneration;

    public event Action<FileIdentifier?, string?>? PlaybackChanged;

    public void Play(FileIdentifier sample, int volumePercent)
    {
        try
        {
            var playbackTask = audioPlayer.Play(sample, volumePercent);
            var generation = ++playbackGeneration;
            PlaybackChanged?.Invoke(sample, null);
            _ = ResetPlaybackStateWhenComplete(playbackTask, generation);
        }
        catch (Exception exception) when (
            exception is PlatformNotSupportedException
            or FileNotFoundException
            or InvalidOperationException)
        {
            ShowPlaybackStopped(exception.Message);
        }
    }

    public void Stop()
    {
        playbackGeneration++;
        try
        {
            audioPlayer.Stop();
        }
        catch (InvalidOperationException exception)
        {
            ShowPlaybackStopped(exception.Message);
            return;
        }

        ShowPlaybackStopped();
    }

    private void ShowPlaybackStopped(string? errorMessage = null)
    {
        PlaybackChanged?.Invoke(null, errorMessage);
    }

    private async Task ResetPlaybackStateWhenComplete(Task playbackTask, long generation)
    {
        string? errorMessage = null;
        try
        {
            await playbackTask.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException)
        {
            errorMessage = exception.Message;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (generation == playbackGeneration)
            {
                ShowPlaybackStopped(errorMessage);
            }
        });
    }
}
