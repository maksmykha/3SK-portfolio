using _3SK.DATA_CONTROL;
using _3SK.UI;

namespace _3SK.CONTRACTS;

public sealed record UpdateSampleRoot(FolderPath SampleRootPath) : IUI2DataControl;

public sealed record RequestSampleRoot() : IUI2DataControl;

public sealed record SaveUIState(UIState UIState) : IUI2DataControl;

public sealed record RequestUIState() : IUI2DataControl;

public sealed record RequestSampleRescan() : IUI2DataControl;

// Ein Sample-Ordner wurde verschoben oder umbenannt: Die 3SK-Datei des alten Ordners wird für den neuen übernommen
public sealed record RebaseSampleRoot(FolderPath OldSampleRoot, FolderPath NewSampleRoot) : IUI2DataControl;

// Fragt die Gruppen inhaltlich identischer Samples ab, DataControl antwortet mit SendDuplicates
public sealed record RequestDuplicates() : IUI2DataControl;

// Löscht ein doppeltes Sample von der Festplatte. DataControl löscht nur, wenn noch eine andere Kopie
// mit demselben Inhalt existiert, und antwortet mit der aktualisierten Liste (SendDuplicates).
public sealed record DeleteDuplicate(FileIdentifier Sample) : IUI2DataControl;

// RequestPlotUpdate wird vom UI gesendet, wenn die Visualisierung neu berechnet werden soll.
// MaxSampleLengthSeconds: längere Samples werden nicht auf der Map gezeigt; null heißt keine Grenze.
public sealed record RequestPlotUpdate(VisualisationWeights Weights, uint NearestNeighboursCount,
    double? MaxSampleLengthSeconds = null) : IUI2DataControl;