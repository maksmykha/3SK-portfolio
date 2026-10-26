using Avalonia.Controls;
using Avalonia.Platform.Storage;
using NAudio.Wave;
using WavAudioAnalyzer.Analysis;
using WavAudioAnalyzer.Audio;
using WavAudioAnalyzer.UI;

namespace WavAudioAnalyzer;

public sealed partial class MainWindow : Window
{
    private readonly AudioAnalysisService _analysisService = new();
    private readonly AudioSimilarityService _similarityService;
    private readonly List<AudioFile> _audioFiles = [];
    private readonly Dictionary<string, AnalysisMethod> _methodByLabel;

    public MainWindow()
    {
        InitializeComponent();
        _similarityService = new AudioSimilarityService(_analysisService);
        _methodByLabel = new Dictionary<string, AnalysisMethod>
        {
            ["Lautstärkeprofil"] = AnalysisMethod.VolumeProfile,
            ["Short Time Fourier Transform"] = AnalysisMethod.ShortTimeFourierTransform,
            ["Discrete Wavelet Transform"] = AnalysisMethod.DiscreteWaveletTransform,
            ["Dominant Pitch Detection"] = AnalysisMethod.DominantPitchDetection
        };
        AnalysisSelector.ItemsSource = _methodByLabel.Keys.ToArray();
        AnalysisSelector.SelectedIndex = 0;
        SimilarityPlotControl.AudioSelected += PlayAudio;
    }

    private async void SelectFilesClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "WAV-Audiodateien auswählen",
                AllowMultiple = true,
                FileTypeFilter =
                [
                    new FilePickerFileType("WAV-Audiodateien") { Patterns = ["*.wav", "*.WAV"] }
                ]
            });

            foreach (var file in files)
            {
                var path = file.Path.LocalPath;
                if (_audioFiles.Any(existing =>
                        string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                _audioFiles.Add(AudioFile.Load(path));
            }

            UpdateFileList();
            StatusText.Text = $"{_audioFiles.Count} Audiodatei(en) geladen.";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Dateien konnten nicht geladen werden: {exception.Message}";
        }
    }

    private async void AnalyzeClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_audioFiles.Count == 0)
        {
            StatusText.Text = "Bitte zuerst mindestens eine WAV-Datei auswählen.";
            return;
        }

        var files = _audioFiles.ToArray();
        try
        {
            var method = GetSelectedMethod();
            var parameters = GetParameters(method);
            var (results, points) = await Task.Run(() =>
            {
                var analyzed = new IAnalysisResult[files.Length]; 

                for(int i = 0; i < files.Length; i++)
                {
                    Dispatcher.Invoke(() => {StatusText.Text = $"Analysiere Datei {i+1}/{files.Length}";});
                    analyzed[i] = _analysisService.Analyze(files[i], method, parameters);
                }


                Dispatcher.Invoke(() => {StatusText.Text = $"Schritt (1/5)";});
                var similarityParameters = new SimilarityParameters(method, parameters);
                Dispatcher.Invoke(() => {StatusText.Text = $"Schritt (2/5)";});
                var distances = _similarityService.CreateDistanceMatrix(files, similarityParameters, this);
                Dispatcher.Invoke(() => {StatusText.Text = $"Schritt (3/5)";});
                var positions = AudioSimilarityService.CalculatePositions(distances);
                Dispatcher.Invoke(() => {StatusText.Text = $"Schritt (4/5)";});
                var mapPoints = positions.Select((position, index) =>
                    new SimilarityPlotPoint(files[index], position.X, position.Y)).ToArray();
                Dispatcher.Invoke(() => {StatusText.Text = $"Schritt (5/5)";});
                return (analyzed, mapPoints);
            });

            ResultsPanel.Children.Clear();
            for (var index = 0; index < files.Length; index++)
            {
                ResultsPanel.Children.Add(CreateResultColumn(files[index], results[index]));
            }

            SimilarityPlotControl.SetPoints(points);
            StatusText.Text = $"{files.Length} Audiodatei(en) analysiert.";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Die Analyse ist fehlgeschlagen: {exception.Message}";
        }
    }

    private void AnalysisSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (AnalysisSelector.SelectedIndex >= 0)
        {
            var method = GetSelectedMethod();
            VolumeParametersPanel.IsVisible = method == AnalysisMethod.VolumeProfile;
            StftParametersPanel.IsVisible = method == AnalysisMethod.ShortTimeFourierTransform;
            WaveletParametersPanel.IsVisible = method == AnalysisMethod.DiscreteWaveletTransform;
            PitchParametersPanel.IsVisible = method == AnalysisMethod.DominantPitchDetection;
            SimilarityDescription.Text =
                $"Ähnlichkeit anhand von „{AnalysisSelector.SelectedItem}“. Mausrad: Zoom, Ziehen: Verschieben.";
        }
    }

    private void UpdateFileList()
    {
        FileList.ItemsSource = _audioFiles.Select(file => file.Name).ToArray();
    }

    private Border CreateResultColumn(AudioFile audioFile, IAnalysisResult result)
    {
        var playButton = new Button
        {
            Content = audioFile.Name,
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Left
        };
        playButton.Click += (_, _) => PlayAudio(audioFile);
        return new Border
        {
            Width = 300,
            MinWidth = 280,
            Margin = new Avalonia.Thickness(4),
            Padding = new Avalonia.Thickness(8),
            BorderThickness = new Avalonia.Thickness(1),
            BorderBrush = Avalonia.Media.Brushes.Gray,
            Child = new StackPanel
            {
                Children =
                {
                    playButton,
                    new TextBlock
                    {
                        Text = result.ToDisplayText(),
                        FontFamily = new Avalonia.Media.FontFamily("Consolas"),
                        TextWrapping = Avalonia.Media.TextWrapping.NoWrap
                    }
                }
            }
        };
    }

    private AnalysisMethod GetSelectedMethod() =>
        _methodByLabel[(string)AnalysisSelector.SelectedItem!];

    private object GetParameters(AnalysisMethod method) =>
        method switch
        {
            AnalysisMethod.VolumeProfile => new VolumeProfileParameters(
                GetNumericValue(VolumeSamplingRate),
                VolumeNormalize.IsChecked == true,
                VolumeDerivative.IsChecked == true),
            AnalysisMethod.ShortTimeFourierTransform => new StftParameters(
                GetNumericValue(StftTimeResolution),
                GetNumericValue(StftFrequencyResolution)),
            AnalysisMethod.DiscreteWaveletTransform => new WaveletParameters(
                GetNumericValue(WaveletFrequencyLowerBound),
                GetNumericValue(WaveletFrequencyUpperBound)),
            AnalysisMethod.DominantPitchDetection => new PitchParameters(GetNumericValue(PitchCount)),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

    private static int GetNumericValue(NumericUpDown control) =>
        control.Value is { } value
            ? decimal.ToInt32(value)
            : throw new InvalidOperationException("Bitte für alle Parameter einen Wert eingeben.");

    private void PlayAudio(AudioFile audioFile)
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusText.Text = "Die Audiowiedergabe ist in diesem Prototyp derzeit nur unter Windows verfügbar.";
            return;
        }

        try
        {
            var output = new WaveOut();
            var reader = new AudioFileReader(audioFile.Path);
            output.Init(reader);
            output.PlaybackStopped += (_, _) =>
            {
                if (OperatingSystem.IsWindows())
                {
                    output.Dispose();
                }

                reader.Dispose();
            };
            output.Play();
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Wiedergabe fehlgeschlagen: {exception.Message}";
        }
    }
}
