using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace _3SK.UI;

public sealed class TopBar : Border
{
    private readonly TextBox searchInput;
    private readonly TextBlock searchStatus;
    private readonly TextBox groupNameInput;
    private readonly StackPanel groupList;
    private readonly Button favoritesButton;
    private readonly Popup favoritesPopup;
    private readonly TextBlock groupCountLabel;
    private Dictionary<string, List<string>> groups;

    public event Action<string>? SearchRequested;

    public TopBar(Dictionary<string, List<string>> favoriteGroups, Action<string> addGroup)
    {
        groups = favoriteGroups;
        searchInput = new TextBox { PlaceholderText = "Search sample identifier", MinWidth = 220 };
        searchStatus = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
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
        void CreateGroup()
        {
            var name = groupNameInput.Text?.Trim();
            if (!string.IsNullOrEmpty(name))
            {
                addGroup(name);
                groupNameInput.Text = string.Empty;
            }
        }
        addGroupButton.Click += (_, _) => CreateGroup();
        groupNameInput.KeyDown += (_, args) =>
        {
            if (args.Key == Avalonia.Input.Key.Enter)
            {
                CreateGroup();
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
                Background = ThemeResources.GetBrush("SystemControlBackgroundAltMediumBrush"),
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
            ColumnDefinitions = new ColumnDefinitions("*, Auto, Auto"),
            ColumnSpacing = 12,
            Children =
            {
                searchArea,
                searchStatus,
                favoritesButton,
                favoritesPopup
            }
        };
        Grid.SetColumn(searchArea, 0);
        Grid.SetColumn(searchStatus, 1);
        Grid.SetColumn(favoritesButton, 2);
        Grid.SetColumn(favoritesPopup, 2);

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

    public Dictionary<string, List<string>> GetFavoriteGroups() =>
        groups.ToDictionary(
            group => group.Key,
            group => group.Value?.ToList() ?? new List<string>(),
            StringComparer.Ordinal);
}
