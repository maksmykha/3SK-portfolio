using Avalonia.Controls;
using Avalonia.Input;

namespace _3SK.UI;

public enum Shortcut
{
    NextNeighbour,
    PreviousNeighbour,
    PlaySelected,
    StopAll,
    TogglePattern,
    TogglePatternPanel,
    ToggleMetronome,
    ToggleFavorite,
    FocusSearch,
    NextSearchResult,
    PreviousSearchResult
}

// Übersetzt Tasten in Kürzel. Was ein Kürzel bewirkt, entscheidet das Backend (MainWindow).
public static class KeyboardShortcuts
{
    // Für die Übersicht in den Einstellungen: jede Taste wird als eigenes Kästchen gezeigt
    public static readonly (string[] Keys, string Action)[] Descriptions =
    [
        (["→", "↓"], "Next neighbour, after the last one back to the start"),
        (["←", "↑"], "Previous neighbour"),
        (["Enter"], "Play the selected sample"),
        (["Space"], "Play or stop the pattern"),
        (["Esc"], "Stop all playback"),
        (["P"], "Show or hide the pattern"),
        (["M"], "Metronome on or off"),
        (["F"], "Add to or remove from the chosen favorite group"),
        (["Ctrl", "F"], "Search for a sample, matches are highlighted while typing"),
        (["↑", "↓"], "While searching: previous or next match; ← → then walk through its neighbours"),
        (["Enter"], "In the search box: play the next match"),
        (["Esc"], "In the search box: clear the search")
    ];

    public static Shortcut? Find(KeyEventArgs args)
    {
        // Beim Tippen, an Reglern und in Auswahllisten gehören die Tasten dem Steuerelement
        if (args.Source is TextBox or Slider or ComboBox or ComboBoxItem)
        {
            return null;
        }

        if (args.KeyModifiers == KeyModifiers.Control)
        {
            return args.Key == Key.F ? Shortcut.FocusSearch : null;
        }

        if (args.KeyModifiers != KeyModifiers.None)
        {
            return null;
        }

        return args.Key switch
        {
            Key.Right => Shortcut.NextNeighbour,
            Key.Left => Shortcut.PreviousNeighbour,
            // Ohne Suche gehen ↑/↓ ebenfalls durch die Nachbarn (MainWindow)
            Key.Down => Shortcut.NextSearchResult,
            Key.Up => Shortcut.PreviousSearchResult,
            Key.Enter => Shortcut.PlaySelected,
            Key.Escape => Shortcut.StopAll,
            Key.Space => Shortcut.TogglePattern,
            Key.P => Shortcut.TogglePatternPanel,
            Key.M => Shortcut.ToggleMetronome,
            Key.F => Shortcut.ToggleFavorite,
            _ => null
        };
    }

    // Nächstes Sample im Kreis: Ausgangssample, dann seine Nachbarn, danach wieder das Ausgangssample.
    // Ist das aktuelle Sample nicht im Kreis, geht es beim Ausgangssample weiter.
    public static T NextInCycle<T>(T anchor, IReadOnlyList<T> neighbours, T? current, int direction)
    {
        var cycle = new List<T>(neighbours.Count + 1) { anchor };
        cycle.AddRange(neighbours);
        var index = current is null ? -1 : cycle.IndexOf(current);
        if (index < 0)
        {
            return direction > 0 ? cycle[0] : cycle[^1];
        }

        return cycle[((index + direction) % cycle.Count + cycle.Count) % cycle.Count];
    }
}
