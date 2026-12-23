using _3SK.DATA_CONTROL;
using _3SK.UI;

namespace _3SK.CONTRACTS;

// Öffnet die Bibliothek für den angegebenen Ordner. Der Vorgang endet mit LoadingPhase.Finished.
public sealed record UpdateSampleRoot(FolderPath SampleRootPath) : IUI2DataControl;

public sealed record RequestSampleRoot() : IUI2DataControl;

// Übergibt einen Stand der Oberflächeneinstellungen für die nächste Sitzung.
public sealed record SaveUIState(UIState UIState) : IUI2DataControl;

public sealed record RequestUIState() : IUI2DataControl;

// Gleicht die bereits geöffnete Bibliothek mit Änderungen auf der Festplatte ab.
public sealed record RequestSampleRescan() : IUI2DataControl;

// Ordnet eine vorhandene Bibliothek einem verschobenen Sample-Ordner zu.
public sealed record RebaseSampleRoot(FolderPath OldSampleRoot, FolderPath NewSampleRoot) : IUI2DataControl;

// SendDuplicates enthält die Gruppen nach Dateiinhalt.
public sealed record RequestDuplicates() : IUI2DataControl;

// Löscht ein doppeltes Sample von der Festplatte. DataControl löscht nur, wenn noch eine andere Kopie
// mit demselben Inhalt existiert, und antwortet mit der aktualisierten Liste (SendDuplicates).
public sealed record DeleteDuplicate(FileIdentifier Sample) : IUI2DataControl;

// Die Gewichte gelten je Analysemerkmal. MaxSampleLengthSeconds = null lässt alle Samplelängen zu.
// ShowWav/ShowMp3 blenden Dateitypen auf der Karte und bei den Nachbarn aus (erkannt an der Dateiendung).
public sealed record RequestPlotUpdate(VisualisationWeights Weights, uint NearestNeighboursCount,
    double? MaxSampleLengthSeconds = null, bool ShowWav = true, bool ShowMp3 = true) : IUI2DataControl;
