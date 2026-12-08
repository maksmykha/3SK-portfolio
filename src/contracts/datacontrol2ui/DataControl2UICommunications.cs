using _3SK.DATA_CONTROL;
using _3SK.UI;

namespace _3SK.CONTRACTS;

public sealed record SendSampleRoot(FolderPath SampleRootPath) : IDataControl2UI;

public sealed record SendUIState(UIState UIState) : IDataControl2UI;

public sealed record UpdatePlotVariables(Dictionary<FileIdentifier, (double x, double y)> ScatterPlotData, 
                                         Dictionary<FileIdentifier, (FileIdentifier, double)[]> SortedDistancesPerSample) : IDataControl2UI;

// Gruppen inhaltlich identischer Samples (z. B. a = b = c ist eine Gruppe mit drei Dateien), Antwort auf
// RequestDuplicates und DeleteDuplicate. ErrorMessage ist gesetzt, wenn das letzte Löschen nicht geklappt hat.
public sealed record SendDuplicates(IReadOnlyList<IReadOnlyList<FileIdentifier>> DuplicateGroups,
                                    string? ErrorMessage = null) : IDataControl2UI;
