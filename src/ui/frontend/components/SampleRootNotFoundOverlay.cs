using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace _3SK.UI;

// Hinweis, wenn der Sample-Ordner nicht mehr existiert (SampleRootNotFound von DataControl).
// Gibt es für ihn eine Bibliothek, kann der Nutzer den neuen Ort wählen; die Analyseergebnisse bleiben dann erhalten.
// War der gewählte Ordner nicht der verschobene (RebaseFolderMismatch), wird nachgefragt: OK öffnet ihn normal,
// Cancel führt zurück zum ersten Hinweis.
// Liegt wie die Ladeanzeige über dem ganzen Bereich unter der TopBar und fängt alle Klicks ab.
internal sealed class SampleRootNotFoundOverlay : Border
{
    private readonly TextBlock titleText = new()
    {
        FontFamily = ThemeResources.DisplayFont,
        FontSize = 18,
        FontWeight = Avalonia.Media.FontWeight.SemiBold,
        TextWrapping = Avalonia.Media.TextWrapping.Wrap
    };
    private readonly TextBlock pathText = new()
    {
        Foreground = ThemeResources.SecondaryText,
        TextWrapping = Avalonia.Media.TextWrapping.Wrap
    };
    private readonly TextBlock hintText = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Button chooseButton = new() { Content = "Choose new location ..." };
    private readonly Button closeButton = new() { Content = "Close" };
    private readonly Button okButton = new() { Content = "OK" };
    private readonly Button cancelButton = new() { Content = "Cancel" };
    private string missingPath = string.Empty;
    private string chosenPath = string.Empty;

    // alter Ordner, neuer Ordner
    public event Action<string, string>? NewLocationChosen;
    // Der gewählte Ordner soll trotzdem als neuer Ordner geöffnet werden
    public event Action<string>? OpenAsNewFolder;
    // Nachfrage abgebrochen, der fehlende Ordner bleibt gewählt
    public event Action<string>? MismatchCancelled;

    public SampleRootNotFoundOverlay()
    {
        IsVisible = false;
        Background = ThemeResources.Overlay;
        this[ThemedCorners.RadiusProperty] = 10d;
        AutomationProperties.SetName(this, "Sample folder not found");

        closeButton.Click += (_, _) => IsVisible = false;
        chooseButton.Click += async (_, _) => await ChooseNewLocation();
        okButton.Click += (_, _) =>
        {
            IsVisible = false;
            OpenAsNewFolder?.Invoke(chosenPath);
        };
        cancelButton.Click += (_, _) =>
        {
            MismatchCancelled?.Invoke(missingPath);
            Show(missingPath, canRebase: true);
        };

        Child = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 440,
            Padding = new Thickness(28, 24),
            [ThemedCorners.RadiusProperty] = 12d,
            BorderThickness = new Thickness(1),
            Background = ThemeResources.Surface,
            BorderBrush = ThemeResources.Danger,
            Child = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    titleText,
                    pathText,
                    hintText,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Children = { chooseButton, closeButton, okButton, cancelButton }
                    }
                }
            }
        };
    }

    public void Show(string path, bool canRebase)
    {
        missingPath = path;
        titleText.Text = "Sample folder not found";
        pathText.Text = path;
        hintText.Text = canRebase
            ? "Was it moved or renamed? Choose where it is now and your analysis results are kept."
            : "Please choose another sample folder in the left sidebar.";
        SetButtons(mismatch: false, canRebase);
        IsVisible = true;
    }

    // oldPath: fehlender Ordner, newPath: gewählter Ordner, in dem dessen Samples nicht liegen
    public void ShowMismatch(string oldPath, string newPath)
    {
        missingPath = oldPath;
        chosenPath = newPath;
        titleText.Text = "This is not the folder that was there before";
        pathText.Text = newPath;
        hintText.Text = $"It does not contain the samples of {oldPath}. "
                        + "OK opens it as a new folder and analyses its samples. "
                        + "Cancel lets you choose another location.";
        SetButtons(mismatch: true, canRebase: false);
        IsVisible = true;
    }

    private void SetButtons(bool mismatch, bool canRebase)
    {
        chooseButton.IsVisible = !mismatch && canRebase;
        closeButton.IsVisible = !mismatch;
        okButton.IsVisible = mismatch;
        cancelButton.IsVisible = mismatch;
    }

    private async Task ChooseNewLocation()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Where is the sample folder now?",
            AllowMultiple = false
        });
        if (folders.Count > 0)
        {
            IsVisible = false;
            NewLocationChosen?.Invoke(missingPath, folders[0].Path.LocalPath);
        }
    }
}
