using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace _3SK.UI;


public class StartScreen : UserControl
{
    public event EventHandler<int>? OpenMainWinRequested;
    public StartScreen()
    {
        Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                addTitle(),
                addPathInputField(),
                addButton(),
                
            }
        };
    }

    private TextBlock addTitle()
    {
        return new TextBlock
        {
            Text = "Select Your Sample Folder",
            FontSize = 24,
        };
    }

    private StackPanel addPathInputField()
    {
        var pathTextBox = new TextBox
        {
            Width = 350,
            Watermark = "Ordnerpfad eingeben"
        };
        var browseButton = new Button { Content = "Durchsuchen..." };

        browseButton.Click += async (_, _) =>
        {
            var topLevel = TopLevel.GetTopLevel(this)
                ?? throw new InvalidOperationException("Der Startscreen ist keinem Fenster zugeordnet.");

            var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions
                {
                    Title = "Sample-Ordner auswählen",
                    AllowMultiple = false
                });

            if (folders.Count > 0)
                pathTextBox.Text = folders[0].Path.LocalPath;
        };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                pathTextBox,
                browseButton
            }
        };
    }

    private Button addButton()
    {
        int x = 10;

        var button = new Button { Content = "Start" };
        button.Click += (_, _) => OpenMainWinRequested?.Invoke(this, x);
        return button;
    }
}