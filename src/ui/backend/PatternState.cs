using System.Text.Json.Serialization;

namespace _3SK.UI;

// Das kleine Pattern unter der Map: bis zu 4 Samples, je 4 Takte in Achteln (32 Schritte), Tempo in BPM.
// Teil des UIState; gespeichert werden aber nur die Einstellungen (Tempo, auf/zu, Fade-out),
// Samples und Schläge gelten nur bis zum Schließen von 3SK.
public sealed class PatternState
{
    public const int RowCount = 4;
    public const int BarCount = 4;
    public const int BeatsPerBar = 4;
    // Achtel: zwei Schritte pro Viertel
    public const int StepsPerBeat = 2;
    public const int StepsPerBar = BeatsPerBar * StepsPerBeat;
    public const int StepCount = BarCount * StepsPerBar;
    public const int MinBpm = 60;
    public const int MaxBpm = 200;
    public const int DefaultBpm = 120;

    public int Bpm { get; set; } = DefaultBpm;

    // Pfad je Spur, null = leer; wird nicht gespeichert
    [JsonIgnore]
    public List<string?> Samples { get; set; } = [.. new string?[RowCount]];

    // Steps[Spur][Achtel]; wird nicht gespeichert
    [JsonIgnore]
    public List<List<bool>> Steps { get; set; } =
        [.. Enumerable.Range(0, RowCount).Select(_ => new List<bool>(new bool[StepCount]))];

    public bool IsExpanded { get; set; }

    // Export: true = die letzten Schläge klingen nach und werden leiser, false = genau nach dem letzten benutzten Takt abgeschnitten
    public bool ExportFadeOut { get; set; }

    // Metronom beim Abspielen: klickt auf jedem Viertel, auf der Eins lauter. Landet nie im Export.
    public bool Metronome { get; set; }

    // Wie viele Takte benutzt werden: bis einschließlich zum letzten Takt mit einem Schlag, mindestens einer.
    // Abgespielt und exportiert werden nur diese Takte.
    public static int UsedBars(IEnumerable<IEnumerable<bool>> steps)
    {
        var lastStep = steps.Select(row => row.Select((on, index) => on ? index : -1).DefaultIfEmpty(-1).Max())
            .DefaultIfEmpty(-1).Max();
        return Math.Clamp(lastStep / StepsPerBar + 1, 1, BarCount);
    }

    // Gespeicherte Werte können unvollständig sein: immer 4 Spuren mit 32 Achteln, Tempo im erlaubten Bereich
    public PatternState Normalized() => new()
    {
        Bpm = Math.Clamp(Bpm, MinBpm, MaxBpm),
        Samples = [.. Enumerable.Range(0, RowCount).Select(row => Samples?.ElementAtOrDefault(row))],
        Steps = [.. Enumerable.Range(0, RowCount).Select(row => Enumerable.Range(0, StepCount)
            .Select(step => Steps?.ElementAtOrDefault(row)?.ElementAtOrDefault(step) ?? false).ToList())],
        IsExpanded = IsExpanded,
        ExportFadeOut = ExportFadeOut,
        Metronome = Metronome
    };
}
