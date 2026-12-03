using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using Avalonia.Controls;
using Avalonia.Threading;

namespace _3SK.UI;

public class MainWindow : Window
{
    private readonly ChannelWriter<IUI2DataControl> ui2datacontrol;
    private readonly ChannelReader<IDataControl2UI> datacontrol2ui;
    private readonly UIState state = new();
    private readonly MainScreen mainScreen;
    private Dictionary<FileIdentifier, (double x, double y)> points = new();
    private FileIdentifier? selectedSample;

    public MainWindow(ChannelReader<IDataControl2UI> _datacontrol2ui,
                      ChannelWriter<IUI2DataControl> _ui2datacontrol)
    {
        ui2datacontrol = _ui2datacontrol;
        datacontrol2ui = _datacontrol2ui;

        Title = "SimpleSampleSeaKing";
        MinWidth = 900;
        MinHeight = 600;
        WindowState = WindowState.Maximized;

        mainScreen = new MainScreen(state);
        mainScreen.SampleRootChanged += UpdateSampleRoot;
        mainScreen.PlotUpdateRequested += RequestPlotUpdate;
        mainScreen.WeightsChanged += weights => state.VisualisationWeights = weights;
        mainScreen.SearchRequested += SearchSample;
        mainScreen.FavoriteGroupRequested += AddFavoriteGroup;
        mainScreen.SampleClicked += SelectSample;
        Content = mainScreen;

        Closed += (_, _) =>
        {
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

    private void ApplyMessage(IDataControl2UI message)
    {
        switch (message)
        {
            case SendSampleRoot root:
                mainScreen.SetSampleRoot(root.SampleRootPath.Path);
                break;
            case SendUIState savedState:
                ApplyState(savedState.UIState);
                break;
            case UpdatePlotVariables plot:
                points = plot.ScatterPlotData;
                if (selectedSample is not null && !points.ContainsKey(selectedSample))
                {
                    SelectSample(null, false);
                }

                mainScreen.UpdatePlot(plot.ScatterPlotData, plot.SortedDistancesPerSample);
                break;
        }
    }

    private void UpdateSampleRoot(string path) =>
        Send(new UpdateSampleRoot(new FolderPath { Path = path }));

    private void RequestPlotUpdate(VisualisationWeights weights, uint nearestNeighboursCount)
    {
        state.VisualisationWeights = weights;
        state.NearestNeighboursCount = nearestNeighboursCount;
        mainScreen.SetNearestNeighboursCount(nearestNeighboursCount);
        Send(new RequestPlotUpdate(weights, nearestNeighboursCount));
    }

    private void SearchSample(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            mainScreen.SetSearchResult("Enter a sample identifier to search.");
            return;
        }

        var match = points.Keys.FirstOrDefault(sample =>
            sample.FullPath.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            mainScreen.SetSearchResult("No matching sample identifier was found.");
            return;
        }

        SelectSample(match, false);
        mainScreen.SetSearchResult("Sample selected.");
    }

    private void SelectSample(FileIdentifier? sample, bool showNeighbours)
    {
        selectedSample = sample;
        mainScreen.SetSelectedSample(sample, showNeighbours);
    }

    private void AddFavoriteGroup(string name)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name) || state.FavoriteGroups.ContainsKey(name))
        {
            return;
        }

        state.FavoriteGroups[name] = new List<string>();
        mainScreen.SetFavoriteGroups(state.FavoriteGroups);
    }

    private void ApplyState(UIState updatedState)
    {
        state.VisualisationWeights = updatedState.VisualisationWeights ?? new VisualisationWeights();
        state.NearestNeighboursCount = updatedState.NearestNeighboursCount;
        state.FavoriteGroups = updatedState.FavoriteGroups ?? new Dictionary<string, List<string>>(StringComparer.Ordinal);
        state.LeftSidebarWidth = ValidWidth(updatedState.LeftSidebarWidth, 260);
        state.RightSidebarWidth = ValidWidth(updatedState.RightSidebarWidth, 280);
        mainScreen.ApplyState(state);
    }

    private UIState CaptureState()
    {
        var (leftWidth, rightWidth) = mainScreen.GetSidebarWidths();
        state.LeftSidebarWidth = ValidWidth(leftWidth, 260);
        state.RightSidebarWidth = ValidWidth(rightWidth, 280);
        state.NearestNeighboursCount = mainScreen.NearestNeighboursCount;
        state.VisualisationWeights = mainScreen.GetVisualisationWeights();
        return state;
    }

    private static double ValidWidth(double width, double fallback) =>
        double.IsFinite(width) && width >= 160 && width <= 800 ? width : fallback;

    private void Send(IUI2DataControl message)
    {
        if (!ui2datacontrol.TryWrite(message))
        {
            throw new InvalidOperationException(
                $"Could not send {message.GetType().Name} to DataControl.");
        }
    }
}
