using _3SK.ANALYSIS;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia;

namespace _3SK.UI;
public class LeftSidebar : Sidebar
{
    private readonly StackPanel featureList;
    // Sample-Ordner oben links: Ordnername, Kopieren und Browse
    private readonly PathInputField pathInput;
    private readonly NeighbourCountInput neighbourCountInput;

    // Stufen des Längen-Sliders in Sekunden. Feste Stufen statt stufenlos, weil Samples von Bruchteilen
    // einer Sekunde bis zu Minuten reichen; die letzte Stufe hinter dem Array heißt "keine Grenze".
    private static readonly double[] MaxLengthSteps = [0.5, 1, 2, 3, 5, 10, 15, 30, 60];
    private readonly Slider maxLengthSlider;
    private readonly TextBlock maxLengthLabel;

    // Dateityp-Filter unter der Längengrenze. Sichtbar nur, wenn der Ordner WAVs und MP3s enthält;
    // wirkt wie die Längengrenze mit "Update visualization"
    private readonly CheckBox showWavBox = new() { Content = "WAV", IsChecked = true };
    private readonly CheckBox showMp3Box = new() { Content = "MP3", IsChecked = true };
    // Erscheint, wenn der letzte angehakte Typ abgewählt wurde und deshalb der andere eingeschaltet ist.
    // Verschwindet mit dem nächsten Klick auf ein Häkchen oder auf "Update visualization".
    private readonly TextBlock sampleTypeHint = new()
    {
        FontSize = 12,
        Foreground = ThemeResources.Danger,
        TextWrapping = TextWrapping.Wrap,
        IsVisible = false
    };
    private readonly Control sampleTypeControls;

    public event Action<string>? SampleRootChanged;
    public event Action<VisualisationWeights>? PlotUpdateRequested;
    public event Action<VisualisationWeights>? WeightsChanged;
    public event Action<uint>? NeighbourCountChanged;

    public uint NearestNeighboursCount => neighbourCountInput.Count;

    // null heißt keine Grenze
    public double? MaxSampleLengthSeconds
    {
        get
        {
            var step = (int)Math.Round(maxLengthSlider.Value);
            return step < MaxLengthSteps.Length ? MaxLengthSteps[step] : null;
        }
    }

    public (bool Wav, bool Mp3) SampleTypeChoice => (showWavBox.IsChecked == true, showMp3Box.IsChecked == true);

    public (bool Wav, bool Mp3) ShownSampleTypes => sampleTypeControls.IsVisible ? SampleTypeChoice : (true, true);

    public LeftSidebar(VisualisationWeights weights, uint nearestNeighboursCount = 5, double? maxSampleLengthSeconds = null)
    {
        sampleTypeControls = CreateSampleTypeControls();
        neighbourCountInput = new NeighbourCountInput(nearestNeighboursCount);
        neighbourCountInput.CountChanged += count => NeighbourCountChanged?.Invoke(count);
        pathInput = new PathInputField(path => SampleRootChanged?.Invoke(path), compact: true);
        featureList = new StackPanel { Spacing = 10 };

        var updateButton = new Button
        {
            Content = "Update visualization",
            Classes = { "Flat" },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        updateButton.Click += (_, _) =>
        {
            // Mit dem Update gilt die Auswahl; der Hinweis zum automatisch eingeschalteten Typ hat sich erledigt
            sampleTypeHint.IsVisible = false;
            PlotUpdateRequested?.Invoke(GetWeights());
        };

        maxLengthLabel = new TextBlock
        {
            FontFamily = ThemeResources.DisplayFont,
            Foreground = ThemeResources.Accent,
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
        // Bei schmaler Seitenleiste bricht der Titel um, statt unter den Wert rechts zu laufen
        var maxLengthTitle = ThemeResources.SectionTitle("Maximum sample length");
        maxLengthTitle.TextWrapping = TextWrapping.Wrap;
        maxLengthTitle.VerticalAlignment = VerticalAlignment.Center;
        var maxLengthHeader = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children = { maxLengthTitle, maxLengthLabel }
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
                    maxLengthSlider,
                    sampleTypeControls
                }
            }
        };

        var footer = new Border
        {
            BorderBrush = ThemeResources.Border,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 12, 16, 16),
            Child = new StackPanel
            {
                Spacing = 12,
                Children = { CreateNeighbourControls(), updateButton }
            }
        };
        Grid.SetRow(footer, 1);

        Child = new Grid
        {
            RowDefinitions = new RowDefinitions("*, Auto"),
            Children = { scrollableControls, footer }
        };
    }

    private Control CreateNeighbourControls()
    {
        var label = ThemeResources.SectionTitle("Nearest neighbours");
        label.TextWrapping = TextWrapping.Wrap;
        label.VerticalAlignment = VerticalAlignment.Center;
        var controls = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children = { label, neighbourCountInput }
        };
        Grid.SetColumn(neighbourCountInput, 1);
        return controls;
    }

    private Control CreateSampleTypeControls()
    {
        // Mindestens ein Typ bleibt an, sonst wäre die Karte leer
        showWavBox.Click += (_, _) => KeepOneChecked(showWavBox, showMp3Box);
        showMp3Box.Click += (_, _) => KeepOneChecked(showMp3Box, showWavBox);
        var label = ThemeResources.SectionTitle("File types");
        label.VerticalAlignment = VerticalAlignment.Center;
        var boxes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { showWavBox, showMp3Box } };
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, Auto"),
            ColumnSpacing = 8,
            Children = { label, boxes }
        };
        Grid.SetColumn(boxes, 1);
        return new StackPanel
        {
            Spacing = 4,
            Margin = new Thickness(0, 12, 0, 0),
            IsVisible = false,
            Children = { row, sampleTypeHint }
        };
    }

    // Wird der letzte angehakte Typ abgewählt, wechselt der Filter auf den anderen und sagt das darunter
    private void KeepOneChecked(CheckBox clicked, CheckBox other)
    {
        var switched = clicked.IsChecked != true && other.IsChecked != true;
        if (switched)
        {
            other.IsChecked = true;
            sampleTypeHint.Text = $"At least one file type must be enabled, so {other.Content} was switched on.";
        }

        sampleTypeHint.IsVisible = switched;
        // Der Filter steht unten in der scrollbaren Liste; ohne Scrollen läge der Hinweis oft außer Sicht.
        // Erst nach dem nächsten Layout, vorher hat der eben eingeblendete Hinweis noch keine Position.
        if (switched)
        {
            Dispatcher.UIThread.Post(() => sampleTypeHint.BringIntoView(), DispatcherPriority.Loaded);
        }
    }

    public void SetSampleTypeFilterAvailable(bool available) => sampleTypeControls.IsVisible = available;

    public void SetSampleTypeChoice(bool showWav, bool showMp3)
    {
        showWavBox.IsChecked = showWav || !showMp3;
        showMp3Box.IsChecked = showMp3;
        sampleTypeHint.IsVisible = false;
    }

    private static TextBlock Hint(string text) => new()
    {
        Text = text,
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        Foreground = ThemeResources.SecondaryText,
        Margin = new Thickness(0, -4, 0, 4)
    };


    public void ApplyState(VisualisationWeights weights, uint nearestNeighboursCount, double? maxSampleLengthSeconds = null)
    {
        SetNearestNeighboursCount(nearestNeighboursCount);
        SetMaxSampleLength(maxSampleLengthSeconds);
        BuildFeatureControls(weights.FeatureWeights);
    }

    public void SetNearestNeighboursCount(uint count) => neighbourCountInput.SetCount(count);

    public void SetSampleRoot(string path) => pathInput.SetPath(path);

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
        // Gespeicherte Gewichte von Features, die 3SK kennt, aber gerade nicht analysiert (z. B. Transients), bekommen keinen Regler
        var analyzed = FeatureTemplate.AnalysisQueue.Select(entry => entry.Feature.ToString()).ToList();
        var featureNames = analyzed
            .Concat(weights.Keys.Where(name => !Enum.TryParse<IAudioFeature.Enum>(name, out _)))
            .Distinct(StringComparer.Ordinal);
        foreach (var featureName in featureNames)
        {
            var label = featureName switch
            {
                nameof(ShortTimeFourierTransform) => "Frequency spectrum (STFT)",
                nameof(DiscreteWaveletTransform) => "Wavelets",
                nameof(AmplitudeProfileDiscretization) => "Amplitude profile",
                nameof(DominantPitchDetection) => "Dominant pitch",
                nameof(NumericTransientAssessment) => "Transients",
                nameof(SampleDuration) => "Length",
                _ => featureName
            };
            var control = new FeatureControl(featureName, weights.GetValueOrDefault(featureName, 1.0), label);
            control.WeightChanged += (_, _) => WeightsChanged?.Invoke(GetWeights());
            featureList.Children.Add(control);
        }
    }
}
