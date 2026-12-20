using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
    private readonly TopBarSettings settings;
    private readonly TextBox groupNameInput;
    private readonly StackPanel groupList;
    private readonly Button showAllSamplesButton;
    private readonly Button clearFavoritesButton;
    private readonly StackPanel clearFavoritesConfirmation;
    private readonly Button favoritesButton;
    private readonly Popup favoritesPopup;
    private readonly TextBlock groupCountLabel;
    private long searchStatusGeneration;
    // Leert die Suche, nur sichtbar, solange etwas im Suchfeld steht
    private readonly Button clearSearchButton = new() { Content = "✕", IsVisible = false };
    private Dictionary<string, List<string>> groups;
    private string? activeFavoriteGroup;

    public event Action<string>? SearchRequested;
    // Bei jeder Eingabe: Treffer live auf der Map hervorheben
    public event Action<string>? SearchTextChanged;
    // +1: nächster, -1: vorheriger Treffer der Suche
    public event Action<int>? SearchStepRequested;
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
    // Credits-Screen öffnen
    public event Action? AboutRequested;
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
        settings = new TopBarSettings(settingsButton);
        settings.ResetRequested += () => ResetRequested?.Invoke();
        settings.PreferencesChanged += (playOnClick, showNames, volume) => PreferencesChanged?.Invoke(playOnClick, showNames, volume);
        settings.ThemeSelected += theme => ThemeSelected?.Invoke(theme);
        settings.ColorByCategoryChanged += enabled => ColorByCategoryChanged?.Invoke(enabled);
        settings.MapImageChanged += (path, show) => MapImageChanged?.Invoke(path, show);
        settings.AboutRequested += () => AboutRequested?.Invoke();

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
        clearSearchButton.Click += (_, _) => ClearSearch();
        ToolTip.SetTip(clearSearchButton, "Clear the search (Esc in the search box)");
        searchInput.TextChanged += (_, _) =>
        {
            clearSearchButton.IsVisible = !string.IsNullOrEmpty(searchInput.Text);
            SearchTextChanged?.Invoke(searchInput.Text ?? string.Empty);
        };
        Avalonia.Automation.AutomationProperties.SetName(clearSearchButton, "Clear search");
        // Tunnel, weil die TextBox ↑/↓ sonst selbst verarbeitet (Cursor an den Anfang/das Ende)
        searchInput.AddHandler(KeyDownEvent, (_, args) =>
        {
            switch (args.Key)
            {
                case Avalonia.Input.Key.Up:
                    SearchStepRequested?.Invoke(-1);
                    break;
                case Avalonia.Input.Key.Escape when clearSearchButton.IsVisible:
                    ClearSearch();
                    break;
                case Avalonia.Input.Key.Enter:
                    // Spielt den nächsten Treffer (MainWindow)
                    SearchRequested?.Invoke(searchInput.Text ?? string.Empty);
                    break;
                case Avalonia.Input.Key.Down:
                    SearchStepRequested?.Invoke(1);
                    break;
                default:
                    return;
            }

            args.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);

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
            ColumnDefinitions = new ColumnDefinitions("*, Auto, Auto"),
            ColumnSpacing = 8,
            Children =
            {
                ThemeResources.Framed(searchInput),
                searchButton,
                clearSearchButton
            }
        };
        Grid.SetColumn(searchInput, 0);
        Grid.SetColumn(searchButton, 1);
        Grid.SetColumn(clearSearchButton, 2);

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
                settings.Popup,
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
        Grid.SetColumn(settings.Popup, 5);

        SetFavoriteGroups(favoriteGroups);
    }

    public void SetPreferences(bool playOnClick, bool showNames, int volume) =>
        settings.SetPreferences(playOnClick, showNames, volume);

    public void SetMapImage(string? path, bool show, string? errorMessage = null) =>
        settings.SetMapImage(path, show, errorMessage);

    public void SetColorByCategory(bool enabled) => settings.SetColorByCategory(enabled);

    public void SetTheme(string themeName) => settings.SetTheme(themeName);

    public void FocusSearch()
    {
        searchInput.Focus();
        searchInput.SelectAll();
    }

    // Ein leeres Suchfeld hebt die Hervorhebung auf (über SearchTextChanged)
    private void ClearSearch() => searchInput.Text = string.Empty;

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
