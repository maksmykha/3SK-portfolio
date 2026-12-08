using System.Threading.Channels;
using Avalonia.LogicalTree;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using _3SK.ANALYSIS;
using _3SK.CONTRACTS;
using _3SK.UI;
using Xunit;
using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace TESTS._3SK.UI.BACKEND;

[Collection("Avalonia UI")]
public sealed class MainWindowTests
{
    [Fact]
    public Task ConstructorCreatesMainScreen() =>
        AvaloniaTestSession.Dispatch(() =>
    {
        var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
        var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
        var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
        try
        {
            Assert.Equal("SimpleSampleSeaKing", window.Title);
            Assert.IsType<MainScreen>(window.Content);
            Assert.True(uiToDataControl.Reader.TryRead(out var request));
            Assert.IsType<RequestSampleRoot>(request);
            Assert.True(uiToDataControl.Reader.TryRead(out request));
            Assert.IsType<RequestUIState>(request);
        }
        finally
        {
            uiToDataControl.Writer.TryComplete();
            dataControlToUi.Writer.TryComplete();
        }
    });

    [Fact]
    public Task ClosingWindowSendsCurrentUIStateToDataControl() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            try
            {
                Assert.True(uiToDataControl.Reader.TryRead(out _));
                Assert.True(uiToDataControl.Reader.TryRead(out _));

                var screen = Assert.IsType<MainScreen>(window.Content);
                var dock = Assert.IsType<DockPanel>(screen.Content);
                var layout = Assert.IsType<Grid>(dock.Children[1]);
                var sidebar = Assert.IsType<LeftSidebar>(layout.Children[0]);
                var content = Assert.IsType<StackPanel>(
                    Assert.IsType<ScrollViewer>(sidebar.Child).Content);
                var savedWeights = new VisualisationWeights(new Dictionary<string, double>
                {
                    [nameof(DominantPitchDetection)] = 4
                });
                sidebar.ApplyState(savedWeights, 5);
                var pitches = Assert.Single(content.GetLogicalDescendants().OfType<FeatureControl>(),
                    feature => feature.FeatureName == nameof(DominantPitchDetection));
                Assert.Equal(4d, pitches.Weight);
                Assert.Single(content.Children.OfType<NumericUpDown>()).Text = "42";
                Assert.Single(content.Children.OfType<Button>())
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(uiToDataControl.Reader.TryRead(out var updateRequest));
                Assert.Equal(42u, Assert.IsType<RequestPlotUpdate>(updateRequest).NearestNeighboursCount);

                window.Close();

                Assert.True(uiToDataControl.Reader.TryRead(out var saveRequest));
                var savedState = Assert.IsType<SaveUIState>(saveRequest).UIState;
                Assert.Equal(42u, savedState.NearestNeighboursCount);
                Assert.Equal(4d, savedState.VisualisationWeights.FeatureWeights[nameof(DominantPitchDetection)]);
                Assert.Equal(260, savedState.LeftSidebarWidth);
                Assert.Equal(280, savedState.RightSidebarWidth);
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });

    [Fact]
    public Task SettingsButtonRestoresAndPersistsDefaultState() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            try
            {
                Assert.True(uiToDataControl.Reader.TryRead(out _));
                Assert.True(uiToDataControl.Reader.TryRead(out _));
                var screen = Assert.IsType<MainScreen>(window.Content);
                var topBar = Assert.IsType<TopBar>(
                    Assert.IsType<DockPanel>(screen.Content).Children[0]);
                var topBarGrid = Assert.IsType<Grid>(topBar.Child);
                var settingsButton = Assert.IsType<Button>(topBarGrid.Children[0]);
                var popup = Assert.IsType<Popup>(topBarGrid.Children[1]);
                var resetButton = Assert.IsType<Button>(
                    Assert.IsType<StackPanel>(Assert.IsType<Border>(popup.Child).Child).Children[2]);

                settingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                resetButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(uiToDataControl.Reader.TryRead(out var saveRequest));
                var savedState = Assert.IsType<SaveUIState>(saveRequest).UIState;
                Assert.Equal(5u, savedState.NearestNeighboursCount);
                Assert.Empty(savedState.FavoriteGroups);
                Assert.Equal(FeatureTemplate.AnalysisQueue.Length, savedState.VisualisationWeights.FeatureWeights.Count);
                Assert.All(savedState.VisualisationWeights.FeatureWeights.Values, weight => Assert.Equal(1d, weight));
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });

}
