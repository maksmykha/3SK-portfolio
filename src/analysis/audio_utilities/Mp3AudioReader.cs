using NLayer;

namespace _3SK.ANALYSIS;

// Liest eine MP3-Datei als Mono-Signal mit Werten zwischen -1 und 1, wie FileReader für WAV.
// Dekodiert mit NLayer: rein verwaltet, läuft deshalb auf Windows, macOS und Linux gleich.
public static class Mp3AudioReader
{
    // Längere MP3s nimmt DataControl gar nicht erst in die Bibliothek auf (meist ganze Songs statt Samples),
    // und gelesen wird höchstens so viel. Das Dekodieren kostet sonst bei langen Dateien viel Zeit.
    public static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(10);

    // Nach der Endung: entscheidet, welche Regeln für die Bibliothek gelten (Längengrenze, Dateityp-Filter)
    public static bool IsMp3(string path) =>
        string.Equals(Path.GetExtension(path), ".mp3", StringComparison.OrdinalIgnoreCase);

    // Nach dem Inhalt: entscheidet, mit welchem Decoder gelesen wird. Manche Kits enthalten MP3s, die in .wav
    // umbenannt wurden; als WAV gelesen scheitern sie. Deshalb bei anderen Endungen kurz in den Dateianfang
    // schauen: "ID3" (Tag vor den Audiodaten) oder ein MPEG-Frame-Kopf (die ersten 11 Bits gesetzt) heißt MP3.
    public static bool HasMp3Content(string path)
    {
        if (IsMp3(path))
        {
            return true;
        }

        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> head = stackalloc byte[3];
            if (stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) < head.Length)
            {
                return false;
            }

            return head.SequenceEqual("ID3"u8) || (head[0] == 0xFF && (head[1] & 0xE0) == 0xE0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Der WAV-Leser meldet den Fehler dann wie gewohnt
            return false;
        }
    }

    public static (double[] Samples, uint SampleRate) Read(string path, TimeSpan? maxDuration)
    {
        using var mpeg = Open(path);
        // Der Decoder mischt Stereo selbst zu Mono. Dadurch läuft die Synthese (der teuerste Schritt) nur
        // einmal statt einmal je Kanal, gut 30 % schneller als beide Kanäle zu dekodieren und danach zu mitteln.
        mpeg.StereoMode = StereoMode.DownmixToMono;

        var limit = maxDuration is { } requested && requested < MaxDuration ? requested : MaxDuration;
        var maxFrames = (int)(mpeg.SampleRate * limit.TotalSeconds);
        // Gleich in passender Größe anlegen statt eine Liste wachsen zu lassen; die Länge aus den Frame-Köpfen
        // kann etwas zu kurz sein, dann wird unten nachvergrößert
        var estimated = (int)Math.Min(maxFrames, mpeg.SampleRate * mpeg.Duration.TotalSeconds + mpeg.SampleRate);
        var samples = new double[Math.Max(estimated, 1)];
        var buffer = new float[8192];
        var count = 0;
        try
        {
            int read;
            while (count < maxFrames && (read = mpeg.ReadSamples(buffer, 0, Math.Min(buffer.Length, maxFrames - count))) > 0)
            {
                if (count + read > samples.Length)
                {
                    Array.Resize(ref samples, Math.Min(maxFrames, Math.Max(samples.Length * 2, count + read)));
                }

                for (var i = 0; i < read; i++)
                {
                    samples[count + i] = Math.Clamp(buffer[i], -1f, 1f);
                }

                count += read;
            }
        }
        catch (Exception exception) when (exception is not IOException)
        {
            throw new InvalidDataException($"Die MP3-Datei lässt sich nicht dekodieren: {path}", exception);
        }

        Array.Resize(ref samples, count);
        return (samples, (uint)mpeg.SampleRate);
    }

    // Länge der Datei aus den Frame-Köpfen, ohne zu dekodieren (etwa 1 ms je Datei). Für den Längenfilter
    // der Map und um zu lange MP3s beim Scan auszulassen (DataControl).
    public static TimeSpan ReadDuration(string path)
    {
        using var mpeg = Open(path);
        return mpeg.Duration;
    }

    // NLayer wirft bei kaputten oder umbenannten Dateien verschiedene Ausnahmen; hier wird daraus einheitlich
    // InvalidDataException, wie bei einer kaputten WAV-Datei. Auch für die Wellenform der UI (WaveformReader).
    internal static MpegFile Open(string path)
    {
        MpegFile? mpeg = null;
        try
        {
            mpeg = new MpegFile(path);
            if (mpeg.SampleRate <= 0 || mpeg.Channels <= 0)
            {
                throw new InvalidDataException($"Keine gültige MP3-Datei: {path}");
            }

            return mpeg;
        }
        catch (Exception exception) when (exception is not (IOException or UnauthorizedAccessException or InvalidDataException))
        {
            mpeg?.Dispose();
            throw new InvalidDataException($"Keine gültige MP3-Datei: {path}", exception);
        }
        catch
        {
            mpeg?.Dispose();
            throw;
        }
    }
}
