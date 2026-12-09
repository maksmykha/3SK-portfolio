using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace _3SK.UI;

public sealed class TopBar : Border
{
    private static readonly Uri LogoUri = new("avares://3SK/assets/logo/logo3SK-topbar.png");

    private readonly TextBox searchInput;
    private readonly TextBlock searchStatus;
    private readonly Button settingsButton;
    private readonly Button resetButton;
    private readonly Popup settingsPopup;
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
    private readonly TextBox groupNameInput;
    private readonly StackPanel groupList;
    private readonly Button showAllSamplesButton;
    private readonly Button clearFavoritesButton;
    private readonly StackPanel clearFavoritesConfirmation;
    private readonly Button favoritesButton;
    private readonly Popup favoritesPopup;
    private readonly TextBlock groupCountLabel;
    private long searchStatusGeneration;
    private Dictionary<string, List<string>> groups;
    private string? activeFavoriteGroup;

    public event Action<string>? SearchRequested;
    public event Action<string>? FavoriteGroupRequested;
    public event Action<string?>? FavoriteGroupFilterRequested;
    public event Action? ClearFavoritesRequested;
    public event Action? ResetRequested;
    public event Action<bool, bool, int>? PreferencesChanged;
    public event Action? DuplicatesRequested;
    public event Action<string>? ThemeSelected;
    public event Action<bool>? ColorByCategoryChanged;
    // Bild hinter der Map: Pfad (null = keins gewählt) und ob es angezeigt wird
    public event Action<string?, bool>? MapImageChanged;
    private readonly CheckBox showMapImage = new() { Content = "Show image behind the map" };
    private readonly TextBlock mapImageName = new()
    {
        TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
        FontSize = 12
    };
    private string? mapImagePath;
    // Unter dieser Breite wird nur das Logo ohne "SimpleSampleSeaKing" gezeigt, damit nichts überlappt
    private const double WordmarkTextMinWidth = 1000;
    private readonly TextBlock wordmarkText;

    public TopBar(Dictionary<string, List<string>> favoriteGroups)
    {
        groups = favoriteGroups;
        // Keine große Mindestbreite: Bei kleinem Fenster schrumpft das Suchfeld, statt sich über das Logo zu schieben
        searchInput = new TextBox { PlaceholderText = "Find a sample by name", MinWidth = 120 };
        searchStatus = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis
        };
        settingsButton = new Button
        {
            Content = "⚙",
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(settingsButton, "Settings");
        AutomationProperties.SetName(settingsButton, "Settings");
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
            if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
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
        resetButton = new Button
        {
            Content = "Restore defaults",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        settingsPopup = new Popup
        {
            PlacementTarget = settingsButton,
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
                        resetButton
                    }
                }
            }
        };
        settingsButton.Click += (_, _) => settingsPopup.IsOpen = !settingsPopup.IsOpen;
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
        settingsPopup.Closed += (_, _) => FinishPreviewVolumeDrag();
        resetButton.Click += (_, _) =>
        {
            ResetRequested?.Invoke();
            settingsPopup.IsOpen = false;
        };
        groupNameInput = new TextBox { PlaceholderText = "e.g. Warm pads", MinWidth = 180 };
        groupList = new StackPanel { Spacing = 6 };
        showAllSamplesButton = new Button
        {
            Content = "Show all samples",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        showAllSamplesButton.Click += (_, _) => FavoriteGroupFilterRequested?.Invoke(null);
        clearFavoritesButton = new Button
        {
            Content = "Clear all favorites",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var confirmClearButton = new Button { Content = "Clear favorites" };
        var cancelClearButton = new Button { Content = "Cancel" };
        clearFavoritesConfirmation = new StackPanel
        {
            Spacing = 6,
            IsVisible = false,
            Children =
            {
                new TextBlock
                {
                    Text = "Delete all favorite groups and sample assignments?",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { confirmClearButton, cancelClearButton }
                }
            }
        };
        clearFavoritesButton.Click += (_, _) => clearFavoritesConfirmation.IsVisible = true;
        confirmClearButton.Click += (_, _) =>
        {
            ClearFavoritesRequested?.Invoke();
            clearFavoritesConfirmation.IsVisible = false;
        };
        cancelClearButton.Click += (_, _) => clearFavoritesConfirmation.IsVisible = false;
        groupCountLabel = new TextBlock
        {
            Foreground = ThemeResources.SecondaryText,
            FontSize = 12
        };

        var searchButton = new Button { Content = "Search" };
        searchButton.Click += (_, _) => SearchRequested?.Invoke(searchInput.Text ?? string.Empty);
        searchInput.KeyDown += (_, args) =>
        {
            if (args.Key == Avalonia.Input.Key.Enter)
            {
                SearchRequested?.Invoke(searchInput.Text ?? string.Empty);
            }
        };

        var addGroupButton = new Button { Content = "Create" };
        void RequestCreateGroup()
        {
            FavoriteGroupRequested?.Invoke(groupNameInput.Text ?? string.Empty);
            groupNameInput.Text = string.Empty;
        }
        addGroupButton.Click += (_, _) => RequestCreateGroup();
        groupNameInput.KeyDown += (_, args) =>
        {
            if (args.Key == Avalonia.Input.Key.Enter)
            {
                RequestCreateGroup();
            }
        };

        favoritesButton = new Button
        {
            Content = "★ Favorites",
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(favoritesButton, "View and create favorite groups");

        favoritesPopup = new Popup
        {
            PlacementTarget = favoritesButton,
            Placement = PlacementMode.BottomEdgeAlignedRight,
            IsLightDismissEnabled = true,
            Child = new Border
            {
                Width = 320,
                MaxHeight = 440,
                Padding = new Thickness(16),
                Margin = new Thickness(0, 6, 0, 0),
                Background = ThemeResources.Surface,
                BorderBrush = ThemeResources.Border,
                BorderThickness = new Thickness(1),
                [ThemedCorners.RadiusProperty] = 12d,
                Child = new StackPanel
                {
                    Spacing = 12,
                    Children =
                    {
                        new StackPanel
                        {
                            Spacing = 2,
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = "Your favorite groups",
                                    FontFamily = ThemeResources.DisplayFont,
                                    FontSize = 17,
                                    FontWeight = Avalonia.Media.FontWeight.SemiBold
                                },
                                groupCountLabel
                            }
                        },
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
                            ColumnSpacing = 8,
                            Children = { ThemeResources.Framed(groupNameInput), addGroupButton }
                        },
                        new Border
                        {
                            Height = 1,
                            Background = ThemeResources.Border
                        },
                        new ScrollViewer
                        {
                            MaxHeight = 280,
                            Content = groupList
                        },
                        clearFavoritesButton,
                        clearFavoritesConfirmation
                    }
                }
            }
        };
        Grid.SetColumn(addGroupButton, 1);
        favoritesButton.Click += (_, _) => favoritesPopup.IsOpen = !favoritesPopup.IsOpen;

        // Die Breite begrenzt die Spalte (MaxWidth 560), das Suchfeld füllt sie aus
        var searchArea = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children =
            {
                ThemeResources.Framed(searchInput),
                searchButton
            }
        };
        Grid.SetColumn(searchInput, 0);
        Grid.SetColumn(searchButton, 1);

        var duplicatesButton = new Button
        {
            Content = "Duplicates",
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(duplicatesButton, "Show and delete identical samples");
        duplicatesButton.Click += (_, _) => DuplicatesRequested?.Invoke();

        // Wortmarke links, Einstellungen ganz rechts. Die Wortmarke steht als letztes Kind in der Liste,
        // damit die Reihenfolge der übrigen Kinder (und damit die Tests) gleich bleibt.
        using var logoStream = AssetLoader.Open(LogoUri);
        var wordmark = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 16, 0),
            Children =
            {
                new Border
                {
                    Background = ThemeResources.LogoBackdrop,
                    [ThemedCorners.RadiusProperty] = 8d,
                    Padding = new Thickness(4, 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new Image
                    {
                        Source = new Bitmap(logoStream),
                        Width = 64,
                        Height = 38
                    }
                },
            }
        };
        wordmarkText = new TextBlock
        {
            Text = "SimpleSampleSeaKing",
            FontFamily = ThemeResources.DisplayFont,
            FontSize = 14,
            Foreground = ThemeResources.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center
        };
        wordmark.Children.Add(wordmarkText);
        SizeChanged += (_, args) => wordmarkText.IsVisible = args.NewSize.Width >= WordmarkTextMinWidth;

        Background = ThemeResources.Surface;
        BorderBrush = ThemeResources.Border;
        BorderThickness = new Thickness(0, 0, 0, 1);
        Child = new Grid
        {
            Margin = new Thickness(14, 10),
            // Logo | Suche (höchstens 560 breit) | Suchstatus im restlichen Platz | Knöpfe
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(1, GridUnitType.Star) { MinWidth = 180, MaxWidth = 560 },
                new ColumnDefinition(1, GridUnitType.Star),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10,
            Children =
            {
                settingsButton,
                settingsPopup,
                searchArea,
                searchStatus,
                favoritesButton,
                favoritesPopup,
                duplicatesButton,
                wordmark
            }
        };
        Grid.SetColumn(wordmark, 0);
        Grid.SetColumn(searchArea, 1);
        Grid.SetColumn(searchStatus, 2);
        Grid.SetColumn(favoritesButton, 3);
        Grid.SetColumn(favoritesPopup, 3);
        Grid.SetColumn(duplicatesButton, 4);
        Grid.SetColumn(settingsButton, 5);
        Grid.SetColumn(settingsPopup, 5);

        SetFavoriteGroups(favoriteGroups);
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

    public void FocusSearch()
    {
        searchInput.Focus();
        searchInput.SelectAll();
    }

    public void SetSearchResult(string message)
    {
        searchStatus.Text = message;
        var generation = ++searchStatusGeneration;
        _ = ClearSearchStatusAsync(generation);
    }

    private async Task ClearSearchStatusAsync(long generation)
    {
        await Task.Delay(TimeSpan.FromSeconds(3));
        Dispatcher.UIThread.Post(() =>
        {
            if (generation == searchStatusGeneration)
            {
                searchStatus.Text = string.Empty;
            }
        });
    }

    public void SetFavoriteGroups(Dictionary<string, List<string>> favoriteGroups)
    {
        groups = favoriteGroups;
        if (activeFavoriteGroup is not null && !groups.ContainsKey(activeFavoriteGroup))
        {
            activeFavoriteGroup = null;
        }

        groupList.Children.Clear();
        groupList.Children.Add(showAllSamplesButton);
        clearFavoritesButton.IsEnabled = groups.Count > 0;
        favoritesButton.Content = activeFavoriteGroup is null
            ? "★ Favorites"
            : $"★ {activeFavoriteGroup}";
        groupCountLabel.Text = $"{groups.Count} {(groups.Count == 1 ? "group" : "groups")}";
        if (groups.Count == 0)
        {
            groupList.Children.Add(new TextBlock
            {
                Text = "No groups yet. Create one above to start organizing samples.",
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                Foreground = ThemeResources.SecondaryText,
                Margin = new Thickness(0, 4)
            });
            return;
        }

        foreach (var group in groups.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
        {
            var sampleCount = group.Value?.Count ?? 0;
            // Name links, Anzahl rechtsbündig mit Abstand; ohne Stretch klebte die Zahl direkt am Namen
            var groupCardContent = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*, Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    new TextBlock
                    {
                        Text = $"{(group.Key == activeFavoriteGroup ? "✓ " : string.Empty)}{group.Key}",
                        FontWeight = Avalonia.Media.FontWeight.SemiBold,
                        TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center
                    },
                    new TextBlock
                    {
                        Text = $"{sampleCount} {(sampleCount == 1 ? "sample" : "samples")}",
                        FontSize = 12,
                        Foreground = ThemeResources.SecondaryText,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            };
            Grid.SetColumn(groupCardContent.Children[1], 1);
            var groupButton = new Button
            {
                Content = groupCardContent,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            groupButton.Click += (_, _) => FavoriteGroupFilterRequested?.Invoke(group.Key);
            groupList.Children.Add(groupButton);
        }
    }

    public void SetActiveFavoriteGroup(string? groupName)
    {
        activeFavoriteGroup = groupName;
        SetFavoriteGroups(groups);
    }

}
