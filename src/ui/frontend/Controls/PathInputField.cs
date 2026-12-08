using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Platform.Storage;

namespace _3SK.UI;
public class PathInputField : UserControl
{
    private readonly TextBox pathTextBox;
    private readonly Action<string>? pathChanged;

    public PathInputField(Action<string>? pathChanged = null)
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

    public void SetPath(string path) => pathTextBox.Text = path;

    private void CommitPath()
    {
        var path = pathTextBox.Text?.Trim();
        if (!string.IsNullOrEmpty(path))
        {
            pathChanged?.Invoke(path);
        }
    }
}