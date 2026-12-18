namespace _3SK.DATA_CONTROL;

// Ein Sample-Ordner wurde verschoben oder umbenannt: Die 3SK-Datei des alten Ordners wird auf den
// neuen Ordner umgeschrieben, damit die Analyseergebnisse erhalten bleiben.
internal static class LibraryRebase
{
    // Lädt die alte Bibliothek und schreibt ihre Pfade auf den neuen Ordner um. Gespeichert wird noch nichts,
    // erst Complete ersetzt die alte 3SK-Datei.
    public static PersistentData LoadMoved(string dataFolder, FolderPath oldSampleRoot, FolderPath newSampleRoot,
                                           string analysisVersion)
    {
        var library = PersistentData.LoadOrCreate(PersistentData.FileFor(dataFolder, oldSampleRoot));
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
        return library;
    }

    // Ist der neue Ordner wirklich der verschobene? Dann liegt dort der Großteil der alten Samples unter
    // demselben relativen Pfad. Mehr als die Hälfte, damit ein falsch gewählter Ordner nicht wegen einzelner
    // gleich benannter Dateien (z. B. "kick.wav") die alte Bibliothek übernimmt. Einzelne seitdem gelöschte
    // Samples stören nicht. Eine leere Bibliothek passt immer, es geht nichts verloren.
    public static bool MatchesNewFolder(PersistentData movedLibrary)
    {
        if (movedLibrary.Samples.Count == 0)
        {
            return true;
        }

        var found = movedLibrary.Samples.Keys.Count(File.Exists);
        return found * 2 > movedLibrary.Samples.Count;
    }

    // Speichert die umgeschriebene Bibliothek als 3SK-Datei des neuen Ordners und löscht die alte Datei.
    public static void Complete(PersistentData movedLibrary, string dataFolder, FolderPath oldSampleRoot,
                                FolderPath newSampleRoot, string analysisVersion)
    {
        // Hat der neue Ordner schon eine 3SK-Datei, bleiben deren Analyseergebnisse zusätzlich erhalten
        var newFile = PersistentData.FileFor(dataFolder, newSampleRoot);
        var existingLibrary = PersistentData.LoadOrCreate(newFile);
        existingLibrary.DiscardResultsIfAnalysisChanged(analysisVersion);
        foreach (var (hash, result) in existingLibrary.AnalysisResults)
        {
            movedLibrary.AnalysisResults.TryAdd(hash, result);
        }

        movedLibrary.SampleRoot = newSampleRoot;
        movedLibrary.File3SK = newFile;
        movedLibrary.Save();
        File.Delete(PersistentData.FileFor(dataFolder, oldSampleRoot));
        Console.WriteLine($"3SK-Datei von {oldSampleRoot} auf {newSampleRoot} übertragen");
    }
}
