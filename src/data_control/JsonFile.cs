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
            return new T();
        }
    }

    public static void Save<T>(string file, T data)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            using var stream = File.Create(file);
            JsonSerializer.Serialize(stream, data, Options);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Datei konnte nicht gespeichert werden: {file} ({e.Message})");
        }
    }
}
