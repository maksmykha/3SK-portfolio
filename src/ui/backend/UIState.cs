namespace _3SK.UI;

public sealed class UIState
{
    public VisualisationWeights VisualisationWeights { get; set; } = new();

    public uint NearestNeighboursCount { get; set; } = 5;

    public bool PlaySamplesOnClick { get; set; } = true;

    public bool ShowSampleNames { get; set; } = true;

    public Dictionary<string, List<string>> FavoriteGroups { get; set; } = new(StringComparer.Ordinal);

    public double LeftSidebarWidth { get; set; } = 260;

    public double RightSidebarWidth { get; set; } = 280;
}
