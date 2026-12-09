namespace _3SK.UI;

public sealed class UIState
{
    internal const int DefaultPreviewVolume = 100;

    public VisualisationWeights VisualisationWeights { get; set; } = new();

    public uint NearestNeighboursCount { get; set; } = 5;

    public bool PlaySamplesOnClick { get; set; } = true;

    public bool ShowSampleNames { get; set; } = true;

    public int PreviewVolume { get; set; } = DefaultPreviewVolume;

    public Dictionary<string, List<string>> FavoriteGroups { get; set; } = new(StringComparer.Ordinal);

    public double LeftSidebarWidth { get; set; } = 260;

    public double RightSidebarWidth { get; set; } = 280;
}
