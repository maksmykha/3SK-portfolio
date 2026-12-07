using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Interactivity;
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
            var topBar = new TopBar(new Dictionary<string, List<string>>());
            var topBarContent = Assert.IsType<Grid>(topBar.Child);

            Assert.IsType<Button>(topBarContent.Children[4]);

            Assert.Equal(Grid.GetRow(topBarContent.Children[2]), Grid.GetRow(topBarContent.Children[4]));
            Assert.Equal("★ Favorites", Assert.IsType<Button>(topBarContent.Children[4]).Content);
            var popup = Assert.IsType<Popup>(topBarContent.Children[5]);
            Assert.False(popup.IsOpen);
            var popupBorder = Assert.IsType<Border>(popup.Child);
            var popupBackground = Assert.IsType<Avalonia.Media.SolidColorBrush>(popupBorder.Background);
            Assert.Equal(255, popupBackground.Color.A);
        });

    [Fact]
    public Task SettingsButtonAtLeftOpensPlaceholderPopup() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var topBar = new TopBar(new Dictionary<string, List<string>>());
            var topBarContent = Assert.IsType<Grid>(topBar.Child);
            var settingsButton = Assert.IsType<Button>(topBarContent.Children[0]);
            var popup = Assert.IsType<Popup>(topBarContent.Children[1]);
            var popupContent = Assert.IsType<StackPanel>(Assert.IsType<Border>(popup.Child).Child);

            Assert.Equal("⚙", settingsButton.Content);
            Assert.False(popup.IsOpen);
            Assert.Equal("Settings", Assert.IsType<TextBlock>(popupContent.Children[0]).Text);
            Assert.Equal(
                "Settings will be available here later.",
                Assert.IsType<TextBlock>(popupContent.Children[1]).Text);

            settingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.True(popup.IsOpen);
        });

    [Fact]
    public Task PlaybackIsOneCenteredIconToggle() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new RightSidebar();
            var scrollViewer = Assert.IsType<ScrollViewer>(sidebar.Child);
            var content = Assert.IsType<StackPanel>(scrollViewer.Content);
            var playbackRow = Assert.IsType<Grid>(content.Children[4]);
            var playbackButton = Assert.IsType<ToggleButton>(Assert.Single(playbackRow.Children));

            Assert.Equal(HorizontalAlignment.Center, playbackButton.HorizontalAlignment);
            Assert.False(playbackButton.IsEnabled);
        });

    [Fact]
    public Task NearestNeighbourCountUsesNonEditableDropdown() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new LeftSidebar(new VisualisationWeights(), 5);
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

    [Fact]
    public Task UpdateButtonIsHandledByBackendAndSendsSelectedCount() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            try
            {
                var screen = Assert.IsType<MainScreen>(window.Content);
                var dock = Assert.IsType<DockPanel>(screen.Content);
                var layout = Assert.IsType<Grid>(dock.Children[1]);
                var sidebar = Assert.IsType<LeftSidebar>(layout.Children[0]);
                var content = Assert.IsType<StackPanel>(
                    Assert.IsType<ScrollViewer>(sidebar.Child).Content);
                var selector = Assert.IsType<ComboBox>(content.Children[6]);
                selector.SelectedItem = 42u;

                Assert.True(uiToDataControl.Reader.TryRead(out _));
                Assert.True(uiToDataControl.Reader.TryRead(out _));
                Assert.IsType<Button>(content.Children[7])
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(uiToDataControl.Reader.TryRead(out var request));
                var update = Assert.IsType<RequestPlotUpdate>(request);
                Assert.Equal(42u, update.NearestNeighboursCount);
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });
}
