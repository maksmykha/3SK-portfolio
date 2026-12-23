using NAudio.Wave;

namespace _3SK.UI;

// Vorschau und Pattern liefern einen Audiostream. Nur das Öffnen der Datei und des Audiogeräts
// hängt von der Plattform ab.
internal abstract class AudioOutput
{
    internal static AudioOutput? Current { get; } = SelectPlatform();

    private static AudioOutput? SelectPlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsAudioOutput();
        }

        if (OperatingSystem.IsMacOSVersionAtLeast(10, 5))
        {
            return new MacAudioOutput();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxAudioOutput();
        }

        return null;
    }

    internal abstract WaveStream OpenSample(string path);

    protected abstract IWavePlayer CreatePlayer();

    internal IWavePlayer Start(IWaveProvider source, EventHandler<StoppedEventArgs>? onStopped = null)
    {
        var player = CreatePlayer();
        try
        {
            player.Init(source);
            if (onStopped is not null)
            {
                player.PlaybackStopped += onStopped;
            }

            player.Play();
            return player;
        }
        catch
        {
            player.Dispose();
            throw;
        }
    }
}
