using Avalonia.LogicalTree;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Interactivity;
using System.Threading.Channels;
using _3SK.ANALYSIS;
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
    public Task FavoriteGroupFiltersCanBeClearedAndFavoritesNeedConfirmationToDelete() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var topBar = new TopBar(new Dictionary<string, List<string>>
            {
                ["Hi-Hats"] = [@"C:\samples\hat.wav"]
            });
            var popup = Assert.IsType<Popup>(Assert.IsType<Grid>(topBar.Child).Children[5]);
            var popupContent = Assert.IsType<StackPanel>(Assert.IsType<Border>(popup.Child).Child);
            var groupList = Assert.IsType<StackPanel>(
                Assert.IsType<ScrollViewer>(popupContent.Children[3]).Content);
            var clearButton = Assert.IsType<Button>(popupContent.Children[4]);
            var confirmation = Assert.IsType<StackPanel>(popupContent.Children[5]);
            string? filteredGroup = "unexpected";
            var clearRequested = false;
            topBar.FavoriteGroupFilterRequested += groupName => filteredGroup = groupName;
            topBar.ClearFavoritesRequested += () => clearRequested = true;

            Assert.IsType<Button>(groupList.Children[1])
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("Hi-Hats", filteredGroup);
            topBar.SetActiveFavoriteGroup("Hi-Hats");
            Assert.Equal("★ Hi-Hats", Assert.IsType<Button>(Assert.IsType<Grid>(topBar.Child).Children[4]).Content);

            Assert.IsType<Button>(groupList.Children[0])
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Null(filteredGroup);

            clearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(confirmation.IsVisible);
            Assert.False(clearRequested);
            var confirmationButtons = Assert.IsType<StackPanel>(confirmation.Children[1]);
            Assert.IsType<Button>(confirmationButtons.Children[0])
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(clearRequested);
        });

    [Fact]
    public Task SettingsButtonOpensDefaultResetOption() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var topBar = new TopBar(new Dictionary<string, List<string>>());
            var topBarContent = Assert.IsType<Grid>(topBar.Child);
            var settingsButton = Assert.IsType<Button>(topBarContent.Children[0]);
            var popup = Assert.IsType<Popup>(topBarContent.Children[1]);
            var popupContent = Assert.IsType<StackPanel>(Assert.IsType<Border>(popup.Child).Child);
            var resetButton = Assert.Single(popupContent.Children.OfType<Button>(),
                button => Equals(button.Content, "Restore defaults"));
            var resetRequested = false;
            var clearFavoritesRequested = false;
            topBar.ResetRequested += () => resetRequested = true;
            topBar.ClearFavoritesRequested += () => clearFavoritesRequested = true;

            Assert.Equal("⚙", settingsButton.Content);
            Assert.False(popup.IsOpen);
            Assert.Equal("Settings", Assert.IsType<TextBlock>(popupContent.Children[0]).Text);
            Assert.Equal("Restore defaults", resetButton.Content);

            settingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(popup.IsOpen);
            resetButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(resetRequested);
            Assert.False(clearFavoritesRequested);
            Assert.False(popup.IsOpen);
        });

    [Fact]
    public Task SelectedSampleCanBeAddedToFavoriteGroup() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new RightSidebar();
            var content = Assert.IsType<StackPanel>(
                Assert.IsType<ScrollViewer>(sidebar.Child).Content);
            var groupSelector = Assert.IsType<ComboBox>(content.Children[9]);
            var addButton = Assert.IsType<Button>(content.Children[10]);
            var groups = new Dictionary<string, List<string>> { ["Drums"] = new() };
            string? requestedGroup = null;
            sidebar.FavoriteSampleRequested += groupName => requestedGroup = groupName;

            sidebar.SetFavoriteGroups(groups);
            Assert.False(addButton.IsEnabled);
            sidebar.SetSelectedSample(new global::_3SK.DATA_CONTROL.FileIdentifier
            {
                FullPath = @"C:\samples\kick.wav"
            });
            Assert.True(addButton.IsEnabled);
            Assert.Equal("Drums", groupSelector.SelectedItem);

            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal("Drums", requestedGroup);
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
    public Task NearestNeighbourCountAcceptsWholeNumbersAndHasSpinnerButtons() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new NeighbourCountInput(5);
            var input = Assert.Single(sidebar.GetLogicalDescendants().OfType<NumericUpDown>());

            Assert.False(input.IsReadOnly);
            Assert.True(input.ShowButtonSpinner);
            Assert.True(input.AllowSpin);
            Assert.Equal(1m, input.Increment);
            Assert.Equal(5u, sidebar.Count);

            input.Text = "42";
            Assert.Equal(42u, sidebar.Count);
            input.Value = 42;
            input.Text = "";
            Assert.Equal(42u, sidebar.Count);

            sidebar.SetCount(120);
            Assert.Equal(120u, sidebar.Count);
        });

    [Fact]
    public Task ChangingNeighbourCountTakesEffectWithoutUpdateButton() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new NeighbourCountInput(5);
            var input = Assert.Single(sidebar.GetLogicalDescendants().OfType<NumericUpDown>());
            var changes = new List<uint>();
            sidebar.CountChanged += changes.Add;

            input.Value = 7;
            // Setzen von außen (gespeicherter Zustand, Restore defaults) meldet keine Änderung
            sidebar.SetCount(3);

            Assert.Equal([7u], changes);
            Assert.Equal(3u, sidebar.Count);
        });

    [Fact]
    public Task ResetWeightsRestoresEveryFeature() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var weights = new VisualisationWeights(new Dictionary<string, double>
            {
                ["ShortTimeFourierTransform"] = 0.25,
                ["Saved custom feature"] = 3.0
            });
            var sidebar = new LeftSidebar(weights);
            var reset = Assert.Single(sidebar.GetLogicalDescendants().OfType<Button>(),
                button => Equals(button.Content, "Reset weights"));
            var changes = new List<VisualisationWeights>();
            sidebar.WeightsChanged += changes.Add;

            reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var currentWeights = sidebar.GetWeights().FeatureWeights;
            Assert.All(currentWeights.Values, weight => Assert.Equal(1.0, weight));
            Assert.Equal(1.0, currentWeights["Saved custom feature"]);
            Assert.All(Assert.Single(changes).FeatureWeights.Values, weight => Assert.Equal(1.0, weight));
        });

    // Wird der letzte angehakte Dateityp abgewählt, springt der Filter auf den anderen und sagt das in Rot darunter
    [Fact]
    public Task UncheckingTheLastFileTypeSwitchesToTheOtherAndExplainsWhy() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new LeftSidebar(new VisualisationWeights());
            sidebar.SetSampleTypeFilterAvailable(true);
            sidebar.SetSampleTypeChoice(showWav: false, showMp3: true);
            var mp3 = Assert.Single(sidebar.GetLogicalDescendants().OfType<CheckBox>(), box => Equals(box.Content, "MP3"));
            TextBlock Hint() => Assert.Single(sidebar.GetLogicalDescendants().OfType<TextBlock>(),
                text => text.Text?.StartsWith("At least one file type") == true);

            // Ein echter Klick schaltet erst um und löst dann Click aus
            mp3.IsChecked = false;
            mp3.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal((true, false), sidebar.SampleTypeChoice);
            Assert.True(Hint().IsVisible);
            Assert.Contains("WAV was switched on", Hint().Text);

            var update = Assert.Single(sidebar.GetLogicalDescendants().OfType<Button>(),
                button => Equals(button.Content, "Update visualization"));
            update.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(Hint().IsVisible);

            // Jetzt ist WAV der letzte angehakte Typ
            var wav = Assert.Single(sidebar.GetLogicalDescendants().OfType<CheckBox>(), box => Equals(box.Content, "WAV"));
            wav.IsChecked = false;
            wav.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal((false, true), sidebar.SampleTypeChoice);
            Assert.True(Hint().IsVisible);
            wav.IsChecked = true;
            wav.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal((true, true), sidebar.SampleTypeChoice);
            Assert.False(Hint().IsVisible);
        });

    [Fact]
    public Task UpdateButtonStaysVisibleWhenFeatureWeightsNeedScrolling() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var sidebar = new LeftSidebar(new VisualisationWeights());
            var window = new Window { Width = 180, Height = 240, Content = sidebar };
            window.Show();
            try
            {
                var scroll = Assert.Single(sidebar.GetLogicalDescendants().OfType<ScrollViewer>());
                var update = Assert.Single(sidebar.GetLogicalDescendants().OfType<Button>(),
                    button => Equals(button.Content, "Update visualization"));

                Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
                Assert.DoesNotContain(scroll, update.GetLogicalAncestors());
                Assert.Contains("Flat", update.Classes);
                var buttonBottom = update.TranslatePoint(new Point(0, update.Bounds.Height), sidebar);
                Assert.NotNull(buttonBottom);
                Assert.InRange(buttonBottom.Value.Y, 1, sidebar.Bounds.Height);
            }
            finally
            {
                window.Close();
            }
        });

    [Fact]
    public Task UpdateButtonSendsEnteredCountAndFeatureWeights() =>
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
                var sidebarControls = sidebar.GetLogicalDescendants().ToArray();
                var input = Assert.Single(sidebarControls.OfType<NumericUpDown>());
                input.Text = "42";
                var features = sidebarControls.OfType<FeatureControl>().ToArray();
                Assert.Equal(FeatureTemplate.AnalysisQueue.Count, features.Length);
                Assert.All(features, feature => Assert.Equal(1d, feature.Weight));
                var amplitude = Assert.Single(features,
                    feature => feature.FeatureName == nameof(AmplitudeProfileDiscretization));
                amplitude.GetLogicalDescendants().OfType<Slider>().Single().Value = 0;

                Assert.True(uiToDataControl.Reader.TryRead(out _));
                Assert.True(uiToDataControl.Reader.TryRead(out _));
                Assert.Single(sidebarControls.OfType<Button>(), button => Equals(button.Content, "Update visualization"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(uiToDataControl.Reader.TryRead(out var request));
                var update = Assert.IsType<RequestPlotUpdate>(request);
                Assert.Equal(42u, update.NearestNeighboursCount);
                Assert.Equal(0d, update.Weights.FeatureWeights[nameof(AmplitudeProfileDiscretization)]);
                Assert.Equal(1d, update.Weights.FeatureWeights[nameof(DominantPitchDetection)]);
                Assert.True(screen.IsLoading);
                var overlay = Assert.IsType<Border>(layout.Children[^1]);
                Assert.True(overlay.GetLogicalDescendants().OfType<ProgressBar>().Single().IsIndeterminate);
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });

    // Beim Ordnerwechsel: Ladebalken über dem Hauptbereich, TopBar und Seitenleisten sind gesperrt
    [Fact]
    public Task LoadingOverlayBlocksInteractionUntilHidden() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var screen = new MainScreen(new UIState());
            var topBar = Assert.IsType<TopBar>(Assert.IsType<DockPanel>(screen.Content).Children[0]);
            var layout = Assert.IsType<Grid>(Assert.IsType<DockPanel>(screen.Content).Children[1]);
            var sidebar = Assert.IsType<LeftSidebar>(layout.Children[0]);
            var overlay = Assert.IsType<Border>(layout.Children[^1]);
            Assert.False(overlay.IsVisible);

            screen.ShowLoading("Analysing samples ...", 3, 10);

            Assert.True(screen.IsLoading);
            Assert.True(overlay.IsVisible);
            Assert.Equal(layout.ColumnDefinitions.Count, Grid.GetColumnSpan(overlay));
            Assert.False(topBar.IsEnabled);
            Assert.False(sidebar.IsEnabled);
            var bar = overlay.GetLogicalDescendants().OfType<ProgressBar>().Single();
            Assert.False(bar.IsIndeterminate);
            Assert.Equal(3, bar.Value);
            Assert.Equal(10, bar.Maximum);

            // Gesamtzahl unbekannt: Balken läuft durch
            screen.ShowLoading("Searching for samples ...");
            Assert.True(bar.IsIndeterminate);

            screen.HideLoading();

            Assert.False(screen.IsLoading);
            Assert.True(topBar.IsEnabled);
            Assert.True(sidebar.IsEnabled);
        });
}
