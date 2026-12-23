using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;

public partial class MainWindow
{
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
}
