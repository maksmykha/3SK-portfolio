using System.Text.Json;
using _3SK.UI;

namespace _3SK.DATA_CONTROL;

/// <summary>
/// Alles, was zwischen zwei Sitzungen erhalten bleibt. Wird als 3SK-Datei (JSON) gespeichert.
/// </summary>
public class PersistentData
{
    private static readonly string File3SK = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "3SK", "data.3sk");

    private static readonly JsonSerializerOptions JsonOptions = new() { IncludeFields = true };

    public FolderPath? SampleRoot { get; set; }

    public UIState? UIState { get; set; }



    /// <summary>Bekannte Sample-Dateien. Schlüssel: absoluter Pfad.</summary>
    public Dictionary<string, SampleRecord> Samples { get; set; } = new();

    // TODO: Analyseergebnisse pro Sample (ausgefüllte FeatureTemplates), sobald die Analyse das Template festlegt

    public static PersistentData LoadOrCreate()
    {
        if (!File.Exists(File3SK))
        {
            return new PersistentData();
        }

        try
        {
            using var stream = File.OpenRead(File3SK);
            return JsonSerializer.Deserialize<PersistentData>(stream, JsonOptions) ?? new PersistentData();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"3SK-Datei konnte nicht gelesen werden, starte ohne gespeicherte Daten: {e.Message}");
            return new PersistentData();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File3SK)!);
            using var stream = File.Create(File3SK);
            JsonSerializer.Serialize(stream, this, JsonOptions);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"3SK-Datei konnte nicht gespeichert werden: {e.Message}");
        }
    }
}

/// <summary>
/// Stand einer Sample-Datei beim letzten Scan. Ändern sich Größe oder Änderungsdatum,
/// muss die Datei neu analysiert werden.
/// </summary>
public class SampleRecord
{
    public long Length { get; set; }

    public DateTime LastWriteTimeUtc { get; set; }

    public string? ContentHash { get; set; }

    // TODO: Inhalts-Hash für die Duplikaterkennung (Feature 3)
}
