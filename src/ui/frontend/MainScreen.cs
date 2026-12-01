using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace _3SK.UI;

public sealed class MainScreen : UserControl
{
    private readonly UIState state;
    private readonly Action<IUI2DataControl> sendMessage;
    private readonly Grid mainGrid;
    private readonly LeftSidebar leftSidebar;
    private readonly CenterArea2DPlot centerArea;
    private readonly RightSidebar rightSidebar;
    private readonly TopBar topBar;

    public MainScreen(UIState state, Action<IUI2DataControl> sendMessage)
    {
        this.state = state;
        this.sendMessage = sendMessage;
        mainGrid = CreateMainGrid(state);
        leftSidebar = new LeftSidebar(state, SendSampleRoot, RequestPlotUpdate);
        centerArea = new CenterArea2DPlot(state.NearestNeighboursCount);
        rightSidebar = new RightSidebar();
        topBar = new TopBar(state.FavoriteGroups, AddFavoriteGroup);

        leftSidebar.WeightsChanged += UpdateWeights;
        centerArea.SampleSelected += rightSidebar.SetSelectedSample;
        topBar.SearchRequested += centerArea.SearchSample;
        centerArea.SearchResultChanged += topBar.SetSearchResult;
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
        state.VisualisationWeights = updatedState.VisualisationWeights ?? new VisualisationWeights();
        state.NearestNeighboursCount = updatedState.NearestNeighboursCount;
        state.FavoriteGroups = updatedState.FavoriteGroups ?? new Dictionary<string, List<string>>();
        state.LeftSidebarWidth = ValidWidth(updatedState.LeftSidebarWidth, 260);
        state.RightSidebarWidth = ValidWidth(updatedState.RightSidebarWidth, 280);

        leftSidebar.ApplyState(state);
        centerArea.SetNeighbourCount(state.NearestNeighboursCount);
        topBar.SetFavoriteGroups(state.FavoriteGroups);
        mainGrid.ColumnDefinitions[0].Width = new GridLength(state.LeftSidebarWidth);
        mainGrid.ColumnDefinitions[4].Width = new GridLength(state.RightSidebarWidth);
    }

    public void UpdatePlot(
        Dictionary<FileIdentifier, (double x, double y)> scatterPlotData,
        Dictionary<FileIdentifier, (FileIdentifier, double)[]> sortedDistancesPerSample)
    {
        centerArea.UpdatePlot(scatterPlotData, sortedDistancesPerSample);
    }

    public UIState CaptureState()
    {
        state.LeftSidebarWidth = mainGrid.ColumnDefinitions[0].ActualWidth;
        state.RightSidebarWidth = mainGrid.ColumnDefinitions[4].ActualWidth;
        state.NearestNeighboursCount = leftSidebar.NearestNeighboursCount;
        state.VisualisationWeights = leftSidebar.GetWeights();
        state.FavoriteGroups = topBar.GetFavoriteGroups();
        return state;
    }

    private void UpdateGridChildren()
    {
        AddToColumn(mainGrid, leftSidebar, 0);
        AddToColumn(mainGrid, CreateSplitter(), 1);
        AddToColumn(mainGrid, centerArea, 2);
        AddToColumn(mainGrid, CreateSplitter(), 3);
        AddToColumn(mainGrid, rightSidebar, 4);
    }

    private void SendSampleRoot(string path)
    {
        sendMessage(new UpdateSampleRoot(new FolderPath { Path = path }));
    }

    private void RequestPlotUpdate()
    {
        state.NearestNeighboursCount = leftSidebar.NearestNeighboursCount;
        state.VisualisationWeights = leftSidebar.GetWeights();
        centerArea.SetNeighbourCount(state.NearestNeighboursCount);
        sendMessage(new RequestPlotUpdate(state.VisualisationWeights, state.NearestNeighboursCount));
    }

    private void UpdateWeights(VisualisationWeights weights)
    {
        state.VisualisationWeights = weights;
    }

    private void AddFavoriteGroup(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || state.FavoriteGroups.ContainsKey(name))
        {
            return;
        }

        state.FavoriteGroups[name] = new List<string>();
        topBar.SetFavoriteGroups(state.FavoriteGroups);
    }

    private static Grid CreateMainGrid(UIState state)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(ValidWidth(state.LeftSidebarWidth, 260))));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(4)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(4)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(ValidWidth(state.RightSidebarWidth, 280))));
        return grid;
    }

    private static double ValidWidth(double width, double fallback) =>
        double.IsFinite(width) && width >= 160 && width <= 800 ? width : fallback;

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
