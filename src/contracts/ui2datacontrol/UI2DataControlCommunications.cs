using _3SK.DATA_CONTROL;
using _3SK.UI;

namespace _3SK.CONTRACTS;

public sealed record UpdateSampleRoot(FolderPath SampleRootPath) : IUI2DataControl;

public sealed record RequestSampleRoot() : IUI2DataControl;

public sealed record SaveUIState(UIState UIState) : IUI2DataControl;

public sealed record RequestUIState() : IUI2DataControl;

public sealed record RequestPlotUpdate(VisualisationWeights Weights, uint NearestNeighboursCount) : IUI2DataControl;


public sealed record RequestSampleRescan() : IUI2DataControl;