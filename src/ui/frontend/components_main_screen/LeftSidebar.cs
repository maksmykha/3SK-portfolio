using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;

namespace _3SK.UI;
public class LeftSidebar : Sidebar
{
    private readonly PathInputField pathInput;
    private readonly StackPanel featureList;
    private readonly ComboBox neighbourCountSelector;
    private readonly TextBlock featureStatus;

    public event Action<string>? SampleRootChanged;
    public event Action<VisualisationWeights, uint>? PlotUpdateRequested;
    public event Action<VisualisationWeights>? WeightsChanged;

    public uint NearestNeighboursCount =>
        neighbourCountSelector.SelectedItem is uint count ? count : 0;

    public LeftSidebar(VisualisationWeights weights, uint nearestNeighboursCount)
    {
        pathInput = new PathInputField(path => SampleRootChanged?.Invoke(path));
        featureList = new StackPanel { Spacing = 2 };
        neighbourCountSelector = new ComboBox
        {
            ItemsSource = CreateNeighbourCountOptions(nearestNeighboursCount),
            SelectedItem = nearestNeighboursCount,
            IsEditable = false
        };
        featureStatus = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };

        var updateButton = new Button
        {
            Content = "Update visualization",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        updateButton.Click += (_, _) =>
            PlotUpdateRequested?.Invoke(GetWeights(), NearestNeighboursCount);

        BuildFeatureControls(weights.Values);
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

    public void ApplyState(VisualisationWeights weights, uint nearestNeighboursCount)
    {
        SetNearestNeighboursCount(nearestNeighboursCount);
        BuildFeatureControls(weights.Values);
    }

    public void SetNearestNeighboursCount(uint count)
    {
        neighbourCountSelector.ItemsSource = CreateNeighbourCountOptions(count);
        neighbourCountSelector.SelectedItem = count;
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

    private void BuildFeatureControls(IReadOnlyDictionary<string, double> weights)
    {
        featureList.Children.Clear();
        featureStatus.Text = weights.Count == 0
            ? "Feature definitions are not available yet."
            : string.Empty;
        featureStatus.IsVisible = weights.Count == 0;
        foreach (var feature in weights)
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