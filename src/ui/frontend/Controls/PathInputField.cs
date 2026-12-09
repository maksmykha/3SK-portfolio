using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia;
using Avalonia.Platform.Storage;

namespace _3SK.UI;
public class PathInputField : UserControl
{
    private readonly TextBox pathTextBox;
    private readonly Action<string>? pathChanged;
    // compact: nur der Ordnername statt des ganzen Pfads (für die schmale Seitenleiste), der volle Pfad im Tooltip
    private readonly TextBlock? folderName;

    public PathInputField(Action<string>? pathChanged = null, bool compact = false)
    {
        this.pathChanged = pathChanged;
        pathTextBox = new TextBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "Enter folder path"
        };
        pathTextBox.LostFocus += (_, _) => CommitPath();
        pathTextBox.KeyDown += (_, args) =>
        {
            if (args.Key == Avalonia.Input.Key.Enter)
            {
                CommitPath();
            }
        };

        var browseButton = new Button
        {
            Content = "Browse",
            HorizontalAlignment = HorizontalAlignment.Right
        };

        browseButton.Click += async (_, _) =>
        {
            var topLevel = TopLevel.GetTopLevel(this)
                ?? throw new InvalidOperationException("The start screen is not attached to a window.");

            var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions
                {
                    Title = "Select a sample folder",
                    AllowMultiple = false
                });

            if (folders.Count > 0)
            {
                SetPath(folders[0].Path.LocalPath);
                CommitPath();
            }
        };

        if (compact)
        {
            folderName = new TextBlock
            {
                FontWeight = FontWeight.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            var compactLayout = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*, Auto"),
                ColumnSpacing = 6,
                Children = { folderName, browseButton }
            };
            Grid.SetColumn(browseButton, 1);
            SetPath(string.Empty);
            Content = compactLayout;
            return;
        }

        var layout = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, 8, Auto"),
            Children =
            {
                ThemeResources.Framed(pathTextBox),
                browseButton
            }
        };
        Grid.SetColumn(pathTextBox, 0);
        Grid.SetColumn(browseButton, 2);
        Content = layout;
    }

    public void SetPath(string path)
    {
        pathTextBox.Text = path;
        if (folderName is null)
        {
            return;
        }

        var hasPath = !string.IsNullOrWhiteSpace(path);
        folderName.Text = hasPath ? ShortName(path) : "No folder chosen";
        folderName.Foreground = hasPath ? ThemeResources.PrimaryText : ThemeResources.SecondaryText;
        ToolTip.SetTip(folderName, hasPath ? path : null);
    }

    // Letzter Ordner des Pfads, bei einem Laufwerk wie "D:\" der Pfad selbst
    public static string ShortName(string path)
    {
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? path : name;
    }

    private void CommitPath()
    {
        var path = pathTextBox.Text?.Trim();
        if (!string.IsNullOrEmpty(path))
        {
            pathChanged?.Invoke(path);
        }
    }
}