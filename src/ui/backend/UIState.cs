namespace _3SK.UI;

public sealed class UIState
{
    internal const int DefaultPreviewVolume = 100;

    public VisualisationWeights VisualisationWeights { get; set; } = new();

    public uint NearestNeighboursCount { get; set; } = 5;

    public bool PlaySamplesOnClick { get; set; } = true;

    public bool ShowSampleNames { get; set; } = true;

    // Punkte nach Sample-Art (Kick, Snare ...) einfärben, erkannt am Namen; standardmäßig aus
    public bool ColorByCategory { get; set; }

    public int PreviewVolume { get; set; } = DefaultPreviewVolume;

    public Dictionary<string, List<string>> FavoriteGroups { get; set; } = new(StringComparer.Ordinal);

    public double LeftSidebarWidth { get; set; } = 260;

    public double RightSidebarWidth { get; set; } = 280;

    // Längere Samples werden nicht auf der Map gezeigt; null heißt keine Grenze
    public double? MaxSampleLengthSeconds { get; set; }

    // Name eines Themes aus ThemeResources.Themes; unbekannte Namen ergeben das Standard-Theme "Water"
    public string Theme { get; set; } = ThemeResources.DefaultTheme;

    // Eigenes Bild hinter den Punkten der Map; der Pfad bleibt gespeichert, auch wenn das Bild aus ist
    public string? MapImagePath { get; set; }

    public bool ShowMapImage { get; set; }

    // Pattern unter der Map: Samples, angeklickte Viertel und Tempo
    public PatternState Pattern { get; set; } = new();
}
