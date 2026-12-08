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
    private readonly TextBlock statusText = new() { TextWrapping = TextWrapping.Wrap };

    public event Action<FileIdentifier>? DeleteRequested;
    public event Action? BackRequested;

    public DuplicatesScreen()
    {
        var backButton = new Button { Content = "← Back" };
        backButton.Click += (_, _) => BackRequested?.Invoke();

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 16,
            Children =
            {
                backButton,
                new TextBlock
                {
                    Text = "Duplicates",
                    FontSize = 20,
                    FontWeight = FontWeight.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };

        Content = new DockPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                header,
                statusText,
                new ScrollViewer { Content = groupList }
            }
        };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(statusText, Dock.Top);
        statusText.Margin = new Thickness(0, 12);

        ShowLoading();
    }

    public void ShowLoading()
    {
        groupList.Children.Clear();
        statusText.Text = "Searching for duplicates ...";
        statusText.Foreground = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush");
    }

    public void SetDuplicates(IReadOnlyList<IReadOnlyList<FileIdentifier>> duplicateGroups, string? errorMessage)
    {
        groupList.Children.Clear();

        var fileCount = duplicateGroups.Sum(group => group.Count);
        statusText.Text = errorMessage ?? (duplicateGroups.Count == 0
            ? "No duplicates found."
            : $"{duplicateGroups.Count} {(duplicateGroups.Count == 1 ? "group" : "groups")} of identical samples, "
              + $"{fileCount} files. Deleting a file removes it permanently from disk.");
        statusText.Foreground = errorMessage is null
            ? ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush")
            : Brushes.IndianRed;

        for (var i = 0; i < duplicateGroups.Count; i++)
        {
            groupList.Children.Add(CreateGroupCard(i + 1, duplicateGroups[i]));
        }
    }

    private Border CreateGroupCard(int number, IReadOnlyList<FileIdentifier> group)
    {
        var rows = new StackPanel { Spacing = 6 };
        rows.Children.Add(new TextBlock
        {
            // Die Dateinamen zeigen, dass a = b = c denselben Inhalt haben
            Text = $"Group {number}: {string.Join(" = ", group.Select(file => file.FileName))}",
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });

        foreach (var file in group)
        {
            rows.Children.Add(CreateFileRow(file));
        }

        return new Border
        {
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseLowBrush"),
            Child = rows
        };
    }

    // Eine Zeile pro Datei: Pfad und Mülleimer. Der Mülleimer löscht nicht sofort, sondern blendet erst
    // eine Bestätigung ein, weil die Datei endgültig von der Festplatte gelöscht wird.
    private Control CreateFileRow(FileIdentifier file)
    {
        var deleteButton = new Button { Content = "🗑", VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(deleteButton, "Delete this file");

        var confirmButton = new Button { Content = "Delete permanently" };
        var cancelButton = new Button { Content = "Cancel" };
        var confirmation = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            IsVisible = false,
            Children =
            {
                new TextBlock { Text = "Delete this file from disk?", VerticalAlignment = VerticalAlignment.Center },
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

        var path = new TextBlock
        {
            Text = file.FullPath,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children = { path, deleteButton }
        };
        Grid.SetColumn(deleteButton, 1);

        return new StackPanel { Spacing = 4, Children = { row, confirmation } };
    }
}
