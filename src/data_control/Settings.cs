using System.Text.Json.Serialization;
using _3SK.UI;

namespace _3SK.DATA_CONTROL;

// Globale Einstellungen, unabhängig vom gewählten Sample-Ordner. Liegt als settings.json im Datenordner
// von 3SK (%APPDATA%/3SK). Beim Start weiß DataControl dadurch, welcher Ordner zuletzt offen war.
public class Settings
{
    // Datei, in die gespeichert wird. Wird selbst nicht mitgespeichert.
    [JsonIgnore]
    public string SettingsFile { get; set; } = "";

    public FolderPath? LastSampleRoot { get; set; }

    public UIState? UIState { get; set; }

    public static string FileIn(string dataDirectory) => Path.Combine(dataDirectory, "settings.json");

    public static Settings LoadOrCreate(string dataDirectory)
    {
        var settings = JsonFile.LoadOrCreate<Settings>(FileIn(dataDirectory));
        settings.SettingsFile = FileIn(dataDirectory);
        return settings;
    }

    public void Save() => JsonFile.Save(SettingsFile, this);
}
