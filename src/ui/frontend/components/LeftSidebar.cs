using System.Globalization;
using _3SK.ANALYSIS;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia;

namespace _3SK.UI;
public class LeftSidebar : Sidebar
{
    private readonly PathInputField pathInput;
    private readonly StackPanel featureList;
    private readonly NumericUpDown neighbourCountInput;
    private uint lastNeighbourCount;
    private bool settingNeighbourCount;

    // Stufen des Längen-Sliders in Sekunden. Feste Stufen statt stufenlos, weil Samples von Bruchteilen
    // einer Sekunde bis zu Minuten reichen; die letzte Stufe hinter dem Array heißt "keine Grenze".
    private static readonly double[] MaxLengthSteps = [0.5, 1, 2, 3, 5, 10, 15, 30, 60];
    private readonly Slider maxLengthSlider;
    private readonly TextBlock maxLengthLabel;

    public event Action<string>? SampleRootChanged;
    public event Action<VisualisationWeights, uint>? PlotUpdateRequested;
    public event Action<VisualisationWeights>? WeightsChanged;
    public event Action<uint>? NeighbourCountChanged;

    public uint NearestNeighboursCount =>
        decimal.TryParse(neighbourCountInput.Text, neighbourCountInput.ParsingNumberStyle,
            neighbourCountInput.NumberFormat, out var count)
            ? (uint)Math.Clamp(count, neighbourCountInput.Minimum, neighbourCountInput.Maximum)
            : lastNeighbourCount;

    // null heißt keine Grenze
    public double? MaxSampleLengthSeconds
    {
        get
        {
            var step = (int)Math.Round(maxLengthSlider.Value);
            return step < MaxLengthSteps.Length ? MaxLengthSteps[step] : null;
        }
    }

    public LeftSidebar(VisualisationWeights weights, uint nearestNeighboursCount, double? maxSampleLengthSeconds = null)
    {
        pathInput = new PathInputField(path => SampleRootChanged?.Invoke(path));
        featureList = new StackPanel { Spacing = 10 };
        neighbourCountInput = new NumericUpDown
        {
            Minimum = 0,
            Increment = 1,
            FormatString = "0",
            ParsingNumberStyle = NumberStyles.Integer,
            ClipValueToMinMax = true,
            ShowButtonSpinner = true,
            Width = 84
        };
        AutomationProperties.SetName(neighbourCountInput, "Nearest neighbours");
        neighbourCountInput.ValueChanged += (_, _) =>
        {
            if (neighbourCountInput.Value is { } count)
            {
                lastNeighbourCount = (uint)count;
                // Die Nachbaranzahl wirkt sofort, ohne "Update visualization"; nicht beim Setzen von außen
                if (!settingNeighbourCount)
                {
                    NeighbourCountChanged?.Invoke(lastNeighbourCount);
                }
            }
        };
        SetNearestNeighboursCount(nearestNeighboursCount);

        var updateButton = new Button
        {
            Content = "Update visualization",
            Classes = { "Flat" },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        updateButton.Click += (_, _) =>
            PlotUpdateRequested?.Invoke(GetWeights(), NearestNeighboursCount);

        maxLengthLabel = new TextBlock
        {
            FontFamily = ThemeResources.DisplayFont,
            Foreground = new SolidColorBrush(ThemeResources.SeaglassColor),
            VerticalAlignment = VerticalAlignment.Center
        };
        maxLengthSlider = new Slider
        {
            Minimum = 0,
            Maximum = MaxLengthSteps.Length,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            SmallChange = 1,
            LargeChange = 1
        };
        AutomationProperties.SetName(maxLengthSlider, "Maximum sample length");
        maxLengthSlider.ValueChanged += (_, _) => UpdateMaxLengthLabel();
        SetMaxSampleLength(maxSampleLengthSeconds);
        var maxLengthHeader = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            Children = { ThemeResources.SectionTitle("Maximum sample length"), maxLengthLabel }
        };
        Grid.SetColumn(maxLengthLabel, 1);

        var resetWeightsButton = new Button { Content = "Reset weights" };
        resetWeightsButton.Click += (_, _) =>
        {
            var resetWeights = GetWeights().FeatureWeights.Keys
                .ToDictionary(featureName => featureName, _ => 1.0, StringComparer.Ordinal);
            BuildFeatureControls(resetWeights);
            WeightsChanged?.Invoke(GetWeights());
        };

        BuildFeatureControls(weights.FeatureWeights);
        var scrollableControls = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(16, 16, 16, 12),
                Spacing = 8,
                Children =
                {
                    ThemeResources.SectionTitle("Sample folder"),
                    pathInput,
                    new Border { Height = 12 },
                    ThemeResources.SectionTitle("Feature weights"),
                    Hint("How much each feature counts when samples are placed on the map."),
                    resetWeightsButton,
                    featureList,
                    new Border { Height = 12 },
                    maxLengthHeader,
                    Hint("Longer samples are hidden from the map."),
                    maxLengthSlider
                }
            }
        };

        var neighbourLabel = ThemeResources.SectionTitle("Nearest neighbours");
        neighbourLabel.TextWrapping = TextWrapping.Wrap;
        neighbourLabel.VerticalAlignment = VerticalAlignment.Center;
        var neighbourControls = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children = { neighbourLabel }
        };
        var neighbourFrame = ThemeResources.Framed(neighbourCountInput);
        Grid.SetColumn(neighbourFrame, 1);
        neighbourControls.Children.Add(neighbourFrame);

        var footer = new Border
        {
            BorderBrush = ThemeResources.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 12, 16, 16),
            Child = new StackPanel
            {
                Spacing = 12,
                Children = { neighbourControls, updateButton }
            }
        };
        Grid.SetRow(footer, 1);

        Child = new Grid
        {
            RowDefinitions = new RowDefinitions("*, Auto"),
            Children = { scrollableControls, footer }
        };
    }

    private static TextBlock Hint(string text) => new()
    {
        Text = text,
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        Foreground = ThemeResources.SecondaryText,
        Margin = new Thickness(0, -4, 0, 4)
    };

    public void SetSampleRoot(string path) => pathInput.SetPath(path);

    public void ApplyState(VisualisationWeights weights, uint nearestNeighboursCount, double? maxSampleLengthSeconds = null)
    {
        SetNearestNeighboursCount(nearestNeighboursCount);
        SetMaxSampleLength(maxSampleLengthSeconds);
        BuildFeatureControls(weights.FeatureWeights);
    }

    public void SetNearestNeighboursCount(uint count)
    {
        // Preserve counts above 100 from existing settings.
        settingNeighbourCount = true;
        try
        {
            neighbourCountInput.Maximum = Math.Max(100u, count);
            neighbourCountInput.Value = count;
        }
        finally
        {
            settingNeighbourCount = false;
        }

        lastNeighbourCount = count;
    }

    // Gespeicherte Werte zwischen zwei Stufen landen auf der nächstgrößeren, damit kein Sample verschwindet,
    // das vorher sichtbar war
    public void SetMaxSampleLength(double? seconds)
    {
        var step = seconds is { } value ? Array.FindIndex(MaxLengthSteps, limit => limit >= value) : -1;
        maxLengthSlider.Value = step < 0 ? MaxLengthSteps.Length : step;
        UpdateMaxLengthLabel();
    }

    private void UpdateMaxLengthLabel() =>
        maxLengthLabel.Text = MaxSampleLengthSeconds is { } seconds ? $"Up to {seconds:0.#} s" : "No limit";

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
