using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class TopBarAndSidebarLayoutTests
{
    // Bei kleinem Fenster (Mindestbreite 900) dürfen sich Logo, Suche und Knöpfe nicht überlappen
    [Theory]
    [InlineData(900, false)]
    [InlineData(1400, true)]
    public Task TopBarElementsDoNotOverlapInSmallWindows(double width, bool showsWordmarkText) =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var topBar = new TopBar(new Dictionary<string, List<string>>());
            var window = new Window { Width = width, Height = 200, Content = topBar };
            window.Show();
            try
            {
                var grid = Assert.IsType<Grid>(topBar.Child);
                // Reihenfolge von links nach rechts: Logo, Suche, Favoriten, Duplikate, Einstellungen
                Control[] row = [grid.Children[7], grid.Children[2], grid.Children[4], grid.Children[6], grid.Children[0]];
                for (var i = 1; i < row.Length; i++)
                {
                    Assert.True(row[i - 1].Bounds.Right <= row[i].Bounds.Left,
                        $"{row[i - 1].GetType().Name} overlaps {row[i].GetType().Name} at width {width}");
                }

                Assert.True(row[^1].Bounds.Right <= grid.Bounds.Width);
                var wordmarkText = Assert.Single(grid.Children[7].GetLogicalDescendants().OfType<TextBlock>(),
                    text => text.Text == "SimpleSampleSeaKing");
                Assert.Equal(showsWordmarkText, wordmarkText.IsVisible);
            }
            finally
            {
                window.Close();
            }
        });

    [Fact]
    public Task FavoriteGroupCardsKeepNameAndCountApart() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var topBar = new TopBar(new Dictionary<string, List<string>> { ["Warm pads"] = [@"C:\samples\pad.wav"] });
            var popup = Assert.IsType<Popup>(Assert.IsType<Grid>(topBar.Child).Children[5]);
            var popupContent = Assert.IsType<StackPanel>(Assert.IsType<Border>(popup.Child).Child);
            var groupList = Assert.IsType<StackPanel>(Assert.IsType<ScrollViewer>(popupContent.Children[3]).Content);
            var card = Assert.IsType<Button>(groupList.Children[1]);
            var content = Assert.IsType<Grid>(card.Content);

            // Ohne Stretch wird die Grid nur so breit wie ihr Inhalt, und "1 sample" klebt am Namen
            Assert.Equal(HorizontalAlignment.Stretch, card.HorizontalContentAlignment);
            Assert.True(content.ColumnSpacing > 0);
            Assert.Equal("Warm pads", Assert.IsType<TextBlock>(content.Children[0]).Text);
            Assert.Equal("1 sample", Assert.IsType<TextBlock>(content.Children[1]).Text);
        });

    [Fact]
    public Task NeighbourCountIsInTheSidebarNotTheSettings() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var screen = new MainScreen(new UIState { NearestNeighboursCount = 7 });
            var sidebar = Assert.Single(screen.GetLogicalDescendants().OfType<LeftSidebar>());
            var topBar = Assert.Single(screen.GetLogicalDescendants().OfType<TopBar>());

            Assert.Single(sidebar.GetLogicalDescendants().OfType<NeighbourCountInput>());
            Assert.Empty(topBar.GetLogicalDescendants().OfType<NeighbourCountInput>());
            Assert.Equal(7u, screen.NearestNeighboursCount);
            screen.SetNearestNeighboursCount(3);
            Assert.Equal(3u, sidebar.NearestNeighboursCount);
        });

    [Fact]
    public Task SidebarShowsOnlyTheFolderNameWithCopyButton() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new LeftSidebar(new VisualisationWeights());
            var path = Path.Combine(Path.GetTempPath(), "Samples", "Drums", "Kicks");
            var copy = Assert.Single(sidebar.GetLogicalDescendants().OfType<Button>(),
                button => Equals(button.Content, "Copy"));
            Assert.False(copy.IsEnabled);

            sidebar.SetSampleRoot(path);

            var texts = sidebar.GetLogicalDescendants().OfType<TextBlock>().ToArray();
            var folderName = Assert.Single(texts, text => text.Text == "Kicks");
            Assert.Equal(path, ToolTip.GetTip(folderName));
            Assert.DoesNotContain(texts, text => text.Text == path);
            Assert.True(copy.IsEnabled);
            Assert.Single(sidebar.GetLogicalDescendants().OfType<Button>(), button => Equals(button.Content, "Browse"));
        });

    // Auch mit abschließendem Trenner ist der kurze Name der letzte Ordner
    [Fact]
    public void ShortNameIsTheLastFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "Samples", "Drums");
        Assert.Equal("Drums", PathInputField.ShortName(folder));
        Assert.Equal("Drums", PathInputField.ShortName(folder + Path.DirectorySeparatorChar));
    }

    [Fact]
    public Task KeyboardShortcutsAreACollapsedListInTheSettings() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var topBar = new TopBar(new Dictionary<string, List<string>>());
            var popup = Assert.IsType<Popup>(Assert.IsType<Grid>(topBar.Child).Children[1]);
            var expander = Assert.Single(popup.GetLogicalDescendants().OfType<Expander>(),
                item => Equals(item.Header, "Keyboard shortcuts"));

            Assert.False(expander.IsExpanded);
            var texts = expander.GetLogicalDescendants().OfType<TextBlock>().ToArray();
            Assert.Contains(texts, text => text.Text == "Next neighbour, after the last one back to the start");
            // Jede Taste als eigenes Kästchen mit eigener Textfarbe, damit sie in jedem Theme lesbar ist
            foreach (var key in new[] { "→", "↓", "Ctrl", "F", "Space" })
            {
                var keyTexts = texts.Where(text => text.Text == key).ToArray();
                Assert.NotEmpty(keyTexts);
                Assert.All(keyTexts, keyText =>
                {
                    Assert.NotNull(keyText.Foreground);
                    Assert.IsType<Border>(keyText.Parent);
                });
            }
            // "F" allein und in Strg+F
            Assert.Equal(2, texts.Count(text => text.Text == "F"));
        });
}
