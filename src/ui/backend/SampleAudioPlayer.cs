using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;

internal sealed class SampleAudioPlayer
{
    private readonly object playbackLock = new();
    private Playback? currentPlayback;

    public Task Play(FileIdentifier sample, int volumePercent)
    {
        var audioOutput = AudioOutput.Current
            ?? throw new PlatformNotSupportedException("Sample playback is currently supported on Windows, macOS and Linux.");

        if (!File.Exists(sample.FullPath))
        {
            throw new FileNotFoundException("The selected sample could not be found.", sample.FullPath);
        }

        var errorMessage = $"Could not play the sample '{sample.FileName}'.";
        lock (playbackLock)
        {
            StopCurrentPlayback();

            WaveStream? source = null;
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                source = audioOutput.OpenSample(sample.FullPath);
                var volume = new VolumeSampleProvider(source.ToSampleProvider())
                {
                    Volume = Math.Clamp(volumePercent, 0, 100) / 100f
                };
                var output = audioOutput.Start(new SampleToWaveProvider(volume), (_, args) =>
                {
                    if (args.Exception is { } error)
                    {
                        stopped.TrySetException(new InvalidOperationException(errorMessage, error));
                    }
                    else
                    {
                        stopped.TrySetResult();
                    }
                });

                var playback = new Playback(output, source, stopped);
                currentPlayback = playback;
                return WaitForPlaybackAsync(playback);
            }
            catch (Exception exception)
            {
                source?.Dispose();
                throw new InvalidOperationException(errorMessage, exception);
            }
        }
    }

    public void Stop()
    {
        lock (playbackLock)
        {
            StopCurrentPlayback();
        }
    }

    private async Task WaitForPlaybackAsync(Playback playback)
    {
        try
        {
            await playback.Stopped.Task.ConfigureAwait(false);
        }
        finally
        {
            lock (playbackLock)
            {
                if (ReferenceEquals(currentPlayback, playback))
                {
                    StopCurrentPlayback();
                }
            }
        }
    }

    private void StopCurrentPlayback()
    {
        if (currentPlayback is not { } playback)
        {
            return;
        }

        currentPlayback = null;
        try
        {
            // Der Player liest bis zum Schließen aus der Datei. Erst danach kann 3SK sie freigeben.
            try
            {
                playback.Output.Dispose();
            }
            finally
            {
                playback.Source.Dispose();
            }
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException("Could not stop sample playback.", exception);
        }
        finally
        {
            playback.Stopped.TrySetResult();
        }
    }

    private sealed record Playback(IWavePlayer Output, WaveStream Source, TaskCompletionSource Stopped);
}
