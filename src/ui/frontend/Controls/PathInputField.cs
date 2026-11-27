using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Platform.Storage;

namespace _3SK.UI;
public class PathInputField : UserControl
{
    public PathInputField()
    {
        var pathTextBox = new TextBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "Enter folder path"
        };
        var browseButton = new Button
        {
            Content = "Browse...",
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
                pathTextBox.Text = folders[0].Path.LocalPath;
        };

        var layout = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, 8, Auto"),
            Children =
            {
                pathTextBox,
                browseButton
            }
        };
        Grid.SetColumn(pathTextBox, 0);
        Grid.SetColumn(browseButton, 2);
        Content = layout;
    }
}