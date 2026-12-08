using System.Globalization;
using _3SK.ANALYSIS;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;

namespace _3SK.UI;
public class LeftSidebar : Sidebar
{
    private readonly PathInputField pathInput;
    private readonly StackPanel featureList;
    private readonly NumericUpDown neighbourCountInput;
    private uint lastNeighbourCount;

    public event Action<string>? SampleRootChanged;
    public event Action<VisualisationWeights, uint>? PlotUpdateRequested;
    public event Action<VisualisationWeights>? WeightsChanged;

    public uint NearestNeighboursCount =>
        decimal.TryParse(neighbourCountInput.Text, neighbourCountInput.ParsingNumberStyle,
            neighbourCountInput.NumberFormat, out var count)
            ? (uint)Math.Clamp(count, neighbourCountInput.Minimum, neighbourCountInput.Maximum)
            : lastNeighbourCount;

    public LeftSidebar(VisualisationWeights weights, uint nearestNeighboursCount)
    {
        pathInput = new PathInputField(path => SampleRootChanged?.Invoke(path));
        featureList = new StackPanel { Spacing = 2 };
        neighbourCountInput = new NumericUpDown
        {
            Minimum = 0,
            Increment = 1,
            FormatString = "0",
            ParsingNumberStyle = NumberStyles.Integer,
            ClipValueToMinMax = true,
            ShowButtonSpinner = true
        };
        AutomationProperties.SetName(neighbourCountInput, "Nearest neighbours");
        neighbourCountInput.ValueChanged += (_, _) =>
        {
            if (neighbourCountInput.Value is { } count)
            {
                lastNeighbourCount = (uint)count;
            }
        };
        SetNearestNeighboursCount(nearestNeighboursCount);

        var updateButton = new Button
        {
            Content = "Update visualization",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        updateButton.Click += (_, _) =>
            PlotUpdateRequested?.Invoke(GetWeights(), NearestNeighboursCount);

        BuildFeatureControls(weights.FeatureWeights);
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
                    new TextBlock { Text = "Nearest neighbours", FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    neighbourCountInput,
                    updateButton
                }
            }
        };
    }

    public void SetSampleRoot(string path) => pathInput.SetPath(path);

    public void ApplyState(VisualisationWeights weights, uint nearestNeighboursCount)
    {
        SetNearestNeighboursCount(nearestNeighboursCount);
        BuildFeatureControls(weights.FeatureWeights);
    }

    public void SetNearestNeighboursCount(uint count)
    {
        // Preserve counts above 100 from existing settings.
        neighbourCountInput.Maximum = Math.Max(100u, count);
        neighbourCountInput.Value = count;
        lastNeighbourCount = count;
    }

    public VisualisationWeights GetWeights()
    {
        return new VisualisationWeights(
            featureList.Children
                .OfType<FeatureControl>()
                .ToDictionary(control => control.FeatureName, control => control.Weight, StringComparer.Ordinal));
    }

    private void BuildFeatureControls(IReadOnlyDictionary<string, double> weights)
    {
        featureList.Children.Clear();
        var featureNames = FeatureTemplate.AnalysisQueue
            .Select(entry => entry.Item1.ToString())
            .Concat(weights.Keys)
            .Distinct(StringComparer.Ordinal);
        foreach (var featureName in featureNames)
        {
            var label = featureName switch
            {
                nameof(ShortTimeFourierTransform) => "Frequency spectrum (STFT)",
                nameof(DiscreteWaveletTransform) => "Wavelets",
                nameof(AmplitudeProfileDiscretization) => "Amplitude profile",
                nameof(DominantPitchDetection) => "Dominant pitches",
                nameof(NumericTransientAssessment) => "Transients",
                _ => featureName
            };
            var control = new FeatureControl(featureName, weights.GetValueOrDefault(featureName, 1.0), label);
            control.WeightChanged += (_, _) => WeightsChanged?.Invoke(GetWeights());
            featureList.Children.Add(control);
        }
    }
}
