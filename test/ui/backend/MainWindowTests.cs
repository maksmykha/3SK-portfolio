using System.Threading.Channels;
using Avalonia.LogicalTree;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using _3SK.ANALYSIS;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using _3SK.UI;
using ScottPlot.Avalonia;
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
                var savedWeights = new VisualisationWeights(new Dictionary<string, double>
                {
                    [nameof(DominantPitchDetection)] = 4
                });
                sidebar.ApplyState(savedWeights, 5);
                var sidebarControls = sidebar.GetLogicalDescendants().ToArray();
                var pitches = Assert.Single(sidebarControls.OfType<FeatureControl>(),
                    feature => feature.FeatureName == nameof(DominantPitchDetection));
                Assert.Equal(4d, pitches.Weight);
                Assert.Single(sidebarControls.OfType<NumericUpDown>()).Text = "42";
                Assert.Single(sidebarControls.OfType<Button>(), button => Equals(button.Content, "Update visualization"))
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
                var dock = Assert.IsType<DockPanel>(screen.Content);
                var layout = Assert.IsType<Grid>(dock.Children[1]);
                var centerArea = Assert.Single(layout.Children.OfType<CenterArea2DPlot>());
                var plot = Assert.Single(Assert.IsType<Grid>(centerArea.Child).Children.OfType<AvaPlot>()).Plot;
                var sample = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "sample.wav") };
                screen.UpdatePlot(new() { [sample] = (0, 0) }, new());
                Assert.Equal(2, plot.GetPlottables().Count());
                var initialLimits = plot.Axes.GetLimits();
                var topBar = Assert.IsType<TopBar>(dock.Children[0]);
                var topBarGrid = Assert.IsType<Grid>(topBar.Child);
                var settingsButton = Assert.IsType<Button>(topBarGrid.Children[0]);
                var popup = Assert.IsType<Popup>(topBarGrid.Children[1]);
                var options = Assert.IsType<StackPanel>(Assert.IsType<Border>(popup.Child).Child);
                var playOnClick = Assert.Single(options.Children.OfType<CheckBox>(),
                    option => Equals(option.Content, "Play samples on click"));
                var showNames = Assert.Single(options.Children.OfType<CheckBox>(),
                    option => Equals(option.Content, "Show sample names on map"));
                var previewVolume = Assert.Single(options.GetLogicalDescendants().OfType<Slider>());
                var resetButton = Assert.Single(options.Children.OfType<Button>(),
                    button => Equals(button.Content, "Restore defaults"));

                settingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(playOnClick.IsChecked);
                Assert.True(showNames.IsChecked);
                Assert.Equal(100d, previewVolume.Value);
                Assert.Equal(0d, previewVolume.Minimum);
                Assert.Equal(100d, previewVolume.Maximum);

                playOnClick.IsChecked = false;
                playOnClick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(uiToDataControl.Reader.TryRead(out var playRequest));
                Assert.False(Assert.IsType<SaveUIState>(playRequest).UIState.PlaySamplesOnClick);

                showNames.IsChecked = false;
                showNames.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(uiToDataControl.Reader.TryRead(out var namesRequest));
                var preferences = Assert.IsType<SaveUIState>(namesRequest).UIState;
                Assert.False(preferences.PlaySamplesOnClick);
                Assert.False(preferences.ShowSampleNames);
                Assert.Single(plot.GetPlottables());
                Assert.Equal(initialLimits, plot.Axes.GetLimits());

                previewVolume.RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragStartedEvent });
                previewVolume.Value = 60;
                previewVolume.Value = 35;
                Assert.Contains(options.GetLogicalDescendants().OfType<TextBlock>(), label => label.Text == "35%");
                Assert.False(uiToDataControl.Reader.TryRead(out _));
                previewVolume.RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragCompletedEvent });
                Assert.True(uiToDataControl.Reader.TryRead(out var volumeRequest));
                Assert.Equal(35, Assert.IsType<SaveUIState>(volumeRequest).UIState.PreviewVolume);

                previewVolume.Value = 0;
                Assert.True(uiToDataControl.Reader.TryRead(out var mutedRequest));
                Assert.Equal(0, Assert.IsType<SaveUIState>(mutedRequest).UIState.PreviewVolume);

                resetButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(uiToDataControl.Reader.TryRead(out var saveRequest));
                var savedState = Assert.IsType<SaveUIState>(saveRequest).UIState;
                Assert.True(savedState.PlaySamplesOnClick);
                Assert.True(savedState.ShowSampleNames);
                Assert.Equal(100, savedState.PreviewVolume);
                Assert.True(playOnClick.IsChecked);
                Assert.True(showNames.IsChecked);
                Assert.Equal(100d, previewVolume.Value);
                Assert.False(uiToDataControl.Reader.TryRead(out _));
                Assert.Equal(5u, savedState.NearestNeighboursCount);
                Assert.Empty(savedState.FavoriteGroups);
                Assert.Equal(FeatureTemplate.AnalysisQueue.Count, savedState.VisualisationWeights.FeatureWeights.Count);
                Assert.All(savedState.VisualisationWeights.FeatureWeights.Values, weight => Assert.Equal(1d, weight));
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });


    // Ein Theme aus den Einstellungen wirkt sofort auf die ganze UI und wird im UIState gespeichert;
    // ein gespeichertes Theme wird beim Laden übernommen, "Restore defaults" behält es
    [Fact]
    public Task SelectedThemeIsAppliedAndSaved() =>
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
                var topBar = Assert.IsType<TopBar>(Assert.IsType<DockPanel>(screen.Content).Children[0]);
                var themeSelector = Assert.Single(topBar.GetLogicalDescendants().OfType<ComboBox>(),
                    combo => Avalonia.Automation.AutomationProperties.GetName(combo) == "Theme");
                var windowForeground = Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(window.Foreground);
                Assert.Equal("Water", themeSelector.SelectedItem);
                // Angezeigt, damit die Map wie in der App auf Theme-Wechsel reagiert
                window.Show();
                var map = Assert.Single(window.GetLogicalDescendants().OfType<CenterArea2DPlot>());
                Assert.Equal(new Avalonia.CornerRadius(10), map.CornerRadius);

                // Lydias Legacy ist eckig, alle anderen Themes behalten ihre Rundungen
                themeSelector.SelectedItem = "Lydias Legacy";
                Assert.Equal(new Avalonia.CornerRadius(0), map.CornerRadius);
                Assert.True(uiToDataControl.Reader.TryRead(out _));

                themeSelector.SelectedItem = "Light mode";
                Assert.Equal(new Avalonia.CornerRadius(10), map.CornerRadius);

                // Derselbe Brush hat jetzt die dunkle Schrift des Light Mode, die UI wird nicht neu gebaut
                Assert.Equal(Avalonia.Media.Color.Parse("#141A21"), windowForeground.Color);
                Assert.Equal(Avalonia.Styling.ThemeVariant.Light, Avalonia.Application.Current!.RequestedThemeVariant);
                Assert.True(uiToDataControl.Reader.TryRead(out var saveRequest));
                Assert.Equal("Light mode", Assert.IsType<SaveUIState>(saveRequest).UIState.Theme);

                window.GetType().GetMethod("ApplyMessage", System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Instance)!
                    .Invoke(window, [new SendUIState(new UIState { Theme = "Halloween" })]);
                Assert.Equal("Halloween", themeSelector.SelectedItem);
                Assert.Equal(Avalonia.Media.Color.Parse("#FBF1FF"), windowForeground.Color);

                var resetButton = Assert.Single(topBar.GetLogicalDescendants().OfType<Button>(),
                    button => Equals(button.Content, "Restore defaults"));
                resetButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal("Halloween", themeSelector.SelectedItem);
                Assert.Equal(Avalonia.Media.Color.Parse("#FBF1FF"), windowForeground.Color);

                // Das Theme gilt für die ganze App, andere Tests erwarten das Standard-Theme
                themeSelector.SelectedItem = "Water";
                Assert.Equal(Avalonia.Media.Color.Parse("#EEF6FA"), windowForeground.Color);
            }
            finally
            {
                window.Close();
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });

    // Ein eigenes Bild liegt hinter den Punkten der Map, lässt sich ausschalten und wird im UIState gespeichert;
    // eine fehlende Datei zeigt einen Hinweis statt abzustürzen
    [Fact]
    public Task MapImageIsShownSwitchedOffAndSaved() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var image = Path.Combine(Path.GetTempPath(), $"3sk-map-{Guid.NewGuid():N}.png");
            // Eine verschobene oder gelöschte Bilddatei; die Headless-Plattform der Tests dekodiert keine
            // echten Bilder, deshalb steht eine fehlende Datei für "nicht lesbar"
            var missing = Path.Combine(Path.GetTempPath(), $"3sk-map-{Guid.NewGuid():N}.png");
            // 1x1-Pixel-PNG
            File.WriteAllBytes(image, Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            void Receive(IDataControl2UI message) => window.GetType()
                .GetMethod("ApplyMessage", System.Reflection.BindingFlags.NonPublic
                                           | System.Reflection.BindingFlags.Instance)!
                .Invoke(window, [message]);
            try
            {
                Assert.True(uiToDataControl.Reader.TryRead(out _));
                Assert.True(uiToDataControl.Reader.TryRead(out _));
                var map = Assert.Single(window.GetLogicalDescendants().OfType<CenterArea2DPlot>());
                var topBar = Assert.Single(window.GetLogicalDescendants().OfType<TopBar>());
                var toggle = Assert.Single(topBar.GetLogicalDescendants().OfType<CheckBox>(),
                    box => Equals(box.Content, "Show image behind the map"));
                Assert.IsNotType<Avalonia.Media.ImageBrush>(map.Background);
                Assert.False(toggle.IsEnabled);

                Receive(new SendUIState(new UIState { MapImagePath = image, ShowMapImage = true }));
                Assert.IsType<Avalonia.Media.ImageBrush>(map.Background);
                Assert.True(toggle.IsChecked);

                toggle.IsChecked = false;
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.IsNotType<Avalonia.Media.ImageBrush>(map.Background);
                Assert.True(uiToDataControl.Reader.TryRead(out var saveRequest));
                var saved = Assert.IsType<SaveUIState>(saveRequest).UIState;
                Assert.False(saved.ShowMapImage);
                Assert.Equal(image, saved.MapImagePath);

                Receive(new SendUIState(new UIState { MapImagePath = missing, ShowMapImage = true }));
                Assert.IsNotType<Avalonia.Media.ImageBrush>(map.Background);
                Assert.Contains(topBar.GetLogicalDescendants().OfType<TextBlock>(),
                    text => text.Text == "The image could not be loaded.");
            }
            finally
            {
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
                File.Delete(image);
            }
        });

    [Fact]
    public Task MissingSampleRootShowsHintWithRebaseOption() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var uiToDataControl = Channel.CreateUnbounded<IUI2DataControl>();
            var dataControlToUi = Channel.CreateUnbounded<IDataControl2UI>();
            var window = new MainWindow(dataControlToUi.Reader, uiToDataControl.Writer);
            try
            {
                var screen = Assert.IsType<MainScreen>(window.Content);
                var hint = Assert.Single(screen.GetLogicalDescendants().OfType<Control>(),
                    control => Avalonia.Automation.AutomationProperties.GetName(control) == "Sample folder not found");
                Assert.False(hint.IsVisible);

                window.GetType().GetMethod("ApplyMessage", System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Instance)!
                    .Invoke(window, [new SampleRootNotFound(new FolderPath { Path = @"D:\Moved" }, CanRebase: true)]);

                // Hinweis mit Knopf zum Wählen des neuen Orts; Close blendet ihn wieder aus
                Assert.True(hint.IsVisible);
                var buttons = hint.GetLogicalDescendants().OfType<Button>().ToList();
                Assert.True(Assert.Single(buttons, button => Equals(button.Content, "Choose new location ...")).IsVisible);
                Assert.Single(buttons, button => Equals(button.Content, "Close"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(hint.IsVisible);

                // Falscher Ordner gewählt: OK öffnet ihn als neuen Ordner
                window.GetType().GetMethod("ApplyMessage", System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Instance)!
                    .Invoke(window, [new RebaseFolderMismatch(new FolderPath { Path = @"D:\Moved" },
                        new FolderPath { Path = @"D:\Other" })]);
                Assert.True(hint.IsVisible);
                Assert.False(Assert.Single(buttons, button => Equals(button.Content, "Choose new location ...")).IsVisible);
                while (uiToDataControl.Reader.TryRead(out _))
                {
                }

                Assert.Single(buttons, button => Equals(button.Content, "OK"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(hint.IsVisible);
                Assert.True(uiToDataControl.Reader.TryRead(out var open));
                Assert.Equal(@"D:\Other", Assert.IsType<UpdateSampleRoot>(open).SampleRootPath.Path);
            }
            finally
            {
                window.Close();
                uiToDataControl.Writer.TryComplete();
                dataControlToUi.Writer.TryComplete();
            }
        });
}
