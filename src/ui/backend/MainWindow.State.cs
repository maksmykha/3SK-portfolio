using _3SK.CONTRACTS;

namespace _3SK.UI;

public partial class MainWindow
{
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
        // Beides aus wäre eine leere Karte
        state.ShowWavSamples = updatedState.ShowWavSamples || !updatedState.ShowMp3Samples;
        state.ShowMp3Samples = updatedState.ShowMp3Samples;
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
        (state.ShowWavSamples, state.ShowMp3Samples) = mainScreen.SampleTypeChoice;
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
            ShowWavSamples = state.ShowWavSamples,
            ShowMp3Samples = state.ShowMp3Samples,
            Theme = state.Theme,
            MapImagePath = state.MapImagePath,
            ShowMapImage = state.ShowMapImage,
            Pattern = mainScreen.Pattern
        };
    }

    private static double ValidWidth(double width, double fallback) =>
        double.IsFinite(width) && width >= MainScreen.SidebarMinWidth && width <= 800 ? width : fallback;
}
