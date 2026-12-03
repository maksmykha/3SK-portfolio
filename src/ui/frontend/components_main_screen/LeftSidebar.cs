using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using _3SK.CONTRACTS;

namespace _3SK.UI;
public class LeftSidebar : Sidebar
{
    private readonly UIState state;
    private readonly PathInputField pathInput;
    private readonly StackPanel featureList;
    private readonly ComboBox neighbourCountSelector;
    private readonly TextBlock featureStatus;

    public event Action<VisualisationWeights>? WeightsChanged;

    public uint NearestNeighboursCount =>
        neighbourCountSelector.SelectedItem is uint count ? count : state.NearestNeighboursCount;

    public LeftSidebar(UIState state, Action<string> sampleRootChanged, Action requestPlotUpdate)
    {
        this.state = state;
        pathInput = new PathInputField(sampleRootChanged);
        featureList = new StackPanel { Spacing = 2 };
        neighbourCountSelector = new ComboBox
        {
            ItemsSource = CreateNeighbourCountOptions(state.NearestNeighboursCount),
            SelectedItem = state.NearestNeighboursCount,
            IsEditable = false
        };
        featureStatus = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };

        var updateButton = new Button
        {
            Content = "Update visualization",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        updateButton.Click += (_, _) => requestPlotUpdate();

        BuildFeatureControls();
        Child = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(12),
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Sample folder", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    pathInput,
                    new TextBlock { Text = "Feature weights", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    featureList,
                    featureStatus,
                    new TextBlock { Text = "Nearest neighbours", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    neighbourCountSelector,
                    updateButton
                }
            }
        };
    }

    public void SetSampleRoot(string path) => pathInput.SetPath(path);

    public void ApplyState(UIState updatedState)
    {
        state.VisualisationWeights = updatedState.VisualisationWeights;
        state.NearestNeighboursCount = updatedState.NearestNeighboursCount;
        neighbourCountSelector.ItemsSource = CreateNeighbourCountOptions(updatedState.NearestNeighboursCount);
        neighbourCountSelector.SelectedItem = updatedState.NearestNeighboursCount;
        BuildFeatureControls();
    }

    public VisualisationWeights GetWeights()
    {
        return new VisualisationWeights
        {
            Values = featureList.Children
                .OfType<FeatureControl>()
                .ToDictionary(control => control.FeatureName, control => control.Weight, StringComparer.Ordinal)
        };
    }

    private void BuildFeatureControls()
    {
        featureList.Children.Clear();
        featureStatus.Text = state.VisualisationWeights.Values.Count == 0
            ? "Feature definitions are not available yet."
            : string.Empty;
        featureStatus.IsVisible = state.VisualisationWeights.Values.Count == 0;
        foreach (var feature in state.VisualisationWeights.Values)
        {
            var control = new FeatureControl(feature.Key, feature.Value);
            control.WeightChanged += (_, _) => WeightsChanged?.Invoke(GetWeights());
            featureList.Children.Add(control);
        }
    }

    private static List<uint> CreateNeighbourCountOptions(uint currentCount)
    {
        var counts = Enumerable.Range(0, 101).Select(count => (uint)count).ToList();
        if (currentCount > 100)
        {
            counts.Add(currentCount);
        }

        return counts;
    }
}