using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace _3SK.UI;

public sealed class TopBar : Border
{
    private readonly TextBox searchInput;
    private readonly TextBlock searchStatus;
    private readonly Button settingsButton;
    private readonly Popup settingsPopup;
    private readonly TextBox groupNameInput;
    private readonly StackPanel groupList;
    private readonly Button favoritesButton;
    private readonly Popup favoritesPopup;
    private readonly TextBlock groupCountLabel;
    private Dictionary<string, List<string>> groups;

    public event Action<string>? SearchRequested;
    public event Action<string>? FavoriteGroupRequested;

    public TopBar(Dictionary<string, List<string>> favoriteGroups)
    {
        groups = favoriteGroups;
        searchInput = new TextBox { PlaceholderText = "Search sample identifier", MinWidth = 220 };
        searchStatus = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        settingsButton = new Button
        {
            Content = "⚙",
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(settingsButton, "Settings");
        settingsPopup = new Popup
        {
            PlacementTarget = settingsButton,
            Placement = PlacementMode.Bottom,
            IsLightDismissEnabled = true,
            Child = new Border
            {
                Width = 240,
                Padding = new Thickness(16),
                Margin = new Thickness(0, 6, 0, 0),
                Background = ThemeResources.GetOpaqueSurfaceBrush(),
                BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Child = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "Settings",
                            FontSize = 16,
                            FontWeight = Avalonia.Media.FontWeight.SemiBold
                        },
                        new TextBlock
                        {
                            Text = "Settings will be available here later.",
                            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                            Foreground = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush")
                        }
                    }
                }
            }
        };
        settingsButton.Click += (_, _) => settingsPopup.IsOpen = !settingsPopup.IsOpen;
        groupNameInput = new TextBox { PlaceholderText = "e.g. Warm pads", MinWidth = 180 };
        groupList = new StackPanel { Spacing = 6 };
        groupCountLabel = new TextBlock
        {
            Foreground = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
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
            Placement = PlacementMode.Bottom,
            IsLightDismissEnabled = true,
            Child = new Border
            {
                Width = 320,
                MaxHeight = 440,
                Padding = new Thickness(16),
                Margin = new Thickness(0, 6, 0, 0),
                Background = ThemeResources.GetOpaqueSurfaceBrush(),
                BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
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
                                    FontSize = 16,
                                    FontWeight = Avalonia.Media.FontWeight.SemiBold
                                },
                                groupCountLabel
                            }
                        },
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
                            ColumnSpacing = 8,
                            Children = { groupNameInput, addGroupButton }
                        },
                        new Border
                        {
                            Height = 1,
                            Background = ThemeResources.GetBrush("SystemControlForegroundBaseLowBrush")
                        },
                        new ScrollViewer
                        {
                            MaxHeight = 280,
                            Content = groupList
                        }
                    }
                }
            }
        };
        Grid.SetColumn(addGroupButton, 1);
        favoritesButton.Click += (_, _) => favoritesPopup.IsOpen = !favoritesPopup.IsOpen;

        var searchArea = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children =
            {
                searchInput,
                searchButton
            }
        };
        Grid.SetColumn(searchInput, 0);
        Grid.SetColumn(searchButton, 1);

        Child = new Grid
        {
            Margin = new Thickness(12, 8),
            ColumnDefinitions = new ColumnDefinitions("Auto, *, Auto, Auto"),
            ColumnSpacing = 12,
            Children =
            {
                settingsButton,
                settingsPopup,
                searchArea,
                searchStatus,
                favoritesButton,
                favoritesPopup
            }
        };
        Grid.SetColumn(settingsButton, 0);
        Grid.SetColumn(settingsPopup, 0);
        Grid.SetColumn(searchArea, 1);
        Grid.SetColumn(searchStatus, 2);
        Grid.SetColumn(favoritesButton, 3);
        Grid.SetColumn(favoritesPopup, 3);

        SetFavoriteGroups(favoriteGroups);
    }

    public void SetSearchResult(string message) => searchStatus.Text = message;

    public void SetFavoriteGroups(Dictionary<string, List<string>> favoriteGroups)
    {
        groups = favoriteGroups;
        groupList.Children.Clear();
        groupCountLabel.Text = $"{groups.Count} {(groups.Count == 1 ? "group" : "groups")}";
        if (groups.Count == 0)
        {
            groupList.Children.Add(new TextBlock
            {
                Text = "No groups yet. Create one above to start organizing samples.",
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                Foreground = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
                Margin = new Thickness(0, 4)
            });
            return;
        }

        foreach (var group in groups.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
        {
            var sampleCount = group.Value?.Count ?? 0;
            var groupCardContent = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*, Auto"),
                Children =
                {
                    new TextBlock
                    {
                        Text = group.Key,
                        FontWeight = Avalonia.Media.FontWeight.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center
                    },
                    new TextBlock
                    {
                        Text = $"{sampleCount} {(sampleCount == 1 ? "sample" : "samples")}",
                        Foreground = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            };
            Grid.SetColumn(groupCardContent.Children[1], 1);
            groupList.Children.Add(new Border
            {
                Padding = new Thickness(10, 8),
                CornerRadius = new CornerRadius(6),
                Background = ThemeResources.GetBrush("SystemControlBackgroundAltMediumBrush"),
                Child = groupCardContent
            });
        }
    }

}
