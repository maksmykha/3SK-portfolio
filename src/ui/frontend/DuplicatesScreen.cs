using _3SK.DATA_CONTROL;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace _3SK.UI;

// Zeigt alle Gruppen inhaltlich identischer Samples (z. B. a = b = c) an. Einzelne Dateien können über
// den Mülleimer gelöscht werden, nach einer zusätzlichen Bestätigung, und zum Vergleich abgespielt werden.
// Gelöscht wird von DataControl, das danach die aktualisierte Liste schickt (SetDuplicates).
public sealed class DuplicatesScreen : UserControl
{
    // Virtualisiert: Große Bibliotheken haben tausende Gruppen. Alle Karten auf einmal zu bauen (rund 15
    // Controls pro Datei) hat den UI-Thread nach jedem Löschen sekundenlang blockiert, Windows meldete
    // "reagiert nicht". Jetzt werden nur die Karten im sichtbaren Bereich gebaut.
    private readonly ItemsControl groupList = new()
    {
        ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel())
    };
    private readonly TextBlock statusText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 4, 0, 16)
    };

    private readonly TextBlock playbackError = new()
    {
        TextWrapping = TextWrapping.Wrap,
        Foreground = ThemeResources.Danger,
        Margin = new Thickness(0, -8, 0, 16),
        IsVisible = false
    };

    // Play-Symbole aller Zeilen, damit beim Wechsel des abgespielten Samples alle aktualisiert werden können
    private readonly Dictionary<FileIdentifier, TextBlock> playGlyphs = new();
    private FileIdentifier? playingSample;

    public event Action<FileIdentifier>? DeleteRequested;
    public event Action? BackRequested;
    // Sample abspielen; null heißt stoppen. Abgespielt wird vom MainWindow, das danach SetPlayingSample aufruft.
    public event Action<FileIdentifier?>? PlaybackRequested;

    public DuplicatesScreen()
    {
        var backButton = new Button { Content = "Back to map", VerticalAlignment = VerticalAlignment.Center };
        backButton.Click += (_, _) => BackRequested?.Invoke();

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            Children =
            {
                new TextBlock
                {
                    Text = "Duplicates",
                    FontFamily = ThemeResources.DisplayFont,
                    FontSize = 26,
                    FontWeight = FontWeight.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                },
                backButton
            }
        };
        Grid.SetColumn(backButton, 1);

        // Begrenzte Breite, damit lange Pfade nicht über den ganzen Bildschirm laufen
        var page = new DockPanel
        {
            MaxWidth = 960,
            Margin = new Thickness(24, 20),
            Children =
            {
                header,
                statusText,
                playbackError,
                new ScrollViewer { Content = groupList }
            }
        };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(statusText, Dock.Top);
        DockPanel.SetDock(playbackError, Dock.Top);
        Content = page;

        groupList.ItemTemplate = new FuncDataTemplate<IReadOnlyList<FileIdentifier>>(
            (group, _) => group is null ? null : CreateGroupCard(group));
        ShowLoading();
    }

    // Zeigt, welches Sample gerade läuft (null: keins). errorMessage erscheint, wenn das Abspielen scheitert.
    public void SetPlayingSample(FileIdentifier? sample, string? errorMessage = null)
    {
        playingSample = sample;
        foreach (var (file, glyph) in playGlyphs)
        {
            SetGlyph(glyph, file.Equals(sample));
        }

        playbackError.Text = errorMessage is null ? string.Empty : $"Could not play sample: {errorMessage}";
        playbackError.IsVisible = errorMessage is not null;
    }

    private static void SetGlyph(TextBlock glyph, bool isPlaying)
    {
        glyph.Text = isPlaying ? "■" : "▶";
        glyph.Foreground = isPlaying ? ThemeResources.Deep : ThemeResources.Beacon;
        if (glyph.Parent is Button button)
        {
            button.Background = isPlaying ? ThemeResources.Beacon : Brushes.Transparent;
            ToolTip.SetTip(button, isPlaying ? "Stop playback" : "Play this file");
        }
    }

    public void ShowLoading()
    {
        playGlyphs.Clear();
        groupList.ItemsSource = null;
        statusText.Text = "Comparing file contents ...";
        statusText.Foreground = ThemeResources.SecondaryText;
    }

    public void SetDuplicates(IReadOnlyList<IReadOnlyList<FileIdentifier>> duplicateGroups, string? errorMessage)
    {
        // Karten werden erst beim Sichtbarwerden gebaut und tragen ihre Play-Symbole dann selbst ein
        playGlyphs.Clear();
        groupList.ItemsSource = duplicateGroups;

        var fileCount = duplicateGroups.Sum(group => group.Count);
        statusText.Text = errorMessage ?? (duplicateGroups.Count == 0
            ? "No duplicates found. Every sample in this folder is unique."
            : $"{duplicateGroups.Count} {(duplicateGroups.Count == 1 ? "group" : "groups")} of identical samples, "
              + $"{fileCount} files. Deleting a file removes it from disk permanently. "
              + "The last copy of a sample can't be deleted.");
        statusText.Foreground = errorMessage is null
            ? ThemeResources.SecondaryText
            : ThemeResources.Danger;
    }

    private Border CreateGroupCard(IReadOnlyList<FileIdentifier> group)
    {
        var rows = new StackPanel { Spacing = 6 };
        rows.Children.Add(new TextBlock
        {
            // Die Dateinamen zeigen, dass a = b = c denselben Inhalt haben
            Text = string.Join(" = ", group.Select(file => file.FileName)),
            FontFamily = ThemeResources.DisplayFont,
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        rows.Children.Add(new TextBlock
        {
            Text = $"{group.Count} identical copies",
            FontSize = 12,
            Foreground = ThemeResources.SecondaryText,
            Margin = new Thickness(0, 0, 0, 6)
        });

        foreach (var file in group)
        {
            rows.Children.Add(CreateFileRow(file));
        }

        return new Border
        {
            // Abstand zwischen den Karten; das virtualisierende Panel hat kein Spacing
            Margin = new Thickness(0, 0, 0, 12),
            Padding = new Thickness(16, 14),
            [ThemedCorners.RadiusProperty] = 10d,
            BorderThickness = new Thickness(1),
            Background = ThemeResources.Surface,
            BorderBrush = ThemeResources.Border,
            Child = rows
        };
    }

    // Eine Zeile pro Datei: Ordner, Dateiname und Mülleimer. Der Mülleimer löscht nicht sofort, sondern
    // blendet erst eine Bestätigung ein, weil die Datei endgültig von der Festplatte gelöscht wird.
    private Control CreateFileRow(FileIdentifier file)
    {
        var deleteButton = new Button
        {
            Content = "🗑",
            Foreground = ThemeResources.Danger,
            Background = Brushes.Transparent,
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(deleteButton, "Delete this file");

        var confirmButton = new Button
        {
            Content = "Delete permanently",
            Background = ThemeResources.Danger,
            Foreground = ThemeResources.Deep
        };
        var cancelButton = new Button { Content = "Cancel" };
        var confirmation = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
            IsVisible = false,
            Children =
            {
                new TextBlock
                {
                    Text = "Delete this file from disk?",
                    Foreground = ThemeResources.Danger,
                    VerticalAlignment = VerticalAlignment.Center
                },
                confirmButton,
                cancelButton
            }
        };

        deleteButton.Click += (_, _) => confirmation.IsVisible = true;
        cancelButton.Click += (_, _) => confirmation.IsVisible = false;
        confirmButton.Click += (_, _) =>
        {
            confirmButton.IsEnabled = false;
            DeleteRequested?.Invoke(file);
        };

        // Dateiname hervorgehoben, der Ordner gedämpft: Bei Duplikaten unterscheidet sich meist nur der Ordner
        var path = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = file.FileName, TextWrapping = TextWrapping.Wrap },
                new TextBlock
                {
                    Text = Path.GetDirectoryName(file.FullPath) ?? file.FullPath,
                    FontSize = 12,
                    Foreground = ThemeResources.SecondaryText,
                    TextWrapping = TextWrapping.Wrap
                }
            }
        };
        // Runder Play-Button wie in der rechten Sidebar; ein zweiter Klick auf das laufende Sample stoppt es.
        // Segoe UI Symbol zeichnet ▶ einfarbig, sonst nimmt Windows das bunte Emoji.
        var playGlyph = new TextBlock
        {
            FontFamily = new FontFamily("Segoe UI Symbol"),
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var playButton = new Button
        {
            Content = playGlyph,
            Width = 36,
            Height = 36,
            Padding = new Thickness(0),
            [ThemedCorners.RadiusProperty] = 18d,
            BorderThickness = new Thickness(1.5),
            BorderBrush = ThemeResources.Beacon,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Avalonia.Automation.AutomationProperties.SetName(playButton, $"Play {file.FileName}");
        playButton.Click += (_, _) => PlaybackRequested?.Invoke(file.Equals(playingSample) ? null : file);
        playGlyphs[file] = playGlyph;
        SetGlyph(playGlyph, file.Equals(playingSample));

        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto, *, Auto"),
            ColumnSpacing = 12,
            Children = { playButton, path, deleteButton }
        };
        Grid.SetColumn(path, 1);
        Grid.SetColumn(deleteButton, 2);

        return new Border
        {
            Padding = new Thickness(12, 8),
            [ThemedCorners.RadiusProperty] = 6d,
            Background = ThemeResources.Deep,
            Child = new StackPanel { Children = { row, confirmation } }
        };
    }
}
