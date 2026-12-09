using _3SK.DATA_CONTROL;
using Avalonia.Threading;

namespace _3SK.UI;

internal sealed class SampleDetailsLoader(MainScreen view)
{
    private long currentGeneration;

    public void Load(FileIdentifier? sample)
    {
        var generation = ++currentGeneration;
        if (sample is not null)
        {
            _ = LoadMetadataAsync(sample.FullPath, generation);
            _ = LoadWaveformAsync(sample.FullPath, generation);
        }
    }

    private async Task LoadMetadataAsync(string path, long generation)
    {
        try
        {
            var metadata = await Task.Run(() =>
            {
                var file = new FileInfo(path);
                file.Refresh();
                return file.Exists ? new SampleMetadata(file.FullName, file.Length, file.LastWriteTimeUtc) : null;
            }).ConfigureAwait(false);

            PostIfCurrent(generation, () => view.SetSampleMetadata(metadata));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            PostIfCurrent(generation, () => view.SetSampleMetadata(null, exception.Message));
        }
    }

    private async Task LoadWaveformAsync(string path, long generation)
    {
        try
        {
            var waveform = await Task.Run(() => WaveformReader.Read(path)).ConfigureAwait(false);
            PostIfCurrent(generation, () => view.SetWaveform(waveform.Amplitudes, waveform.Duration));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException
            or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            PostIfCurrent(generation, () => view.SetWaveformError(exception.Message));
        }
    }

    private void PostIfCurrent(long generation, Action update) => Dispatcher.UIThread.Post(() =>
    {
        // Seit dem Start der Dateioperation kann der Nutzer ein anderes Sample gewählt haben.
        if (generation == currentGeneration)
        {
            update();
        }
    });
}
