using _3SK.DATA_CONTROL;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace _3SK.UI;

// Zeigt alle Gruppen inhaltlich identischer Samples (z. B. a = b = c) an. Einzelne Dateien können über
// den Mülleimer gelöscht werden, nach einer zusätzlichen Bestätigung. Gelöscht wird von DataControl,
// das danach die aktualisierte Liste schickt (SetDuplicates).
public sealed class DuplicatesScreen : UserControl
{
    private readonly StackPanel groupList = new() { Spacing = 12 };
    private readonly TextBlock statusText = new()
    {
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 4, 0, 16)
    };

    public event Action<FileIdentifier>? DeleteRequested;
    public event Action? BackRequested;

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
                new ScrollViewer { Content = groupList }
            }
        };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(statusText, Dock.Top);
        Content = page;

        ShowLoading();
    }

    public void ShowLoading()
    {
        groupList.Children.Clear();
        statusText.Text = "Comparing file contents ...";
        statusText.Foreground = ThemeResources.SecondaryText;
    }

    public void SetDuplicates(IReadOnlyList<IReadOnlyList<FileIdentifier>> duplicateGroups, string? errorMessage)
    {
        groupList.Children.Clear();

        var fileCount = duplicateGroups.Sum(group => group.Count);
        statusText.Text = errorMessage ?? (duplicateGroups.Count == 0
            ? "No duplicates found. Every sample in this folder is unique."
            : $"{duplicateGroups.Count} {(duplicateGroups.Count == 1 ? "group" : "groups")} of identical samples, "
              + $"{fileCount} files. Deleting a file removes it from disk permanently. "
              + "The last copy of a sample can't be deleted.");
        statusText.Foreground = errorMessage is null
            ? ThemeResources.SecondaryText
            : ThemeResources.Danger;

        foreach (var group in duplicateGroups)
        {
            groupList.Children.Add(CreateGroupCard(group));
        }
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
            Padding = new Thickness(16, 14),
            CornerRadius = new CornerRadius(10),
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
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children = { path, deleteButton }
        };
        Grid.SetColumn(deleteButton, 1);

        return new Border
        {
            Padding = new Thickness(12, 8),
            CornerRadius = new CornerRadius(6),
            Background = ThemeResources.Deep,
            Child = new StackPanel { Children = { row, confirmation } }
        };
    }
}
