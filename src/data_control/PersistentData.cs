using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace _3SK.DATA_CONTROL;

// Die 3SK-Datei eines Sample-Ordners: bekannte Samples und ihre Analyseergebnisse.
// Für jeden Sample-Ordner gibt es eine eigene 3SK-Datei in <Datenordner>/libraries.
// Der Dateiname wird aus dem Ordnerpfad berechnet, wählt man denselben Ordner wieder,
// wird also dieselbe Datei verwendet.
public class PersistentData
{
    // Datei, in die gespeichert wird. Wird selbst nicht mitgespeichert.
    // null = noch kein Sample-Ordner gewählt, dann speichert Save() nichts.
    [JsonIgnore]
    public string? File3SK { get; set; }

    public FolderPath? SampleRoot { get; set; }

    // MP3s, die beim Scan zu lang waren (LongMp3Filter), mit Größe, Änderungszeit und Länge.
    // Schlüssel: absoluter Pfad.
    public Dictionary<string, SampleRecord> LongMp3s { get; set; } = new();

    // Mit welcher Analyse-Version die Ergebnisse in dieser Datei berechnet wurden
    public string? AnalysisVersion { get; set; }

    // Bekannte Sample-Dateien. Schlüssel: absoluter Pfad.
    public Dictionary<string, SampleRecord> Samples { get; set; } = new();

    // Analyseergebnisse. Schlüssel: Inhalts-Hash der Datei, damit Duplikate sich ein Ergebnis teilen.
    // Wert: Feature-Name → Werte (entspricht dem Result des FeatureTemplates der Analyse).
    public Dictionary<string, Dictionary<string, double[]>> AnalysisResults { get; set; } = new();

    // Inhalts-Hashes, deren Analyse fehlgeschlagen ist (kaputte Dateien). Sie werden nicht bei jedem Öffnen neu
    // angefordert; eine geänderte Datei hat einen neuen Hash und wird wieder versucht. Gilt wie AnalysisResults
    // nur für eine Analyse-Version.
    public HashSet<string> FailedAnalyses { get; set; } = new();

    // Pfad der 3SK-Datei für einen Sample-Ordner, z. B. <Datenordner>/libraries/3F9A1B2C4D5E6F70.3sk
    // Der Pfad selbst taugt nicht als Dateiname (Sonderzeichen, Länge). Die ersten 16 Hex-Zeichen (64 Bit)
    // des Hashes sind kurz und eine Kollision bei der Handvoll Ordner eines Nutzers praktisch ausgeschlossen.
    public static string FileFor(string dataDirectory, FolderPath sampleRoot)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeFolderPath(sampleRoot.Path)));
        return Path.Combine(dataDirectory, "libraries", Convert.ToHexString(hash)[..16] + ".3sk");
    }

    // Damit "D:\Samples", "D:\Samples\" und "d:\samples" dieselbe 3SK-Datei ergeben
    // (Groß-/Kleinschreibung zählt nur unter Linux)
    public static string NormalizeFolderPath(string path)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        return OperatingSystem.IsLinux() ? fullPath : fullPath.ToUpperInvariant();
    }

    public static PersistentData LoadOrCreate(string file3SK)
    {
        var data = JsonFile.LoadOrCreate<PersistentData>(file3SK);
        data.File3SK = file3SK;
        return data;
    }

    // Wurden die Ergebnisse mit einer anderen Analyse-Version berechnet (z. B. weil sich das FeatureTemplate
    // geändert hat), passen sie nicht mehr zusammen und werden verworfen. Gibt zurück, ob verworfen wurde.
    public bool DiscardResultsIfAnalysisChanged(string currentAnalysisVersion)
    {
        if (AnalysisVersion == currentAnalysisVersion)
        {
            return false;
        }

        var discarded = AnalysisResults.Count > 0;
        if (discarded)
        {
            Console.WriteLine($"Analyse hat sich geändert ({AnalysisVersion} → {currentAnalysisVersion}), "
                              + $"{AnalysisResults.Count} alte Ergebnisse werden verworfen: {SampleRoot}");
        }

        AnalysisResults.Clear();
        FailedAnalyses.Clear();
        AnalysisVersion = currentAnalysisVersion;
        return discarded;
    }

    // Trägt eine beim Scan gefundene Datei ein. Gibt true zurück, wenn sie neu ist oder sich Größe oder
    // Änderungszeit geändert haben; dann ist record ein neuer Eintrag ohne Hash und Länge.
    public bool RecordFile(FileInfo file, out SampleRecord record)
    {
        if (Samples.TryGetValue(file.FullName, out var known)
            && known.Length == file.Length
            && known.LastWriteTimeUtc == file.LastWriteTimeUtc)
        {
            record = known;
            return false;
        }

        record = new SampleRecord { Length = file.Length, LastWriteTimeUtc = file.LastWriteTimeUtc };
        Samples[file.FullName] = record;
        return true;
    }

    // Entfernt Samples, deren Datei beim Scan nicht mehr gefunden wurde, und gibt ihre Pfade zurück
    public List<string> RemoveSamplesNotIn(IReadOnlySet<string> existingFiles)
    {
        var removed = Samples.Keys.Where(path => !existingFiles.Contains(path)).ToList();
        foreach (var path in removed)
        {
            Samples.Remove(path);
        }

        return removed;
    }

    // Entfernt Ergebnisse und Fehlschläge, zu denen es keine Datei mehr gibt. Gibt zurück, ob etwas entfernt wurde.
    public bool RemoveUnusedResults()
    {
        var usedHashes = Samples.Values.Select(sample => sample.ContentHash).ToHashSet();
        var unused = AnalysisResults.Keys.Where(hash => !usedHashes.Contains(hash)).ToList();
        foreach (var hash in unused)
        {
            AnalysisResults.Remove(hash);
        }

        var unusedFailures = FailedAnalyses.RemoveWhere(hash => !usedHashes.Contains(hash));
        return unused.Count > 0 || unusedFailures > 0;
    }

    public void Save()
    {
        if (File3SK is not null)
        {
            JsonFile.Save(File3SK, this);
        }
    }
}

// Stand einer Sample-Datei beim letzten Scan. Ändern sich Größe oder Änderungsdatum,
// muss die Datei neu analysiert werden.
public class SampleRecord
{
    public long Length { get; set; }

    public DateTime LastWriteTimeUtc { get; set; }

    // Inhalts-Hash für die Duplikaterkennung (Feature 3)
    public string? ContentHash { get; set; }

    // Länge in Sekunden aus dem WAV-Header bzw. den MP3-Frames, für den Längenfilter der Map. null: noch nicht
    // gemessen oder nicht lesbar (solche Dateien lassen sich auch nicht analysieren)
    public double? DurationSeconds { get; set; }
}
