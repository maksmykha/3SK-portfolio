using System.Text.Json;

namespace _3SK.DATA_CONTROL;

// Liest und schreibt die Dateien von DataControl (settings.json und 3SK-Dateien) als JSON.
internal static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };

    // Gibt bei fehlender oder kaputter Datei ein neues, leeres Objekt zurück
    public static T LoadOrCreate<T>(string file) where T : new()
    {
        if (!File.Exists(file))
        {
            return new T();
        }

        try
        {
            using var stream = File.OpenRead(file);
            return JsonSerializer.Deserialize<T>(stream, Options) ?? new T();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Datei konnte nicht gelesen werden, starte ohne gespeicherte Daten: {file} ({e.Message})");
            BackUpUnreadableFile(file);
            return new T();
        }
    }

    public static void Save<T>(string file, T data)
    {
        // Erst in eine temporäre Datei schreiben und sie danach an die richtige Stelle verschieben.
        // Stürzt das Programm beim Schreiben ab, bleibt so die alte Datei erhalten statt einer halben.
        var temporaryFile = file + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            using (var stream = File.Create(temporaryFile))
            {
                JsonSerializer.Serialize(stream, data, Options);
            }

            File.Move(temporaryFile, file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Datei konnte nicht gespeichert werden: {file} ({e.Message})");
        }
    }

    // Sichert eine nicht lesbare Datei, bevor sie beim nächsten Speichern überschrieben wird,
    // z. B. als settings.json.defekt-20261204-153012. So lassen sich die Daten notfalls noch retten.
    private static void BackUpUnreadableFile(string file)
    {
        var backupFile = $"{file}.defekt-{DateTime.Now:yyyyMMdd-HHmmss}";
        try
        {
            File.Copy(file, backupFile, overwrite: false);
            Console.WriteLine($"Nicht lesbare Datei gesichert als: {backupFile}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Nicht lesbare Datei konnte nicht gesichert werden: {file} ({e.Message})");
        }
    }
}
