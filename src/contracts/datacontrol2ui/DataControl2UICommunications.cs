using _3SK.DATA_CONTROL;
using _3SK.UI;

namespace _3SK.CONTRACTS;

public sealed record SendSampleRoot(FolderPath SampleRootPath) : IDataControl2UI;

public sealed record SendUIState(UIState UIState) : IDataControl2UI;

public sealed record UpdatePlotVariables(Dictionary<FileIdentifier, (double x, double y)> ScatterPlotData, 
                                         Dictionary<FileIdentifier, (FileIdentifier, double)[]> SortedDistancesPerSample) : IDataControl2UI;

// Fortschritt eines vom Nutzer ausgelösten Ladevorgangs (Ordnerwechsel oder Öffnen des letzten Ordners beim Start).
// Solange er läuft, sperrt die UI die Bedienung und zeigt einen Ladebalken. Plot-Updates kommen erst, wenn alle
// Analysen fertig sind, die Karte wird also nicht bei jedem einzelnen Ergebnis neu gezeichnet.
// Completed/Total: erledigte und gesamte Schritte der Phase. Total = 0 heißt, die Gesamtzahl ist (noch) unbekannt.
// Auf jedes UpdateSampleRoot folgt am Ende genau ein Finished, auch wenn der Ordner nicht existiert.
public enum LoadingPhase
{
    Scanning,   // Dateien im Ordner suchen, Completed = bisher gefundene Dateien
    Hashing,    // neue oder geänderte Dateien lesen, um Duplikate und bekannte Inhalte zu erkennen
    Analysing,  // Audiofeatures berechnen
    Plotting,   // Karte (UMAP) und nächste Nachbarn berechnen
    Finished,
}

public sealed record SendLoadingProgress(LoadingPhase Phase, int Completed, int Total) : IDataControl2UI;

// Gruppen inhaltlich identischer Samples (z. B. a = b = c ist eine Gruppe mit drei Dateien), Antwort auf
// RequestDuplicates und DeleteDuplicate. ErrorMessage ist gesetzt, wenn das letzte Löschen nicht geklappt hat.
public sealed record SendDuplicates(IReadOnlyList<IReadOnlyList<FileIdentifier>> DuplicateGroups,
                                    string? ErrorMessage = null) : IDataControl2UI;
