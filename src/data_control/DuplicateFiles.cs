namespace _3SK.DATA_CONTROL;

// Duplikaterkennung (Feature 3): Samples mit demselben Inhalts-Hash sind inhaltlich identisch, egal wie sie heißen.
internal static class DuplicateFiles
{
    // Nur Gruppen mit mindestens zwei Dateien, sortiert für eine stabile Anzeige.
    public static List<IReadOnlyList<FileIdentifier>> FindGroups(IReadOnlyDictionary<string, SampleRecord> samples) =>
        samples
            .Where(sample => sample.Value.ContentHash is not null)
            .GroupBy(sample => sample.Value.ContentHash)
            .Where(group => group.Count() > 1)
            .Select(group => (IReadOnlyList<FileIdentifier>)group
                .Select(sample => new FileIdentifier { FullPath = sample.Key })
                .Order()
                .ToList())
            .OrderBy(group => group[0])
            .ToList();

    // Löscht eine doppelte Datei endgültig von der Festplatte. Gibt bei Erfolg null zurück, sonst den Grund.
    // Gelöscht wird nur eine bekannte Datei aus dem Sample-Ordner, und nur wenn eine andere Kopie mit demselben
    // Inhalt noch auf der Festplatte liegt. So kann über diese Nachricht nie das letzte Exemplar eines Samples
    // oder eine beliebige andere Datei verloren gehen. Austragen aus samples muss der Aufrufer.
    public static string? TryDelete(IReadOnlyDictionary<string, SampleRecord> samples, string fullPath)
    {
        if (!samples.TryGetValue(fullPath, out var sample) || sample.ContentHash is not { } hash)
        {
            return $"Unbekanntes Sample, nicht gelöscht: {fullPath}";
        }

        var otherCopyExists = samples.Any(other =>
            other.Key != fullPath && other.Value.ContentHash == hash && File.Exists(other.Key));
        if (!otherCopyExists)
        {
            return $"Keine weitere Kopie vorhanden, nicht gelöscht: {fullPath}";
        }

        try
        {
            File.Delete(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"Datei konnte nicht gelöscht werden: {fullPath} ({exception.Message})";
        }

        return null;
    }
}
