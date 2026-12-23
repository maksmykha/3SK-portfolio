using _3SK.DATA_CONTROL;
using _3SK.UI;

namespace _3SK.CONTRACTS;

// Antwort auf RequestSampleRoot. Ohne zuletzt gewählten Ordner ist der Pfad leer.
public sealed record SendSampleRoot(FolderPath SampleRootPath) : IDataControl2UI;

// Antwort auf RequestUIState. Beim ersten Start enthält sie die Standardwerte.
public sealed record SendUIState(UIState UIState) : IDataControl2UI;

// CanRebase erlaubt der UI, für die vorhandene Bibliothek einen neuen Speicherort der Samples abzufragen.
public sealed record SampleRootNotFound(FolderPath SampleRoot, bool CanRebase) : IDataControl2UI;

// Der Zielordner ließ sich der vorhandenen Bibliothek nicht zuordnen. Die UI kann ihn
// mit UpdateSampleRoot als eigene Bibliothek öffnen.
public sealed record RebaseFolderMismatch(FolderPath OldSampleRoot, FolderPath NewSampleRoot) : IDataControl2UI;

// Kartenkoordinaten und nach Merkmalsabstand sortierte Nachbarn gehören zum selben Berechnungsstand.
// Der Abstand für die Nachbarliste stammt aus den gewichteten Merkmalen, nicht aus den Kartenkoordinaten.
public sealed record UpdatePlotVariables(Dictionary<FileIdentifier, (double x, double y)> ScatterPlotData, 
                                         Dictionary<FileIdentifier, (FileIdentifier, double)[]> SortedDistancesPerSample) : IDataControl2UI;

public enum LoadingPhase
{
    Scanning,   // Dateien im Ordner suchen, Completed = bisher gefundene Dateien
    Hashing,
    Analysing,
    Plotting,
    Finished,
}

// Completed und Total gelten für die aktuelle Phase. Total = 0 signalisiert eine unbekannte Gesamtzahl.
// Finished gibt die UI auch bei einem fehlenden Sample-Ordner wieder frei.
public sealed record SendLoadingProgress(LoadingPhase Phase, int Completed, int Total) : IDataControl2UI;

// Ob die Bibliothek WAVs und MP3s zugleich enthält; nur dann ist der Dateityp-Filter der Karte sinnvoll.
// Kommt nach einem Scan, wenn sich der Wert geändert hat. Bis zur ersten Meldung gilt false.
public sealed record SendMixedSampleTypes(bool HasWavAndMp3) : IDataControl2UI;

// Antwort auf RequestDuplicates und DeleteDuplicate. ErrorMessage beschreibt ein fehlgeschlagenes Löschen.
public sealed record SendDuplicates(IReadOnlyList<IReadOnlyList<FileIdentifier>> DuplicateGroups,
                                    string? ErrorMessage = null) : IDataControl2UI;
