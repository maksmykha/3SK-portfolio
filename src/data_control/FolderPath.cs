using System.Text.Json.Serialization;

namespace _3SK.DATA_CONTROL;

public class FolderPath
{
    public string Path { get; init; } = "";

    // Wird bei jedem Zugriff neu geprüft und deshalb nicht in settings.json und den 3SK-Dateien gespeichert
    [JsonIgnore]
    public bool Exists => Directory.Exists(Path);

    public override string ToString() => Path;
}
