using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace _3SK.UI;

internal sealed class TopBarSettings
{
    private readonly CheckBox playSamplesOnClick = new() { Content = "Play samples on click", IsChecked = true };
    private readonly CheckBox showSampleNames = new() { Content = "Show sample names on map", IsChecked = true };
    private readonly CheckBox colorByCategory = new() { Content = "Color samples by type", IsChecked = false };
    private readonly Slider previewVolume = new()
    {
        Minimum = 0,
        Maximum = 100,
        SmallChange = 1,
        LargeChange = 10,
        TickFrequency = 1,
        IsSnapToTickEnabled = true,
        Value = UIState.DefaultPreviewVolume,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };
    private readonly ComboBox themeSelector = new()
    {
        ItemsSource = ThemeResources.Themes.Select(theme => theme.Name).ToArray(),
        SelectedItem = ThemeResources.DefaultTheme,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };
    private bool settingTheme;
    private readonly TextBlock previewVolumeLabel = ThemeResources.SectionTitle($"{UIState.DefaultPreviewVolume}%");
    private int previewVolumePercent = UIState.DefaultPreviewVolume;
    private bool isDraggingPreviewVolume;
    private readonly CheckBox showMapImage = new() { Content = "Show image behind the map" };
    private readonly TextBlock mapImageName = new()
    {
        TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
        FontSize = 12
    };
    private string? mapImagePath;

    public Popup Popup { get; }
    public event Action? ResetRequested;
    public event Action<bool, bool, int>? PreferencesChanged;
    public event Action<string>? ThemeSelected;
    public event Action<bool>? ColorByCategoryChanged;
    public event Action<string?, bool>? MapImageChanged;
    public event Action? AboutRequested;

    public TopBarSettings(Button anchor)
    {
        AutomationProperties.SetName(previewVolume, "Preview volume percent");
        ToolTip.SetTip(previewVolume, "Applies to the next preview.");
        var volumeControl = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto, Auto"),
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children = { ThemeResources.SectionTitle("Preview volume"), previewVolumeLabel, previewVolume }
        };
        Grid.SetColumn(previewVolumeLabel, 1);
        Grid.SetRow(previewVolume, 1);
        Grid.SetColumnSpan(previewVolume, 2);
        AutomationProperties.SetName(themeSelector, "Theme");
        // Das Theme wirkt sofort; beim Setzen von außen (gespeicherter Zustand) wird nichts gemeldet
        themeSelector.SelectionChanged += (_, _) =>
        {
            if (!settingTheme && themeSelector.SelectedItem is string themeName)
            {
                ThemeSelected?.Invoke(themeName);
            }
        };
        var themeControl = new StackPanel
        {
            Spacing = 6,
            Children = { ThemeResources.SectionTitle("Theme"), themeSelector }
        };
        var chooseMapImageButton = new Button
        {
            Content = "Choose image ...",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetName(showMapImage, "Show image behind the map");
        showMapImage.Click += (_, _) => MapImageChanged?.Invoke(mapImagePath, showMapImage.IsChecked == true);
        // Ein neu gewähltes Bild wird gleich eingeschaltet
        chooseMapImageButton.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(anchor)?.StorageProvider is not { } storage)
            {
                return;
            }

            var files = await storage.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = "Choose an image for the map",
                AllowMultiple = false,
                FileTypeFilter = [Avalonia.Platform.Storage.FilePickerFileTypes.ImageAll]
            });
            if (files.Count > 0 && files[0].Path is { IsFile: true } uri)
            {
                var path = uri.LocalPath;
                SetMapImage(path, show: true);
                MapImageChanged?.Invoke(path, true);
            }
        };
        var mapImageControl = new StackPanel
        {
            Spacing = 6,
            Children = { ThemeResources.SectionTitle("Map image"), showMapImage, mapImageName, chooseMapImageButton }
        };
        var resetButton = new Button
        {
            Content = "Restore defaults",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var aboutButton = new Button
        {
            Content = "About 3SK",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        Popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.BottomEdgeAlignedRight,
            IsLightDismissEnabled = true,
            Child = new Border
            {
                Width = 280,
                Padding = new Thickness(16),
                Margin = new Thickness(0, 6, 0, 0),
                Background = ThemeResources.Surface,
                BorderBrush = ThemeResources.Border,
                BorderThickness = new Thickness(1),
                [ThemedCorners.RadiusProperty] = 12d,
                Child = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "Settings",
                            FontFamily = ThemeResources.DisplayFont,
                            FontSize = 17,
                            FontWeight = Avalonia.Media.FontWeight.SemiBold
                        },
                        playSamplesOnClick,
                        showSampleNames,
                        colorByCategory,
                        volumeControl,
                        themeControl,
                        mapImageControl,
                        CreateShortcutOverview(),
                        resetButton,
                        aboutButton
                    }
                }
            }
        };
        aboutButton.Click += (_, _) =>
        {
            Popup.IsOpen = false;
            AboutRequested?.Invoke();
        };
        anchor.Click += (_, _) => Popup.IsOpen = !Popup.IsOpen;
        playSamplesOnClick.Click += (_, _) => NotifyPreferencesChanged();
        showSampleNames.Click += (_, _) => NotifyPreferencesChanged();
        ToolTip.SetTip(colorByCategory, "Kick, snare, hats, 808 and percussion get their own color and shape, "
                                        + "recognised by the file or folder name.");
        colorByCategory.Click += (_, _) => ColorByCategoryChanged?.Invoke(colorByCategory.IsChecked == true);
        previewVolume.ValueChanged += (_, _) =>
        {
            previewVolumeLabel.Text = $"{previewVolume.Value:0}%";
            if (!isDraggingPreviewVolume)
            {
                CommitPreviewVolume();
            }
        };
        previewVolume.AddHandler(Thumb.DragStartedEvent, (_, _) => isDraggingPreviewVolume = true,
            RoutingStrategies.Bubble, handledEventsToo: true);
        previewVolume.AddHandler(Thumb.DragCompletedEvent, (_, _) => FinishPreviewVolumeDrag(),
            RoutingStrategies.Bubble, handledEventsToo: true);
        Popup.Closed += (_, _) => FinishPreviewVolumeDrag();
        resetButton.Click += (_, _) =>
        {
            ResetRequested?.Invoke();
            Popup.IsOpen = false;
        };
    }

    // Übersicht der Tastenkürzel, standardmäßig eingeklappt, damit die Einstellungen nicht zu lang werden.
    // Die Tasten stehen als kleine Kästchen; Segoe UI hat gut lesbare Pfeile (Bahnschrift nicht).
    private static Expander CreateShortcutOverview()
    {
        var keyFont = new Avalonia.Media.FontFamily("Segoe UI, sans-serif");
        var list = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto, *"),
            ColumnSpacing = 10,
            RowSpacing = 6,
            Margin = new Thickness(0, 4, 0, 0)
        };
        for (var index = 0; index < KeyboardShortcuts.Descriptions.Length; index++)
        {
            var (keys, action) = KeyboardShortcuts.Descriptions[index];
            list.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var keyCaps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Top };
            foreach (var key in keys)
            {
                keyCaps.Children.Add(new Border
                {
                    MinWidth = 22,
                    Padding = new Thickness(5, 1),
                    Background = ThemeResources.Raised,
                    BorderBrush = ThemeResources.ControlBorder,
                    BorderThickness = new Thickness(1),
                    [ThemedCorners.RadiusProperty] = 4d,
                    Child = new TextBlock
                    {
                        Text = key,
                        FontFamily = keyFont,
                        FontSize = 12,
                        FontWeight = Avalonia.Media.FontWeight.SemiBold,
                        Foreground = ThemeResources.PrimaryText,
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                });
            }

            var actionText = new TextBlock
            {
                Text = action,
                FontSize = 12,
                Foreground = ThemeResources.SecondaryText,
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(keyCaps, index);
            Grid.SetRow(actionText, index);
            Grid.SetColumn(actionText, 1);
            list.Children.Add(keyCaps);
            list.Children.Add(actionText);
        }

        var expander = new Expander
        {
            Header = "Keyboard shortcuts",
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = list
        };
        AutomationProperties.SetName(expander, "Keyboard shortcuts");
        return expander;
    }

    public void SetPreferences(bool playOnClick, bool showNames, int volume)
    {
        playSamplesOnClick.IsChecked = playOnClick;
        showSampleNames.IsChecked = showNames;
        previewVolumePercent = volume;
        previewVolume.Value = volume;
    }

    // errorMessage: Grund, falls das Bild nicht geladen werden konnte
    public void SetMapImage(string? path, bool show, string? errorMessage = null)
    {
        mapImagePath = path;
        showMapImage.IsChecked = show;
        showMapImage.IsEnabled = path is not null;
        mapImageName.Text = errorMessage ?? (path is null ? "No image chosen yet." : Path.GetFileName(path));
        mapImageName.Foreground = errorMessage is null ? ThemeResources.SecondaryText : ThemeResources.Danger;
    }

    public void SetColorByCategory(bool enabled) => colorByCategory.IsChecked = enabled;

    public void SetTheme(string themeName)
    {
        settingTheme = true;
        try
        {
            themeSelector.SelectedItem = ThemeResources.Find(themeName).Name;
        }
        finally
        {
            settingTheme = false;
        }
    }

    private void NotifyPreferencesChanged() =>
        PreferencesChanged?.Invoke(playSamplesOnClick.IsChecked == true, showSampleNames.IsChecked == true,
            previewVolumePercent);

    private void FinishPreviewVolumeDrag()
    {
        isDraggingPreviewVolume = false;
        CommitPreviewVolume();
    }

    private void CommitPreviewVolume()
    {
        var value = (int)Math.Round(previewVolume.Value);
        if (value != previewVolumePercent)
        {
            previewVolumePercent = value;
            NotifyPreferencesChanged();
        }
    }
}
