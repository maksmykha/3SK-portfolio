using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using Avalonia.Controls;
using Avalonia.Threading;

namespace _3SK.UI;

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
    // Sample, dessen Nachbarn gerade gezeigt werden (Rechtsklick), und diese Nachbarn
    private FileIdentifier? neighbourAnchor;
    private IReadOnlyList<FileIdentifier> anchorNeighbours = [];
    private Dictionary<FileIdentifier, (double x, double y)> allPoints = new();
    private Dictionary<FileIdentifier, (double x, double y)> visiblePoints = new();
    private Dictionary<FileIdentifier, (FileIdentifier, double)[]> sortedDistancesPerSample = new();
    private FileIdentifier? selectedSample;
    private string? activeFavoriteGroup;
    // Suche: Die Treffer werden schon beim Tippen hervorgehoben, alle anderen Samples bleiben blass auf der Map.
    // Solange gesucht wird, gehen ↑/↓ durch die Treffer, ←/→ weiter durch die Nachbarn.
    // searchResults: sichtbare Treffer nach Dateinamen, searchIndex: der ausgewählte (-1: keiner)
    private string? searchFilter;
    private List<FileIdentifier> searchResults = [];
    private int searchIndex = -1;
    private readonly SampleDetailsLoader sampleDetails;

    // Die erste Karte wird automatisch angefordert, sobald ein Ordner fertig geladen ist und die gespeicherten
    // Wichtungen da sind, damit nach dem Start nicht erst "Update visualization" gedrückt werden muss.
    // Danach schickt DataControl bei Änderungen (z. B. Ordnerwechsel) von sich aus neue Plot-Daten.
    private bool plotRequested;
    private bool uiStateReceived;
    private bool folderLoaded;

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

    private void ApplyMessage(IDataControl2UI message)
    {
        switch (message)
        {
            case SendSampleRoot root:
                mainScreen.SetSampleRoot(root.SampleRootPath.Path);
                break;
            case SendUIState savedState:
                ApplyState(savedState.UIState);
                uiStateReceived = true;
                RequestFirstPlotWhenReady();
                break;
            case UpdatePlotVariables plot:
                allPoints = plot.ScatterPlotData;
                sortedDistancesPerSample = plot.SortedDistancesPerSample;
                if (selectedSample is not null && !allPoints.ContainsKey(selectedSample))
                {
                    SelectSample(null, false);
                }

                RefreshPlot();
                break;
            case SendDuplicates duplicates:
                duplicatesScreen.SetDuplicates(duplicates.DuplicateGroups, duplicates.ErrorMessage);
                break;
            case SendLoadingProgress progress:
                ShowLoadingProgress(progress);
                break;
            case SampleRootNotFound notFound:
                mainScreen.ShowSampleRootNotFound(notFound.SampleRoot.Path, notFound.CanRebase);
                break;
            case RebaseFolderMismatch mismatch:
                mainScreen.ShowRebaseFolderMismatch(mismatch.OldSampleRoot.Path, mismatch.NewSampleRoot.Path);
                break;
        }
    }

    // Während ein Ordner geladen wird, ist die Bedienung gesperrt. Neue Plot-Daten kommen erst am Ende.
    private void ShowLoadingProgress(SendLoadingProgress progress)
    {
        if (progress.Phase == LoadingPhase.Finished)
        {
            mainScreen.HideLoading();
            folderLoaded = true;
            RequestFirstPlotWhenReady();
            return;
        }

        if (!mainScreen.IsLoading)
        {
            // Beim Start öffnet DataControl den letzten Ordner von sich aus, dann kommt die erste Meldung hier an
            samplePreview.Stop();
        }

        var message = progress.Phase switch
        {
            LoadingPhase.Scanning => "Searching for samples ...",
            LoadingPhase.Hashing => "Reading new samples ...",
            LoadingPhase.Analysing => "Analysing samples ...",
            LoadingPhase.Plotting => "Calculating map ...",
            _ => "Loading ...",
        };
        mainScreen.ShowLoading(message, progress.Completed, progress.Total);
    }

    private void ShowDuplicates()
    {
        samplePreview.Stop();
        deletedDuplicates = false;
        duplicatesScreen.ShowLoading();
        Content = duplicatesScreen;
        Send(new RequestDuplicates());
    }

    // Zurück zum Hauptbildschirm. Wurden Dateien gelöscht, gleicht ein Rescan den Ordner ab,
    // danach schickt DataControl von sich aus einen aktualisierten Plot.
    private void HideDuplicates()
    {
        samplePreview.Stop();
        Content = mainScreen;
        if (deletedDuplicates)
        {
            Send(new RequestSampleRescan());
            deletedDuplicates = false;
        }
    }

    // Die Ladeanzeige erscheint sofort, nicht erst mit der ersten Meldung von DataControl. DataControl
    // antwortet auf jedes UpdateSampleRoot am Ende mit Finished, auch wenn der Ordner nicht existiert.
    private void UpdateSampleRoot(string path)
    {
        samplePreview.Stop();
        mainScreen.ShowLoading("Opening sample folder ...");
        Send(new UpdateSampleRoot(new FolderPath { Path = path }));
    }

    // Der Sample-Ordner wurde verschoben: DataControl schreibt seine Bibliothek auf den neuen Ort um und öffnet ihn.
    // Wie bei UpdateSampleRoot kommt am Ende genau ein Finished, auch wenn der Umzug nicht möglich ist.
    private void RebaseSampleRoot(string oldPath, string newPath)
    {
        samplePreview.Stop();
        mainScreen.SetSampleRoot(newPath);
        mainScreen.ShowLoading("Moving library to the new folder ...");
        Send(new RebaseSampleRoot(new FolderPath { Path = oldPath }, new FolderPath { Path = newPath }));
    }

    private void RequestFirstPlotWhenReady()
    {
        if (!plotRequested && uiStateReceived && folderLoaded)
        {
            RequestPlotUpdate(state.VisualisationWeights, state.NearestNeighboursCount);
        }
    }

    private void RequestPlotUpdate(VisualisationWeights weights, uint nearestNeighboursCount)
    {
        plotRequested = true;
        state.VisualisationWeights = weights;
        state.NearestNeighboursCount = nearestNeighboursCount;
        mainScreen.SetNearestNeighboursCount(nearestNeighboursCount);
        // Die Längengrenze steht im Slider; beim ersten Plot ist das der gespeicherte Wert aus ApplyState
        state.MaxSampleLengthSeconds = mainScreen.MaxSampleLengthSeconds;
        Send(new RequestPlotUpdate(weights, nearestNeighboursCount, state.MaxSampleLengthSeconds));
        mainScreen.ShowLoading("Calculating map ...");
    }

    // Die Nachbaranzahl wirkt sofort. DataControl schickt pro Sample nur so viele Nachbarn, wie zuletzt angefragt
    // wurden; weniger zeichnet die Karte selbst. Nur wenn mehr gewünscht sind, als vorhanden sein können, wird
    // die Karte neu angefragt, mit den zuletzt angewendeten Gewichten (nicht verstellten, aber nicht übernommenen).
    private void ChangeNeighbourCount(uint count)
    {
        state.NearestNeighboursCount = count;
        if (sortedDistancesPerSample.Count == 0)
        {
            return;
        }

        var available = sortedDistancesPerSample.Values.Max(neighbours => neighbours.Length);
        var possible = sortedDistancesPerSample.Count - 1;
        if (count > available && available < possible)
        {
            RequestPlotUpdate(state.VisualisationWeights, count);
        }
    }

    private void OnKeyDown(object? sender, Avalonia.Input.KeyEventArgs args)
    {
        // Auf dem Duplikat-Bildschirm und während des Ladens gibt es keine Kürzel
        if (!ReferenceEquals(Content, mainScreen) || mainScreen.IsLoading
            || KeyboardShortcuts.Find(args) is not { } shortcut)
        {
            return;
        }

        args.Handled = true;
        switch (shortcut)
        {
            case Shortcut.NextSearchResult when searchFilter is not null:
                StepThroughSearchResults(1);
                break;
            case Shortcut.PreviousSearchResult when searchFilter is not null:
                StepThroughSearchResults(-1);
                break;
            // Ohne Suche gehen auch ↑/↓ durch die Nachbarn
            case Shortcut.NextNeighbour or Shortcut.NextSearchResult:
                StepThroughNeighbours(1);
                break;
            case Shortcut.PreviousNeighbour or Shortcut.PreviousSearchResult:
                StepThroughNeighbours(-1);
                break;
            case Shortcut.PlaySelected:
                SetPlaybackState(true);
                break;
            case Shortcut.StopAll:
                samplePreview.Stop();
                patternTransport.SetPlaying(false);
                break;
            case Shortcut.TogglePattern:
                patternTransport.SetPlaying(!patternTransport.IsPlaying);
                break;
            case Shortcut.TogglePatternPanel:
                mainScreen.TogglePatternPanel();
                break;
            case Shortcut.ToggleMetronome:
                mainScreen.ToggleMetronome();
                break;
            case Shortcut.ToggleFavorite:
                mainScreen.ToggleSelectedFavorite();
                break;
            case Shortcut.FocusSearch:
                mainScreen.FocusSearch();
                break;
        }
    }

    // Spielt im Kreis das Ausgangssample und seine N nächsten Nachbarn, danach wieder das Ausgangssample.
    // Ohne Ausgangssample wird das ausgewählte Sample dazu, wie bei einem Rechtsklick. Ebenso, wenn das
    // ausgewählte Sample nicht zum Kreis gehört (z. B. ein Suchtreffer): Dann geht es bei dessen Nachbarn weiter.
    private void StepThroughNeighbours(int direction)
    {
        if (neighbourAnchor is { } currentAnchor && selectedSample is not null
            && !Equals(selectedSample, currentAnchor) && !anchorNeighbours.Contains(selectedSample))
        {
            SelectSample(selectedSample, toggleNeighbourAnchor: true);
        }

        if (neighbourAnchor is null)
        {
            if (selectedSample is null)
            {
                return;
            }

            SelectSample(selectedSample, toggleNeighbourAnchor: true);
        }

        if (neighbourAnchor is not { } anchor)
        {
            return;
        }

        var next = KeyboardShortcuts.NextInCycle(anchor, anchorNeighbours, selectedSample, direction);
        SelectSample(next, toggleNeighbourAnchor: false, playSample: true);
    }

    // Doppelklick auf ein Sample im Pattern: auf der Map auswählen und dorthin schieben, ohne es abzuspielen
    // (das Pattern läuft vielleicht gerade). Kommt es aus einem anderen Ordner, steht ein Hinweis im Pattern.
    private void ShowPatternSampleOnMap(string path)
    {
        var sample = new FileIdentifier { FullPath = path };
        if (!mainScreen.CenterMapOnSample(sample))
        {
            mainScreen.SetPatternStatus($"{Path.GetFileName(path)} is not on the map of this sample folder.");
            return;
        }

        mainScreen.SetPatternStatus(null);
        SelectSample(sample, toggleNeighbourAnchor: false);
    }

    private void ChangePattern(PatternState pattern)
    {
        state.Pattern = pattern;
        patternTransport.Update(pattern, state.PreviewVolume);
    }

    // Hebt beim Tippen alle sichtbaren Samples hervor, deren Pfad den Suchbegriff enthält. Leer: keine Suche.
    private void UpdateSearch(string query)
    {
        query = query.Trim();
        searchFilter = query.Length == 0 ? null : query;
        UpdateSearchResults();
        searchIndex = -1;
        mainScreen.SetSearchResult(searchFilter is null ? string.Empty
            : searchResults.Count == 0 ? "No matching sample identifier was found."
            : $"{searchResults.Count} found, ↑ ↓ to play them");
    }

    // Enter im Suchfeld: spielt den nächsten Treffer
    private void SearchSample(string query)
    {
        if (!string.Equals(query.Trim(), searchFilter ?? string.Empty, StringComparison.OrdinalIgnoreCase))
        {
            UpdateSearch(query);
        }

        if (searchFilter is null)
        {
            mainScreen.SetSearchResult("Enter a sample identifier to search.");
            return;
        }

        StepThroughSearchResults(1);
    }

    private static bool MatchesSearch(FileIdentifier sample, string query) =>
        sample.FullPath.Contains(query, StringComparison.OrdinalIgnoreCase);

    // Geht im Kreis durch die Treffer der Suche und spielt jeden ab
    private void StepThroughSearchResults(int direction)
    {
        if (searchResults.Count == 0)
        {
            return;
        }

        searchIndex = searchIndex < 0
            ? (direction > 0 ? 0 : searchResults.Count - 1)
            : ((searchIndex + direction) % searchResults.Count + searchResults.Count) % searchResults.Count;
        var sample = searchResults[searchIndex];
        // Werden gerade Nachbarn gezeigt, wechseln sie zum neuen Treffer, damit nur eine Stelle markiert ist
        var moveNeighbours = neighbourAnchor is not null && !Equals(neighbourAnchor, sample);
        SelectSample(sample, toggleNeighbourAnchor: moveNeighbours, playSample: true);
        mainScreen.SetSearchResult($"{searchIndex + 1} / {searchResults.Count}: {sample.FileName}");
    }

    private void SelectSample(FileIdentifier? sample, bool toggleNeighbourAnchor, bool playSample = false)
    {
        samplePreview.Stop();
        selectedSample = sample;
        mainScreen.SetSelectedSample(sample, toggleNeighbourAnchor);
        sampleDetails.Load(sample);

        if (playSample && sample is not null)
        {
            samplePreview.Play(sample, state.PreviewVolume);
        }
    }

    private void SetPlaybackState(bool shouldPlay)
    {
        if (shouldPlay && selectedSample is not null)
        {
            samplePreview.Play(selectedSample, state.PreviewVolume);
        }
        else
        {
            samplePreview.Stop();
        }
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

    // Ist das Sample schon in der Gruppe, wird es herausgenommen, sonst hinzugefügt
    private void ToggleSampleInFavoriteGroup(string groupName)
    {
        if (selectedSample is null
            || !state.FavoriteGroups.TryGetValue(groupName, out var samples))
        {
            return;
        }

        var removed = samples.RemoveAll(path =>
            string.Equals(path, selectedSample.FullPath, StringComparison.OrdinalIgnoreCase)) > 0;
        if (!removed)
        {
            samples.Add(selectedSample.FullPath);
        }

        mainScreen.SetFavoriteGroups(state.FavoriteGroups);
        mainScreen.SetFavoriteStatus(removed ? $"Removed from {groupName}." : $"Added to {groupName}.");
        // Ist gerade nach dieser Gruppe gefiltert, verschwindet ein herausgenommenes Sample von der Map
        if (removed && activeFavoriteGroup == groupName)
        {
            RefreshPlot();
        }
    }

    private void SetFavoriteGroupFilter(string? groupName)
    {
        activeFavoriteGroup = groupName is not null && state.FavoriteGroups.ContainsKey(groupName)
            ? groupName
            : null;
        mainScreen.SetActiveFavoriteGroup(activeFavoriteGroup);
        RefreshPlot();
    }

    private void ClearFavorites()
    {
        state.FavoriteGroups = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        activeFavoriteGroup = null;
        mainScreen.SetFavoriteGroups(state.FavoriteGroups);
        mainScreen.SetActiveFavoriteGroup(null);
        RefreshPlot();
        Send(new SaveUIState(CaptureState()));
    }

    private Dictionary<FileIdentifier, (double x, double y)> FavoriteFilteredPoints()
    {
        if (activeFavoriteGroup is null || !state.FavoriteGroups.TryGetValue(activeFavoriteGroup, out var samples))
        {
            return allPoints;
        }

        var favoritePaths = new HashSet<string>(samples, StringComparer.OrdinalIgnoreCase);
        return allPoints
            .Where(point => favoritePaths.Contains(point.Key.FullPath))
            .ToDictionary(point => point.Key, point => point.Value);
    }

    private void RefreshPlot()
    {
        visiblePoints = FavoriteFilteredPoints();
        if (selectedSample is not null && !visiblePoints.ContainsKey(selectedSample))
        {
            SelectSample(null, false);
        }

        mainScreen.UpdatePlot(visiblePoints, sortedDistancesPerSample);
        // Treffer, die nicht mehr auf der Map sind (Favoritenfilter, neue Karte), fallen aus der Suche heraus
        UpdateSearchResults();
        searchIndex = selectedSample is null ? -1 : searchResults.IndexOf(selectedSample);
    }

    private void UpdateSearchResults()
    {
        searchResults = searchFilter is not { } query
            ? []
            : visiblePoints.Keys
                .Where(sample => MatchesSearch(sample, query))
                .OrderBy(sample => sample.FileName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(sample => sample.FullPath, StringComparer.OrdinalIgnoreCase)
                .ToList();
        mainScreen.SetSearchResults(searchFilter is null ? null : searchResults);
    }

    private void ResetState()
    {
        ApplyState(new UIState
        {
            FavoriteGroups = state.FavoriteGroups.ToDictionary(
                group => group.Key,
                group => group.Value.ToList(),
                StringComparer.Ordinal),
            // Theme und Bild sind Geschmack, keine Einstellungen zum Zurücksetzen; sie bleiben wie die Favoriten
            Theme = state.Theme,
            MapImagePath = state.MapImagePath,
            ShowMapImage = state.ShowMapImage,
            Pattern = state.Pattern
        });
        SetFavoriteGroupFilter(null);
        Send(new SaveUIState(CaptureState()));
    }

    private void ApplyState(UIState updatedState)
    {
        state.VisualisationWeights = updatedState.VisualisationWeights ?? new VisualisationWeights();
        state.NearestNeighboursCount = updatedState.NearestNeighboursCount;
        state.MaxSampleLengthSeconds = updatedState.MaxSampleLengthSeconds;
        state.PlaySamplesOnClick = updatedState.PlaySamplesOnClick;
        state.ShowSampleNames = updatedState.ShowSampleNames;
        state.ColorByCategory = updatedState.ColorByCategory;
        state.PreviewVolume = Math.Clamp(updatedState.PreviewVolume, 0, 100);
        state.FavoriteGroups = updatedState.FavoriteGroups ?? new Dictionary<string, List<string>>(StringComparer.Ordinal);
        state.LeftSidebarWidth = ValidWidth(updatedState.LeftSidebarWidth, 260);
        state.RightSidebarWidth = ValidWidth(updatedState.RightSidebarWidth, 280);
        state.Theme = ThemeResources.Find(updatedState.Theme).Name;
        state.MapImagePath = updatedState.MapImagePath;
        state.ShowMapImage = updatedState.ShowMapImage && updatedState.MapImagePath is not null;
        state.Pattern = (updatedState.Pattern ?? new PatternState()).Normalized();
        patternTransport.Update(state.Pattern, state.PreviewVolume);
        if (ThemeResources.Current.Name != state.Theme)
        {
            ThemeResources.ApplyTheme(state.Theme);
        }

        mainScreen.ApplyState(state);
    }

    private UIState CaptureState()
    {
        var (leftWidth, rightWidth) = mainScreen.GetSidebarWidths();
        state.LeftSidebarWidth = ValidWidth(leftWidth, 260);
        state.RightSidebarWidth = ValidWidth(rightWidth, 280);
        state.NearestNeighboursCount = mainScreen.NearestNeighboursCount;
        state.VisualisationWeights = mainScreen.GetVisualisationWeights();
        state.MaxSampleLengthSeconds = mainScreen.MaxSampleLengthSeconds;
        return new UIState
        {
            // VisualisationWeights ist unveränderlich, deshalb ist keine Kopie nötig
            VisualisationWeights = state.VisualisationWeights,
            NearestNeighboursCount = state.NearestNeighboursCount,
            PlaySamplesOnClick = state.PlaySamplesOnClick,
            ShowSampleNames = state.ShowSampleNames,
            ColorByCategory = state.ColorByCategory,
            PreviewVolume = state.PreviewVolume,
            FavoriteGroups = state.FavoriteGroups.ToDictionary(
                group => group.Key,
                group => group.Value.ToList(),
                StringComparer.Ordinal),
            LeftSidebarWidth = state.LeftSidebarWidth,
            RightSidebarWidth = state.RightSidebarWidth,
            MaxSampleLengthSeconds = state.MaxSampleLengthSeconds,
            Theme = state.Theme,
            MapImagePath = state.MapImagePath,
            ShowMapImage = state.ShowMapImage,
            Pattern = mainScreen.Pattern
        };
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
