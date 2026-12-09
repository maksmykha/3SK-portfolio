using System.Security.Cryptography;
using _3SK.ANALYSIS;

namespace _3SK.DATA_CONTROL;

internal static class SampleFileScanner
{
    public static IEnumerable<string> EnumerateWavePaths(string root) =>
        Directory.EnumerateFiles(root, "*.wav", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MatchCasing = MatchCasing.CaseInsensitive
        });

    public static async Task<bool> FillMissingDetailsAsync(
        IReadOnlyList<(string Path, SampleRecord Sample)> files,
        Action<int>? reportProgress,
        CancellationToken cancellationToken)
    {
        var completed = 0;
        // Zählt nur Dateien, bei denen wirklich etwas Neues dazukam. Eine Datei, deren Hash oder Länge sich nicht
        // lesen lässt, landet bei jedem Rescan wieder hier; sie darf die Karte nicht alle 5 Minuten neu
        // berechnen lassen.
        var filled = 0;
        var reportEvery = Math.Max(1, files.Count / 100);
        // Jede Aufgabe bearbeitet ihren eigenen Eintrag. Der Aufrufer wartet, bevor er ihn weiterverwendet.
        await Parallel.ForEachAsync(files, cancellationToken, async (file, token) =>
        {
            var hadHash = file.Sample.ContentHash is not null;
            var hadDuration = file.Sample.DurationSeconds is not null;
            file.Sample.ContentHash ??= await TryComputeContentHashAsync(file.Path, token);
            file.Sample.DurationSeconds ??= TryReadDurationSeconds(file.Path);
            if ((!hadHash && file.Sample.ContentHash is not null)
                || (!hadDuration && file.Sample.DurationSeconds is not null))
            {
                Interlocked.Increment(ref filled);
            }

            var count = Interlocked.Increment(ref completed);
            if (count % reportEvery == 0)
            {
                reportProgress?.Invoke(count);
            }
        });

        return filled > 0;
    }

    // Liest nur den WAV-Header. Bei Dateien ohne gültigen Header (z. B. umbenannte MP3s) null.
    private static double? TryReadDurationSeconds(string path)
    {
        try
        {
            return WavFileReader.ReadDuration(path).TotalSeconds;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidDataException)
        {
            return null;
        }
    }

    // null, wenn die Datei gerade nicht lesbar ist. Der nächste Scan versucht es erneut.
    private static async Task<string?> TryComputeContentHashAsync(
        string path, CancellationToken cancellationToken)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var hash = await SHA256.HashDataAsync(stream, cancellationToken);
            return Convert.ToHexString(hash);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Datei konnte nicht gelesen werden: {path} ({exception.Message})");
            return null;
        }
    }
}
