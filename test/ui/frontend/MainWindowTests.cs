using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia;
using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class MainWindowTests
{
    [Fact]
    public Task ConstructorCreatesExpectedFrontendContent() =>
        AvaloniaTestSession.Dispatch(() =>
    {
        var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
        var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
        var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
        try
        {
            Assert.IsType<MainScreen>(window.Content);
            Assert.Equal(WindowState.Maximized, window.WindowState);
        }
        finally
        {
            uiToDataControl.Writer.TryComplete();
            dataControlToUi.Writer.TryComplete();
        }
    });

    [Fact]
    public Task FavoriteGroupsExpanderSharesTheSearchRow() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var topBar = new TopBar(new Dictionary<string, List<string>>(), _ => { });
            var layout = Assert.IsType<Grid>(topBar.Child);

            Assert.IsType<Button>(layout.Children[2]);
            Assert.Equal(Grid.GetRow(layout.Children[0]), Grid.GetRow(layout.Children[2]));
            Assert.Equal("★ Favorites", Assert.IsType<Button>(layout.Children[2]).Content);
            Assert.False(Assert.IsType<Popup>(layout.Children[3]).IsOpen);
        });

    [Fact]
    public Task PlaybackIsOneCenteredIconToggle() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new RightSidebar();
            var scrollViewer = Assert.IsType<ScrollViewer>(sidebar.Child);
            var content = Assert.IsType<StackPanel>(scrollViewer.Content);
            var playbackRow = Assert.IsType<Grid>(content.Children[3]);
            var playbackButton = Assert.IsType<ToggleButton>(Assert.Single(playbackRow.Children));

            Assert.Equal(HorizontalAlignment.Center, playbackButton.HorizontalAlignment);
            Assert.False(playbackButton.IsEnabled);
        });

    [Fact]
    public Task NearestNeighbourCountUsesNonEditableDropdown() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new LeftSidebar(new UIState(), _ => { }, () => { });
            var content = Assert.IsType<StackPanel>(
                Assert.IsType<ScrollViewer>(sidebar.Child).Content);
            var selector = Assert.IsType<ComboBox>(content.Children[6]);
            var counts = Assert.IsType<List<uint>>(selector.ItemsSource);

            Assert.False(selector.IsEditable);
            Assert.Equal(Enumerable.Range(0, 101).Select(count => (uint)count), counts);
            Assert.Equal(5u, sidebar.NearestNeighboursCount);

            selector.SelectedItem = 42u;
            Assert.Equal(42u, sidebar.NearestNeighboursCount);
        });
}
