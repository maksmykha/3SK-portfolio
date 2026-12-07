using _3SK.DATA_CONTROL;
using _3SK.UI;

namespace _3SK.CONTRACTS;

public sealed record SendSampleRoot(FolderPath SampleRootPath) : IDataControl2UI;

public sealed record SendUIState(UIState UIState) : IDataControl2UI;

public sealed record UpdatePlotVariables(Dictionary<FileIdentifier, (double x, double y)> ScatterPlotData, 
                                         Dictionary<FileIdentifier, (FileIdentifier, double)[]> SortedDistancesPerSample) : IDataControl2UI;