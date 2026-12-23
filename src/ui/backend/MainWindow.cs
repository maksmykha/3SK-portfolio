using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using Avalonia.Controls;
using Avalonia.Threading;

namespace _3SK.UI;

// MainWindow verbindet die Bedienelemente mit den Nachrichten von DataControl und hält den UI-Zustand.
// Antworten werden über den Avalonia-Dispatcher verarbeitet. Vorschau, Pattern und Dateidetails
// haben eigene Komponenten, damit die Navigation unabhängig von der Ein- und Ausgabe bleibt.
public partial class MainWindow : Window
{
    private readonly ChannelWriter<IUI2DataControl> ui2datacontrol;
    private readonly ChannelReader<IDataControl2UI> datacontrol2ui;
    private readonly UIState state = new();
    private readonly MainScreen mainScreen;
    private readonly DuplicatesScreen duplicatesScreen = new();
    // Wurde auf dem Duplikat-Bildschirm etwas gelöscht? Dann wird beim Verlassen neu gescannt.
    private bool deletedDuplicates;
    private readonly SamplePreview samplePreview = new();
    private readonly PatternTransport patternTransport;

    private readonly SampleDetailsLoader sampleDetails;

    public MainWindow(ChannelReader<IDataControl2UI> _datacontrol2ui,
                      ChannelWriter<IUI2DataControl> _ui2datacontrol)
    {
        ui2datacontrol = _ui2datacontrol;
        datacontrol2ui = _datacontrol2ui;

        mainScreen = CreateMainScreen();
        sampleDetails = new SampleDetailsLoader(mainScreen);
        patternTransport = new PatternTransport(mainScreen);
        samplePreview.PlaybackChanged += (sample, error) =>
        {
            mainScreen.SetPlaybackState(isPlaying: sample is not null, message: error, playingSample: sample);
            duplicatesScreen.SetPlayingSample(sample, error);
        };
        mainScreen.SampleRootChanged += UpdateSampleRoot;
        mainScreen.SampleRootMoved += RebaseSampleRoot;
        mainScreen.PlotUpdateRequested += RequestPlotUpdate;
        mainScreen.WeightsChanged += weights => state.VisualisationWeights = weights;
        mainScreen.SearchRequested += SearchSample;
        mainScreen.SearchStepRequested += StepThroughSearchResults;
        mainScreen.SearchTextChanged += UpdateSearch;
        mainScreen.FavoriteGroupRequested += AddFavoriteGroup;
        mainScreen.FavoriteSampleRequested += ToggleSampleInFavoriteGroup;
        mainScreen.FavoriteGroupFilterRequested += SetFavoriteGroupFilter;
        mainScreen.ClearFavoritesRequested += ClearFavorites;
        mainScreen.ResetRequested += ResetState;
        mainScreen.PreferencesChanged += (playOnClick, showNames, volume) =>
        {
            state.PlaySamplesOnClick = playOnClick;
            state.ShowSampleNames = showNames;
            state.PreviewVolume = volume;
            // Die Vorschau-Lautstärke gilt auch für das Pattern
            patternTransport.Update(state.Pattern, state.PreviewVolume, reportLoadErrors: false);
            Send(new SaveUIState(CaptureState()));
        };
        mainScreen.ColorByCategoryChanged += enabled =>
        {
            state.ColorByCategory = enabled;
            Send(new SaveUIState(CaptureState()));
        };
        mainScreen.ThemeSelected += themeName =>
        {
            state.Theme = ThemeResources.Find(themeName).Name;
            ThemeResources.ApplyTheme(state.Theme);
            Send(new SaveUIState(CaptureState()));
        };
        mainScreen.MapImageChanged += (path, show) =>
        {
            state.MapImagePath = path;
            state.ShowMapImage = show && path is not null;
            mainScreen.SetMapImage(state.MapImagePath, state.ShowMapImage);
            Send(new SaveUIState(CaptureState()));
        };
        mainScreen.SampleClicked += (sample, isLeftClick) =>
            SelectSample(sample, toggleNeighbourAnchor: !isLeftClick, playSample: isLeftClick && state.PlaySamplesOnClick);
        mainScreen.PlaybackRequested += SetPlaybackState;
        mainScreen.NeighbourCountChanged += ChangeNeighbourCount;
        mainScreen.PatternChanged += ChangePattern;
        mainScreen.NeighboursChanged += (anchor, neighbours) =>
        {
            neighbourAnchor = anchor;
            anchorNeighbours = neighbours;
        };
        // Tunnel: Das Fenster sieht die Taste vor dem fokussierten Knopf, sonst würde Space z. B. den Knopf auslösen
        AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        mainScreen.PatternPlayRequested += patternTransport.SetPlaying;
        mainScreen.PatternExportRequested += patternTransport.Export;
        mainScreen.PatternSampleLocateRequested += ShowPatternSampleOnMap;
        mainScreen.DuplicatesRequested += ShowDuplicates;
        duplicatesScreen.DeleteRequested += sample =>
        {
            // Eine Datei, die gerade abgespielt wird, ist unter Windows gesperrt und ließe sich nicht löschen
            samplePreview.Stop();
            deletedDuplicates = true;
            Send(new DeleteDuplicate(sample));
        };
        duplicatesScreen.BackRequested += HideDuplicates;
        duplicatesScreen.PlaybackRequested += sample =>
        {
            if (sample is null)
            {
                samplePreview.Stop();
            }
            else
            {
                samplePreview.Play(sample, state.PreviewVolume);
            }
        };
        Content = mainScreen;

        Closed += (_, _) =>
        {
            samplePreview.Stop();
            patternTransport.SetPlaying(false);
            Send(new SaveUIState(CaptureState()));
        };

        Send(new RequestSampleRoot());
        Send(new RequestUIState());
        _ = Task.Run(() => ReactToCommunicationFromDataControl(CancellationToken.None));
    }

    public async Task ReactToCommunicationFromDataControl(CancellationToken cancellationToken)
    {
        await foreach (var message in datacontrol2ui.ReadAllAsync(cancellationToken))
        {
            Dispatcher.UIThread.Post(() => ApplyMessage(message));
        }
    }

    private void ChangePattern(PatternState pattern)
    {
        state.Pattern = pattern;
        patternTransport.Update(pattern, state.PreviewVolume);
    }

    private void Send(IUI2DataControl message)
    {
        if (!ui2datacontrol.TryWrite(message))
        {
            throw new InvalidOperationException(
                $"Could not send {message.GetType().Name} to DataControl.");
        }
    }
}
