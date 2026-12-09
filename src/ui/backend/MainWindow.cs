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
    private readonly DuplicatesScreen duplicatesScreen = new();
    // Wurde auf dem Duplikat-Bildschirm etwas gelöscht? Dann wird beim Verlassen neu gescannt.
    private bool deletedDuplicates;
    private readonly SampleAudioPlayer audioPlayer = new();
    // Pattern unter der Map; der Timer bewegt die Markierung des gerade gespielten Viertels
    private readonly PatternPlayer patternPlayer = new();
    private readonly DispatcherTimer patternPlayheadTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    // Sample, dessen Nachbarn gerade gezeigt werden (Rechtsklick), und diese Nachbarn
    private FileIdentifier? neighbourAnchor;
    private IReadOnlyList<FileIdentifier> anchorNeighbours = [];
    private Dictionary<FileIdentifier, (double x, double y)> allPoints = new();
    private Dictionary<FileIdentifier, (double x, double y)> visiblePoints = new();
    private Dictionary<FileIdentifier, (FileIdentifier, double)[]> sortedDistancesPerSample = new();
    private FileIdentifier? selectedSample;
    private string? activeFavoriteGroup;
    private long playbackGeneration;
    private long sampleDetailsGeneration;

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

        Title = "SimpleSampleSeaKing";
        Background = ThemeResources.Water;
        Foreground = ThemeResources.PrimaryText;
        MinWidth = 900;
        MinHeight = 600;
        WindowState = WindowState.Maximized;

        mainScreen = new MainScreen(state);
        mainScreen.SampleRootChanged += UpdateSampleRoot;
        mainScreen.PlotUpdateRequested += RequestPlotUpdate;
        mainScreen.WeightsChanged += weights => state.VisualisationWeights = weights;
        mainScreen.SearchRequested += SearchSample;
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
            patternPlayer.Update(state.Pattern, state.PreviewVolume);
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
        mainScreen.NeighbourPlaybackRequested += (sample, shouldPlay) =>
        {
            if (shouldPlay)
            {
                SelectSample(sample, toggleNeighbourAnchor: false, playSample: true);
            }
            else
            {
                StopPlayback();
            }
        };
        mainScreen.NeighbourCountChanged += ChangeNeighbourCount;
        mainScreen.PatternChanged += ChangePattern;
        mainScreen.NeighboursChanged += (anchor, neighbours) =>
        {
            neighbourAnchor = anchor;
            anchorNeighbours = neighbours;
        };
        // Tunnel: Das Fenster sieht die Taste vor dem fokussierten Knopf, sonst würde Space z. B. den Knopf auslösen
        AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        mainScreen.PatternPlayRequested += SetPatternPlaying;
        mainScreen.PatternExportRequested += (path, fadeOut) =>
            mainScreen.SetPatternStatus(patternPlayer.Export(path, fadeOut) ?? $"Exported {Path.GetFileName(path)}.");
        patternPlayheadTimer.Tick += (_, _) => mainScreen.SetPatternPlayhead(patternPlayer.CurrentStep);
        mainScreen.DuplicatesRequested += ShowDuplicates;
        duplicatesScreen.DeleteRequested += sample =>
        {
            // Eine Datei, die gerade abgespielt wird, ist unter Windows gesperrt und ließe sich nicht löschen
            StopPlayback();
            deletedDuplicates = true;
            Send(new DeleteDuplicate(sample));
        };
        duplicatesScreen.BackRequested += HideDuplicates;
        duplicatesScreen.PlaybackRequested += sample =>
        {
            if (sample is null)
            {
                StopPlayback();
            }
            else
            {
                StartPlayback(sample);
            }
        };
        Content = mainScreen;

        Closed += (_, _) =>
        {
            StopPlayback();
            SetPatternPlaying(false);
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
            StopPlayback();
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
        StopPlayback();
        deletedDuplicates = false;
        duplicatesScreen.ShowLoading();
        Content = duplicatesScreen;
        Send(new RequestDuplicates());
    }

    // Zurück zum Hauptbildschirm. Wurden Dateien gelöscht, gleicht ein Rescan den Ordner ab,
    // danach schickt DataControl von sich aus einen aktualisierten Plot.
    private void HideDuplicates()
    {
        StopPlayback();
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
        StopPlayback();
        mainScreen.ShowLoading("Opening sample folder ...");
        Send(new UpdateSampleRoot(new FolderPath { Path = path }));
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
            case Shortcut.NextNeighbour:
                StepThroughNeighbours(1);
                break;
            case Shortcut.PreviousNeighbour:
                StepThroughNeighbours(-1);
                break;
            case Shortcut.PlaySelected:
                SetPlaybackState(true);
                break;
            case Shortcut.StopAll:
                StopPlayback();
                SetPatternPlaying(false);
                break;
            case Shortcut.TogglePattern:
                SetPatternPlaying(!patternPlayer.IsPlaying);
                break;
            case Shortcut.TogglePatternPanel:
                mainScreen.TogglePatternPanel();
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
    // Ohne Ausgangssample wird das ausgewählte Sample dazu, wie bei einem Rechtsklick.
    private void StepThroughNeighbours(int direction)
    {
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

    private void ChangePattern(PatternState pattern)
    {
        state.Pattern = pattern;
        ShowPatternLoadErrors(patternPlayer.Update(pattern, state.PreviewVolume));
    }

    private void ShowPatternLoadErrors(IReadOnlyList<string> failedSamples) =>
        mainScreen.SetPatternStatus(failedSamples.Count == 0
            ? null
            : $"Could not load {string.Join(", ", failedSamples)}.");

    private void SetPatternPlaying(bool play)
    {
        if (play)
        {
            try
            {
                patternPlayer.Start();
                patternPlayheadTimer.Start();
            }
            catch (Exception exception) when (exception is InvalidOperationException or PlatformNotSupportedException)
            {
                mainScreen.SetPatternStatus(exception.Message);
                play = false;
            }
        }

        if (!play)
        {
            patternPlayer.Stop();
            patternPlayheadTimer.Stop();
        }

        mainScreen.SetPatternPlaying(play);
    }

    private void SearchSample(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            mainScreen.SetSearchResult("Enter a sample identifier to search.");
            return;
        }

        var match = visiblePoints.Keys.FirstOrDefault(sample =>
            sample.FullPath.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            mainScreen.SetSearchResult("No matching sample identifier was found.");
            return;
        }

        SelectSample(match, toggleNeighbourAnchor: false);
        mainScreen.SetSearchResult("Sample selected.");
    }

    private void SelectSample(FileIdentifier? sample, bool toggleNeighbourAnchor, bool playSample = false)
    {
        StopPlayback();
        selectedSample = sample;
        mainScreen.SetSelectedSample(sample, toggleNeighbourAnchor);
        var generation = ++sampleDetailsGeneration;
        if (sample is not null)
        {
            _ = LoadSampleMetadataAsync(sample.FullPath, generation);
            _ = LoadWaveformAsync(sample.FullPath, generation);
        }

        if (playSample && sample is not null)
        {
            StartPlayback(sample);
        }
    }

    private async Task LoadSampleMetadataAsync(string path, long generation)
    {
        try
        {
            var metadata = await Task.Run(() =>
            {
                var file = new FileInfo(path);
                file.Refresh();
                return file.Exists
                    ? new SampleMetadata(file.FullName, file.Length, file.LastWriteTimeUtc)
                    : null;
            }).ConfigureAwait(false);

            Dispatcher.UIThread.Post(() =>
            {
                if (generation == sampleDetailsGeneration)
                {
                    mainScreen.SetSampleMetadata(metadata);
                }
            });
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (generation == sampleDetailsGeneration)
                {
                    mainScreen.SetSampleMetadata(null, exception.Message);
                }
            });
        }
    }

    private async Task LoadWaveformAsync(string path, long generation)
    {
        try
        {
            var waveform = await Task.Run(() => WaveformReader.Read(path)).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                if (generation == sampleDetailsGeneration)
                {
                    mainScreen.SetWaveform(waveform.Amplitudes, waveform.Duration);
                }
            });
        }
        catch (Exception exception) when (
            exception is IOException
            or InvalidDataException
            or UnauthorizedAccessException
            or NotSupportedException
            or ArgumentException)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (generation == sampleDetailsGeneration)
                {
                    mainScreen.SetWaveformError(exception.Message);
                }
            });
        }
    }

    private void SetPlaybackState(bool shouldPlay)
    {
        if (shouldPlay && selectedSample is not null)
        {
            StartPlayback(selectedSample);
        }
        else
        {
            StopPlayback();
        }
    }

    private void StartPlayback(FileIdentifier sample)
    {
        try
        {
            var playbackTask = audioPlayer.Play(sample, state.PreviewVolume);
            var generation = ++playbackGeneration;
            mainScreen.SetPlaybackState(isPlaying: true, playingSample: sample);
            duplicatesScreen.SetPlayingSample(sample);
            _ = ResetPlaybackStateWhenComplete(playbackTask, generation);
        }
        catch (Exception exception) when (
            exception is PlatformNotSupportedException
            or FileNotFoundException
            or InvalidOperationException)
        {
            ShowPlaybackStopped(exception.Message);
        }
    }

    private void StopPlayback()
    {
        playbackGeneration++;
        try
        {
            audioPlayer.Stop();
        }
        catch (InvalidOperationException exception)
        {
            ShowPlaybackStopped(exception.Message);
            return;
        }

        ShowPlaybackStopped();
    }

    // Hauptbildschirm und Duplikate-Screen teilen sich einen Player, beide zeigen den Zustand an
    private void ShowPlaybackStopped(string? errorMessage = null)
    {
        mainScreen.SetPlaybackState(isPlaying: false, errorMessage);
        duplicatesScreen.SetPlayingSample(null, errorMessage);
    }

    private async Task ResetPlaybackStateWhenComplete(Task playbackTask, long generation)
    {
        string? errorMessage = null;
        try
        {
            await playbackTask.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException)
        {
            errorMessage = exception.Message;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (generation == playbackGeneration)
            {
                ShowPlaybackStopped(errorMessage);
            }
        });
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

    private void RefreshPlot()
    {
        if (activeFavoriteGroup is null)
        {
            visiblePoints = allPoints;
        }
        else if (state.FavoriteGroups.TryGetValue(activeFavoriteGroup, out var samples))
        {
            var favoritePaths = new HashSet<string>(samples, StringComparer.OrdinalIgnoreCase);
            visiblePoints = allPoints
                .Where(point => favoritePaths.Contains(point.Key.FullPath))
                .ToDictionary(point => point.Key, point => point.Value);
        }
        else
        {
            visiblePoints = allPoints;
        }

        if (selectedSample is not null && !visiblePoints.ContainsKey(selectedSample))
        {
            SelectSample(null, false);
        }

        mainScreen.UpdatePlot(visiblePoints, sortedDistancesPerSample);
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
        ShowPatternLoadErrors(patternPlayer.Update(state.Pattern, state.PreviewVolume));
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
