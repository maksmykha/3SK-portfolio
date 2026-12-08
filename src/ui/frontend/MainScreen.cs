using _3SK.DATA_CONTROL;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace _3SK.UI;

public sealed class MainScreen : UserControl
{
    private readonly Grid mainGrid;
    private readonly LeftSidebar leftSidebar;
    private readonly CenterArea2DPlot centerArea;
    private readonly RightSidebar rightSidebar;
    private readonly TopBar topBar;

    public event Action<string>? SampleRootChanged;
    public event Action<VisualisationWeights, uint>? PlotUpdateRequested;
    public event Action<VisualisationWeights>? WeightsChanged;
    public event Action<string>? SearchRequested;
    public event Action<string>? FavoriteGroupRequested;
    public event Action<string>? FavoriteSampleRequested;
    public event Action<string?>? FavoriteGroupFilterRequested;
    public event Action? ClearFavoritesRequested;
    public event Action? ResetRequested;
    public event Action? DuplicatesRequested;
    public event Action<FileIdentifier, bool>? SampleClicked;
    public event Action<bool>? PlaybackRequested;

    public uint NearestNeighboursCount => leftSidebar.NearestNeighboursCount;

    public VisualisationWeights GetVisualisationWeights() => leftSidebar.GetWeights();

    public (double Left, double Right) GetSidebarWidths() =>
        (mainGrid.ColumnDefinitions[0].ActualWidth, mainGrid.ColumnDefinitions[4].ActualWidth);

    public MainScreen(UIState initialState)
    {
        mainGrid = CreateMainGrid(initialState);
        leftSidebar = new LeftSidebar(initialState.VisualisationWeights, initialState.NearestNeighboursCount);
        centerArea = new CenterArea2DPlot(initialState.NearestNeighboursCount);
        rightSidebar = new RightSidebar();
        topBar = new TopBar(initialState.FavoriteGroups);
        rightSidebar.SetFavoriteGroups(initialState.FavoriteGroups);

        leftSidebar.SampleRootChanged += path => SampleRootChanged?.Invoke(path);
        leftSidebar.PlotUpdateRequested += (weights, count) => PlotUpdateRequested?.Invoke(weights, count);
        leftSidebar.WeightsChanged += weights => WeightsChanged?.Invoke(weights);
        centerArea.SampleClicked += (sample, isLeftClick) =>
            SampleClicked?.Invoke(sample, isLeftClick);
        rightSidebar.PlaybackRequested += shouldPlay => PlaybackRequested?.Invoke(shouldPlay);
        topBar.SearchRequested += query => SearchRequested?.Invoke(query);
        topBar.FavoriteGroupRequested += name => FavoriteGroupRequested?.Invoke(name);
        topBar.FavoriteGroupFilterRequested += groupName =>
            FavoriteGroupFilterRequested?.Invoke(groupName);
        topBar.ClearFavoritesRequested += () => ClearFavoritesRequested?.Invoke();
        topBar.ResetRequested += () => ResetRequested?.Invoke();
        topBar.DuplicatesRequested += () => DuplicatesRequested?.Invoke();
        rightSidebar.FavoriteSampleRequested += groupName => FavoriteSampleRequested?.Invoke(groupName);
        leftSidebar.SetSampleRoot(string.Empty);
        UpdateGridChildren();

        Content = new DockPanel
        {
            Children =
            {
                topBar,
                mainGrid
            }
        };
        DockPanel.SetDock(topBar, Dock.Top);
    }

    public void SetSampleRoot(string path) => leftSidebar.SetSampleRoot(path);

    public void ApplyState(UIState updatedState)
    {
        leftSidebar.ApplyState(updatedState.VisualisationWeights, updatedState.NearestNeighboursCount);
        centerArea.SetNeighbourCount(updatedState.NearestNeighboursCount);
        topBar.SetFavoriteGroups(updatedState.FavoriteGroups);
        rightSidebar.SetFavoriteGroups(updatedState.FavoriteGroups);
        mainGrid.ColumnDefinitions[0].Width = new GridLength(updatedState.LeftSidebarWidth);
        mainGrid.ColumnDefinitions[4].Width = new GridLength(updatedState.RightSidebarWidth);
    }

    public void UpdatePlot(
        Dictionary<FileIdentifier, (double x, double y)> scatterPlotData,
        Dictionary<FileIdentifier, (FileIdentifier, double)[]> sortedDistancesPerSample)
    {
        centerArea.UpdatePlot(scatterPlotData, sortedDistancesPerSample);
    }

    public void SetNearestNeighboursCount(uint count)
    {
        leftSidebar.SetNearestNeighboursCount(count);
        centerArea.SetNeighbourCount(count);
    }

    public void SetSelectedSample(FileIdentifier? sample, bool setNeighbourAnchor)
    {
        centerArea.SetSelectedSample(sample, setNeighbourAnchor);
        rightSidebar.SetSelectedSample(sample);
    }

    public void SetSampleMetadata(SampleMetadata? metadata, string? errorMessage = null) =>
        rightSidebar.SetSampleMetadata(metadata, errorMessage);

    public void SetWaveform(float[]? amplitudes, TimeSpan? duration) =>
        rightSidebar.SetWaveform(amplitudes, duration);

    public void SetWaveformError(string message) =>
        rightSidebar.SetWaveformError(message);

    public void SetPlaybackState(bool isPlaying, string? message = null) =>
        rightSidebar.SetPlaybackState(isPlaying, message);

    public void SetSearchResult(string message) => topBar.SetSearchResult(message);

    public void SetFavoriteGroups(Dictionary<string, List<string>> groups)
    {
        topBar.SetFavoriteGroups(groups);
        rightSidebar.SetFavoriteGroups(groups);
    }

    public void SetFavoriteStatus(string message) => rightSidebar.SetFavoriteStatus(message);

    public void SetActiveFavoriteGroup(string? groupName) =>
        topBar.SetActiveFavoriteGroup(groupName);

    private void UpdateGridChildren()
    {
        AddToColumn(mainGrid, leftSidebar, 0);
        AddToColumn(mainGrid, CreateSplitter(), 1);
        AddToColumn(mainGrid, centerArea, 2);
        AddToColumn(mainGrid, CreateSplitter(), 3);
        AddToColumn(mainGrid, rightSidebar, 4);
    }

    private static Grid CreateMainGrid(UIState initialState)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(initialState.LeftSidebarWidth)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(4)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(4)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(initialState.RightSidebarWidth)));
        return grid;
    }

    private static void AddToColumn(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    private static GridSplitter CreateSplitter() => new()
    {
        Background = Avalonia.Media.Brushes.Transparent,
        ResizeDirection = GridResizeDirection.Columns
    };
}
