namespace _3SK.UI;

// Einstellungen und Layout der Oberfläche, die DataControl in settings.json speichert.
// Die Initialwerte gelten auch für Eigenschaften, die in älteren Dateien fehlen. Die aktuelle Sample-Auswahl
// und laufende Wiedergabe gehören zur Sitzung. PatternState kennzeichnet seine flüchtigen Spurdaten selbst.
public sealed class UIState
{
    internal const int DefaultPreviewVolume = 100;

    public VisualisationWeights VisualisationWeights { get; set; } = new();

    public uint NearestNeighboursCount { get; set; } = 5;

    public bool PlaySamplesOnClick { get; set; } = true;

    public bool ShowSampleNames { get; set; } = true;

    public bool ColorByCategory { get; set; }

    public int PreviewVolume { get; set; } = DefaultPreviewVolume;

    public Dictionary<string, List<string>> FavoriteGroups { get; set; } = new(StringComparer.Ordinal);

    public double LeftSidebarWidth { get; set; } = 260;

    public double RightSidebarWidth { get; set; } = 280;

    // Längere Samples werden nicht auf der Map gezeigt; null heißt keine Grenze
    public double? MaxSampleLengthSeconds { get; set; }

    // Dateityp-Filter der Map; wirkt nur, wenn der Ordner WAVs und MP3s enthält
    public bool ShowWavSamples { get; set; } = true;

    public bool ShowMp3Samples { get; set; } = true;

    // Name eines Themes aus ThemeResources.Themes; unbekannte Namen ergeben das Standard-Theme "Water"
    public string Theme { get; set; } = ThemeResources.DefaultTheme;

    // Eigenes Bild hinter den Punkten der Map; der Pfad bleibt gespeichert, auch wenn das Bild aus ist
    public string? MapImagePath { get; set; }

    public bool ShowMapImage { get; set; }

    public PatternState Pattern { get; set; } = new();
}
