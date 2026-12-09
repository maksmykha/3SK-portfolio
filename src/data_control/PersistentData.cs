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

    // Mit welcher Analyse-Version die Ergebnisse in dieser Datei berechnet wurden
    public string? AnalysisVersion { get; set; }

    // Bekannte Sample-Dateien. Schlüssel: absoluter Pfad.
    public Dictionary<string, SampleRecord> Samples { get; set; } = new();

    // Analyseergebnisse. Schlüssel: Inhalts-Hash der Datei, damit Duplikate sich ein Ergebnis teilen.
    // Wert: Feature-Name → Werte (entspricht dem Result des FeatureTemplates der Analyse).
    public Dictionary<string, Dictionary<string, double[]>> AnalysisResults { get; set; } = new();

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
        AnalysisVersion = currentAnalysisVersion;
        return discarded;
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

    // Länge in Sekunden aus dem WAV-Header, für den Längenfilter der Map. null: noch nicht gemessen
    // oder kein lesbarer WAV-Header (solche Dateien lassen sich auch nicht analysieren)
    public double? DurationSeconds { get; set; }
}
