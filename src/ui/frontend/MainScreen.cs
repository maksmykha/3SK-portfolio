using _3SK.DATA_CONTROL;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace _3SK.UI;

public sealed class MainScreen : UserControl
{
    private readonly Grid mainGrid;
    private readonly LeftSidebar leftSidebar;
    // Ausklappbares Pattern direkt unter der Map
    private readonly PatternPanel patternPanel = new();
    private readonly CenterArea2DPlot centerArea;
    private readonly RightSidebar rightSidebar;
    private readonly TopBar topBar;

    // Ladeanzeige beim Ordnerwechsel: liegt über dem ganzen Bereich unter der TopBar und fängt alle Klicks ab
    private readonly Border loadingOverlay;
    // Hinweis, wenn der Sample-Ordner nicht mehr da ist, mit der Möglichkeit, den neuen Ort zu wählen
    private readonly SampleRootNotFoundOverlay sampleRootNotFound = new();
    // About/Credits mit Slogan und Team
    private readonly CreditsOverlay credits = new();
    private readonly TextBlock loadingText = new()
    {
        FontFamily = ThemeResources.DisplayFont,
        FontSize = 18,
        FontWeight = Avalonia.Media.FontWeight.SemiBold,
        HorizontalAlignment = HorizontalAlignment.Left
    };
    private readonly TextBlock loadingDetails = new()
    {
        FontFamily = ThemeResources.DisplayFont,
        Foreground = ThemeResources.SecondaryText,
        HorizontalAlignment = HorizontalAlignment.Left
    };
    private readonly ProgressBar loadingBar = new() { Width = 320, Minimum = 0 };

    public bool IsLoading => loadingOverlay.IsVisible;

    public event Action<string>? SampleRootChanged;
    public event Action<VisualisationWeights, uint>? PlotUpdateRequested;
    public event Action<VisualisationWeights>? WeightsChanged;
    public event Action<string>? SearchRequested;
    public event Action<int>? SearchStepRequested;
    public event Action<string>? SearchTextChanged;
    public event Action<string>? FavoriteGroupRequested;
    public event Action<string>? FavoriteSampleRequested;
    public event Action<string?>? FavoriteGroupFilterRequested;
    public event Action? ClearFavoritesRequested;
    public event Action? ResetRequested;
    public event Action<bool, bool, int>? PreferencesChanged;
    public event Action<string>? ThemeSelected;
    public event Action<bool>? ColorByCategoryChanged;
    public event Action<string?, bool>? MapImageChanged;
    public event Action<string, string>? SampleRootMoved;
    public event Action? DuplicatesRequested;
    public event Action<FileIdentifier, bool>? SampleClicked;
    public event Action<bool>? PlaybackRequested;
    public event Action<uint>? NeighbourCountChanged;
    public event Action<PatternState>? PatternChanged;
    // Ausgangssample und seine sichtbaren nächsten Nachbarn, z. B. für das Durchschalten per Pfeiltasten
    public event Action<FileIdentifier?, IReadOnlyList<FileIdentifier>>? NeighboursChanged;
    public event Action<bool>? PatternPlayRequested;
    public event Action<string, bool>? PatternExportRequested;
    // Doppelklick auf ein Sample im Pattern: Pfad des Samples
    public event Action<string>? PatternSampleLocateRequested;

    public uint NearestNeighboursCount => leftSidebar.NearestNeighboursCount;

    public double? MaxSampleLengthSeconds => leftSidebar.MaxSampleLengthSeconds;

    // Häkchen des Dateityp-Filters, wie sie gespeichert werden
    public (bool Wav, bool Mp3) SampleTypeChoice => leftSidebar.SampleTypeChoice;

    // Was die Karte zeigen soll; ohne angebotenen Filter immer beides
    public (bool Wav, bool Mp3) ShownSampleTypes => leftSidebar.ShownSampleTypes;

    public void SetSampleTypeFilterAvailable(bool available) => leftSidebar.SetSampleTypeFilterAvailable(available);

    public VisualisationWeights GetVisualisationWeights() => leftSidebar.GetWeights();

    public (double Left, double Right) GetSidebarWidths() =>
        (mainGrid.ColumnDefinitions[0].ActualWidth, mainGrid.ColumnDefinitions[4].ActualWidth);

    public MainScreen(UIState initialState)
    {
        mainGrid = CreateMainGrid(initialState);
        leftSidebar = new LeftSidebar(initialState.VisualisationWeights, initialState.NearestNeighboursCount,
            initialState.MaxSampleLengthSeconds);
        leftSidebar.SetSampleTypeChoice(initialState.ShowWavSamples, initialState.ShowMp3Samples);
        centerArea = new CenterArea2DPlot(initialState.NearestNeighboursCount);
        rightSidebar = new RightSidebar();
        topBar = new TopBar(initialState.FavoriteGroups);
        ApplyPreferences(initialState);
        rightSidebar.SetFavoriteGroups(initialState.FavoriteGroups);

        leftSidebar.SampleRootChanged += path => SampleRootChanged?.Invoke(path);
        leftSidebar.PlotUpdateRequested += weights => PlotUpdateRequested?.Invoke(weights, leftSidebar.NearestNeighboursCount);
        leftSidebar.WeightsChanged += weights => WeightsChanged?.Invoke(weights);
        // Die Pfeile werden sofort mit der neuen Anzahl gezeichnet, aus den schon vorhandenen Nachbarlisten
        leftSidebar.NeighbourCountChanged += count =>
        {
            centerArea.SetNeighbourCount(count);
            NeighbourCountChanged?.Invoke(count);
        };
        centerArea.SampleClicked += (sample, isLeftClick) =>
            SampleClicked?.Invoke(sample, isLeftClick);
        centerArea.NeighboursChanged += (anchor, neighbours) => NeighboursChanged?.Invoke(anchor, neighbours);
        rightSidebar.PlaybackRequested += shouldPlay => PlaybackRequested?.Invoke(shouldPlay);
        topBar.SearchRequested += query => SearchRequested?.Invoke(query);
        topBar.SearchStepRequested += direction => SearchStepRequested?.Invoke(direction);
        topBar.SearchTextChanged += query => SearchTextChanged?.Invoke(query);
        topBar.FavoriteGroupRequested += name => FavoriteGroupRequested?.Invoke(name);
        topBar.FavoriteGroupFilterRequested += groupName =>
            FavoriteGroupFilterRequested?.Invoke(groupName);
        topBar.ClearFavoritesRequested += () => ClearFavoritesRequested?.Invoke();
        topBar.ResetRequested += () => ResetRequested?.Invoke();
        topBar.ThemeSelected += themeName => ThemeSelected?.Invoke(themeName);
        topBar.ColorByCategoryChanged += enabled =>
        {
            centerArea.SetColorByCategory(enabled);
            ColorByCategoryChanged?.Invoke(enabled);
        };
        topBar.MapImageChanged += (path, show) => MapImageChanged?.Invoke(path, show);
        topBar.PreferencesChanged += (playOnClick, showNames, volume) =>
        {
            centerArea.SetShowSampleNames(showNames);
            PreferencesChanged?.Invoke(playOnClick, showNames, volume);
        };
        topBar.DuplicatesRequested += () => DuplicatesRequested?.Invoke();
        rightSidebar.FavoriteSampleRequested += groupName => FavoriteSampleRequested?.Invoke(groupName);
        patternPanel.SetPattern(initialState.Pattern);
        patternPanel.PatternChanged += pattern => PatternChanged?.Invoke(pattern);
        patternPanel.PlayRequested += play => PatternPlayRequested?.Invoke(play);
        patternPanel.ExportRequested += (path, fadeOut) => PatternExportRequested?.Invoke(path, fadeOut);
        patternPanel.SampleLocateRequested += path => PatternSampleLocateRequested?.Invoke(path);
        SetSampleRoot(string.Empty);
        UpdateGridChildren();

        // Als letztes Kind, damit es über allem liegt und die Positionen der übrigen Kinder gleich bleiben
        loadingOverlay = CreateLoadingOverlay();
        Grid.SetColumnSpan(loadingOverlay, mainGrid.ColumnDefinitions.Count);
        Grid.SetRowSpan(loadingOverlay, mainGrid.RowDefinitions.Count);
        // Unter der Ladeanzeige: DataControl beendet den Ladevorgang direkt nach diesem Hinweis, dann ist er sichtbar
        Grid.SetColumnSpan(sampleRootNotFound, mainGrid.ColumnDefinitions.Count);
        Grid.SetRowSpan(sampleRootNotFound, mainGrid.RowDefinitions.Count);
        mainGrid.Children.Add(sampleRootNotFound);
        Grid.SetColumnSpan(credits, mainGrid.ColumnDefinitions.Count);
        Grid.SetRowSpan(credits, mainGrid.RowDefinitions.Count);
        mainGrid.Children.Add(credits);
        mainGrid.Children.Add(loadingOverlay);
        topBar.AboutRequested += credits.Show;
        sampleRootNotFound.NewLocationChosen += (oldPath, newPath) => SampleRootMoved?.Invoke(oldPath, newPath);
        // Falscher Ordner, trotzdem öffnen: wie eine normale Ordnerwahl in der Sidebar
        sampleRootNotFound.OpenAsNewFolder += path =>
        {
            SetSampleRoot(path);
            SampleRootChanged?.Invoke(path);
        };
        // Abgebrochen: Der alte Ordner bleibt gewählt, bis ein anderer gewählt wird
        sampleRootNotFound.MismatchCancelled += SetSampleRoot;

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

    public void SetSampleRoot(string path)
    {
        leftSidebar.SetSampleRoot(path);
        rightSidebar.SetSampleRoot(path);
    }

    public void ShowSampleRootNotFound(string path, bool canRebase) => sampleRootNotFound.Show(path, canRebase);

    public void ShowRebaseFolderMismatch(string oldPath, string newPath) =>
        sampleRootNotFound.ShowMismatch(oldPath, newPath);

    // Zeigt die Ladeanzeige und sperrt die Bedienung. total = 0: Gesamtzahl unbekannt, der Balken läuft durch.
    public void ShowLoading(string message, int completed = 0, int total = 0)
    {
        loadingText.Text = message;
        loadingBar.IsIndeterminate = total <= 0;
        loadingBar.Maximum = Math.Max(1, total);
        loadingBar.Value = Math.Clamp(completed, 0, Math.Max(1, total));
        loadingDetails.Text = total > 0 ? $"{completed} / {total}" : completed > 0 ? $"{completed}" : string.Empty;
        loadingDetails.IsVisible = loadingDetails.Text.Length > 0;
        SetInteractionEnabled(false);
        loadingOverlay.IsVisible = true;
    }

    public void HideLoading()
    {
        loadingOverlay.IsVisible = false;
        SetInteractionEnabled(true);
    }

    // Deaktivierte Controls nehmen weder Klicks noch Tastatureingaben an. Das Overlay allein würde die
    // TopBar nicht abdecken und Tastatureingaben (Tab, Enter) nicht verhindern.
    private void SetInteractionEnabled(bool enabled)
    {
        topBar.IsEnabled = enabled;
        leftSidebar.IsEnabled = enabled;
        centerArea.IsEnabled = enabled;
        rightSidebar.IsEnabled = enabled;
        patternPanel.IsEnabled = enabled;
    }

    private Border CreateLoadingOverlay() => new()
    {
        IsVisible = false,
        // Halbtransparent abgedunkelt: Die alte Karte bleibt erkennbar, wirkt aber gesperrt.
        // Der Hintergrund sorgt dafür, dass das Overlay alle Klicks abfängt.
        Background = ThemeResources.Overlay,
        [ThemedCorners.RadiusProperty] = 10d,
        Child = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(28, 24),
            [ThemedCorners.RadiusProperty] = 12d,
            BorderThickness = new Thickness(1),
            Background = ThemeResources.Surface,
            BorderBrush = ThemeResources.Border,
            Child = new StackPanel
            {
                Spacing = 12,
                Children = { loadingText, loadingBar, loadingDetails }
            }
        }
    };

    public void ApplyState(UIState updatedState)
    {
        leftSidebar.ApplyState(updatedState.VisualisationWeights, updatedState.NearestNeighboursCount,
            updatedState.MaxSampleLengthSeconds);
        leftSidebar.SetSampleTypeChoice(updatedState.ShowWavSamples, updatedState.ShowMp3Samples);
        SetNearestNeighboursCount(updatedState.NearestNeighboursCount);
        ApplyPreferences(updatedState);
        topBar.SetFavoriteGroups(updatedState.FavoriteGroups);
        rightSidebar.SetFavoriteGroups(updatedState.FavoriteGroups);
        patternPanel.SetPattern(updatedState.Pattern);
        mainGrid.ColumnDefinitions[0].Width = new GridLength(updatedState.LeftSidebarWidth);
        mainGrid.ColumnDefinitions[4].Width = new GridLength(updatedState.RightSidebarWidth);
    }

    private void ApplyPreferences(UIState state)
    {
        topBar.SetPreferences(state.PlaySamplesOnClick, state.ShowSampleNames, state.PreviewVolume);
        topBar.SetTheme(state.Theme);
        SetMapImage(state.MapImagePath, state.ShowMapImage);
        centerArea.SetShowSampleNames(state.ShowSampleNames);
        topBar.SetColorByCategory(state.ColorByCategory);
        centerArea.SetColorByCategory(state.ColorByCategory);
    }

    public void SetMapImage(string? path, bool show)
    {
        var error = centerArea.SetMapImage(path, show);
        topBar.SetMapImage(path, show, error);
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

    public bool CenterMapOnSample(FileIdentifier sample) => centerArea.CenterOnSample(sample);

    public void SetSelectedSample(FileIdentifier? sample, bool toggleNeighbourAnchor)
    {
        centerArea.SetSelectedSample(sample, toggleNeighbourAnchor);
        rightSidebar.SetSelectedSample(sample);
    }

    public void SetSampleMetadata(SampleMetadata? metadata, string? errorMessage = null) =>
        rightSidebar.SetSampleMetadata(metadata, errorMessage);

    public void SetWaveform(float[]? amplitudes, TimeSpan? duration) =>
        rightSidebar.SetWaveform(amplitudes, duration);

    public void SetWaveformError(string message) =>
        rightSidebar.SetWaveformError(message);

    public void SetPlaybackState(bool isPlaying, string? message = null, FileIdentifier? playingSample = null) =>
        rightSidebar.SetPlaybackState(isPlaying, message, playingSample);

    public void SetSearchResult(string message) => topBar.SetSearchResult(message);

    // null: keine Suche. Sonst werden die Treffer hervorgehoben und alle anderen Samples ausgeblendet.
    public void SetSearchResults(IReadOnlyCollection<FileIdentifier>? results) => centerArea.SetSearchResults(results);

    public void SetFavoriteGroups(Dictionary<string, List<string>> groups)
    {
        topBar.SetFavoriteGroups(groups);
        rightSidebar.SetFavoriteGroups(groups);
    }

    public void SetFavoriteStatus(string message) => rightSidebar.SetFavoriteStatus(message);

    public void SetActiveFavoriteGroup(string? groupName) =>
        topBar.SetActiveFavoriteGroup(groupName);

    public PatternState Pattern => patternPanel.Pattern;

    public void TogglePatternPanel() => patternPanel.ToggleExpanded();

    public void ToggleMetronome() => patternPanel.ToggleMetronome();

    public void FocusSearch() => topBar.FocusSearch();

    public bool ToggleSelectedFavorite() => rightSidebar.ToggleSelectedFavorite();

    public void SetPatternPlaying(bool isPlaying) => patternPanel.SetPlaying(isPlaying);

    public void SetPatternPlayhead(int step) => patternPanel.SetPlayhead(step);

    public void SetPatternStatus(string? message) => patternPanel.SetStatus(message);

    private void UpdateGridChildren()
    {
        // Seitenleisten gehen über beide Zeilen, in der Mitte liegt das Pattern unter der Map
        AddToColumn(mainGrid, leftSidebar, 0, rowSpan: 2);
        AddToColumn(mainGrid, CreateSplitter(), 1, rowSpan: 2);
        AddToColumn(mainGrid, centerArea, 2);
        AddToColumn(mainGrid, CreateSplitter(), 3, rowSpan: 2);
        AddToColumn(mainGrid, rightSidebar, 4, rowSpan: 2);
        Grid.SetRow(patternPanel, 1);
        AddToColumn(mainGrid, patternPanel, 2);
    }

    // Schmaler gezogen brechen Beschriftungen mitten im Wort um und Buttons werden abgeschnitten; die Map behält
    // auch bei breiten Seitenleisten Platz. MainWindow verwirft gespeicherte Breiten unter SidebarMinWidth.
    public const double SidebarMinWidth = 220;
    private const double MapMinWidth = 300;

    private static Grid CreateMainGrid(UIState initialState)
    {
        var grid = new Grid { Margin = new Thickness(10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(initialState.LeftSidebarWidth)) { MinWidth = SidebarMinWidth });
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(10)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)) { MinWidth = MapMinWidth });
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(10)));
        grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(initialState.RightSidebarWidth)) { MinWidth = SidebarMinWidth });
        grid.RowDefinitions.Add(new RowDefinition(new GridLength(1, GridUnitType.Star)));
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        return grid;
    }

    private static void AddToColumn(Grid grid, Control control, int column, int rowSpan = 1)
    {
        Grid.SetColumn(control, column);
        Grid.SetRowSpan(control, rowSpan);
        grid.Children.Add(control);
    }

    private static GridSplitter CreateSplitter() => new()
    {
        Background = Avalonia.Media.Brushes.Transparent,
        ResizeDirection = GridResizeDirection.Columns
    };
}
