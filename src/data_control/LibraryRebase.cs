namespace _3SK.DATA_CONTROL;

// Ein Sample-Ordner wurde verschoben oder umbenannt: Die 3SK-Datei des alten Ordners wird auf den
// neuen Ordner umgeschrieben, damit die Analyseergebnisse erhalten bleiben.
internal static class LibraryRebase
{
    // Lädt die alte Bibliothek, schreibt ihre Pfade um, speichert sie als 3SK-Datei des neuen Ordners
    // und löscht die alte Datei. Gibt die umgezogene Bibliothek zurück.
    public static PersistentData Move(string dataFolder, FolderPath oldSampleRoot, FolderPath newSampleRoot,
                                      string analysisVersion)
    {
        var oldFile = PersistentData.FileFor(dataFolder, oldSampleRoot);
        var library = PersistentData.LoadOrCreate(oldFile);
        library.DiscardResultsIfAnalysisChanged(analysisVersion);

        // Pfade der Samples vom alten auf den neuen Ordner umschreiben. Verglichen wird mit angehängtem Trennzeichen,
        // damit z. B. "D:\Samples2\Kick.wav" nicht als Datei in "D:\Samples" erkannt wird.
        var oldPrefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(oldSampleRoot.Path));
        var newPrefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(newSampleRoot.Path));
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        library.Samples = library.Samples.ToDictionary(
            sample => sample.Key.StartsWith(oldPrefix + Path.DirectorySeparatorChar, comparison)
                ? newPrefix + sample.Key[oldPrefix.Length..]
                : sample.Key,
            sample => sample.Value);

        // Hat der neue Ordner schon eine 3SK-Datei, bleiben deren Analyseergebnisse zusätzlich erhalten
        var newFile = PersistentData.FileFor(dataFolder, newSampleRoot);
        var existingLibrary = PersistentData.LoadOrCreate(newFile);
        existingLibrary.DiscardResultsIfAnalysisChanged(analysisVersion);
        foreach (var (hash, result) in existingLibrary.AnalysisResults)
        {
            library.AnalysisResults.TryAdd(hash, result);
        }

        library.SampleRoot = newSampleRoot;
        library.File3SK = newFile;
        library.Save();
        File.Delete(oldFile);
        Console.WriteLine($"3SK-Datei von {oldSampleRoot} auf {newSampleRoot} übertragen");
        return library;
    }
}
