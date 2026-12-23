using _3SK.ANALYSIS;

namespace _3SK.DATA_CONTROL;

// Erkennt MP3s, die länger als Mp3AudioReader.MaxDuration sind (meist ganze Songs statt Samples). Sie kommen
// nicht in die Bibliothek, sonst würde jede einzeln gehasht und dekodiert. Die Länge zu lesen kostet bei
// hunderten Songs gut 10 Sekunden, deshalb merkt sich die 3SK-Datei die zu langen (PersistentData.LongMp3s) und
// die Bibliothek die Länge der übrigen; geprüft wird nur, was neu oder geändert ist.
internal static class LongMp3Filter
{
    // changed: Die 3SK-Datei hat einen neuen Eintrag und sollte gespeichert werden
    public static bool IsTooLong(PersistentData library, FileInfo file, out bool changed)
    {
        changed = false;
        if (library.Samples.TryGetValue(file.FullName, out var sample) && Matches(sample, file)
            && sample.DurationSeconds is { } seconds)
        {
            return seconds > Mp3AudioReader.MaxDuration.TotalSeconds;
        }

        // Mit gespeicherter Länge gegen die aktuelle Grenze prüfen, damit eine geänderte Grenze greift.
        // Ältere Einträge ohne Länge werden neu gelesen.
        if (library.LongMp3s.TryGetValue(file.FullName, out var known) && Matches(known, file)
            && known.DurationSeconds is { } knownSeconds)
        {
            var stillTooLong = knownSeconds > Mp3AudioReader.MaxDuration.TotalSeconds;
            if (!stillTooLong)
            {
                library.LongMp3s.Remove(file.FullName);
                changed = true;
            }

            return stillTooLong;
        }

        TimeSpan duration;
        try
        {
            duration = Mp3AudioReader.ReadDuration(file.FullName);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Unlesbare Dateien bleiben drin und schlagen wie kaputte WAVs bei der Analyse fehl
            return false;
        }

        var tooLong = duration > Mp3AudioReader.MaxDuration;
        if (tooLong)
        {
            library.LongMp3s[file.FullName] = new SampleRecord
            {
                Length = file.Length,
                LastWriteTimeUtc = file.LastWriteTimeUtc,
                DurationSeconds = duration.TotalSeconds
            };
            changed = true;
        }
        else if (library.LongMp3s.Remove(file.FullName))
        {
            changed = true;
        }

        return tooLong;
    }

    private static bool Matches(SampleRecord record, FileInfo file) =>
        record.Length == file.Length && record.LastWriteTimeUtc == file.LastWriteTimeUtc;
}
