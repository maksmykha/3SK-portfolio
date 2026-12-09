using System.Text.Json.Serialization;

namespace _3SK.UI;

// Das kleine Pattern unter der Map: bis zu 4 Samples, je 8 Viertel (2 Takte), Tempo in BPM.
// Teil des UIState; gespeichert werden aber nur die Einstellungen (Tempo, auf/zu, Fade-out),
// Samples und Schläge gelten nur bis zum Schließen von 3SK.
public sealed class PatternState
{
    public const int RowCount = 4;
    public const int StepCount = 8;
    public const int StepsPerBar = 4;
    public const int MinBpm = 60;
    public const int MaxBpm = 200;
    public const int DefaultBpm = 120;

    public int Bpm { get; set; } = DefaultBpm;

    // Pfad je Spur, null = leer; wird nicht gespeichert
    [JsonIgnore]
    public List<string?> Samples { get; set; } = [.. new string?[RowCount]];

    // Steps[Spur][Viertel]; wird nicht gespeichert
    [JsonIgnore]
    public List<List<bool>> Steps { get; set; } =
        [.. Enumerable.Range(0, RowCount).Select(_ => new List<bool>(new bool[StepCount]))];

    public bool IsExpanded { get; set; }

    // Export: true = die letzten Schläge klingen nach und werden leiser, false = genau nach 2 Takten abgeschnitten
    public bool ExportFadeOut { get; set; }

    // Gespeicherte Werte können unvollständig sein: immer 4 Spuren mit 8 Vierteln, Tempo im erlaubten Bereich
    public PatternState Normalized() => new()
    {
        Bpm = Math.Clamp(Bpm, MinBpm, MaxBpm),
        Samples = [.. Enumerable.Range(0, RowCount).Select(row => Samples?.ElementAtOrDefault(row))],
        Steps = [.. Enumerable.Range(0, RowCount).Select(row => Enumerable.Range(0, StepCount)
            .Select(step => Steps?.ElementAtOrDefault(row)?.ElementAtOrDefault(step) ?? false).ToList())],
        IsExpanded = IsExpanded,
        ExportFadeOut = ExportFadeOut
    };
}
