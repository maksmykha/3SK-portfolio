using _3SK.DATA_CONTROL;

namespace _3SK.CONTRACTS;

public sealed record SendSampleRoot(FolderPath SampleRootPath) : IDataControl2UI;

public sealed record SendUIState() : IDataControl2UI;

public sealed record UpdatePlotVariables(Dictionary<FileIdentifier, (double x, double y)> ScatterPlotData, 
                                         Dictionary<FileIdentifier, (FileIdentifier, double)[]> SortedDistancesPerSample) : IDataControl2UI;