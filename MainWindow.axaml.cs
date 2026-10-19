using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using audioDWTvisualisation.Audio;
using audioDWTvisualisation.Dwt;
using audioDWTvisualisation.Visualization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace audioDWTvisualisation;

public partial class MainWindow : Window
{
    private IReadOnlyList<AudioSample> _samples = Array.Empty<AudioSample>();
    private IReadOnlyList<string> _loadErrors = Array.Empty<string>();
    private IReadOnlyList<PlotPoint> _points = Array.Empty<PlotPoint>();
    private string? _sampleDirectory;
    private readonly WavPlaybackService _playback = new();
    private double _zoom = 1;
    private Vector _pan;
    private Point _panStartPointer;
    private Vector _panStartOffset;
    private bool _isPanning;
    private bool _isLoading;

    // parameter
    private const double ZOOM_IN_LIMIT = 10000.0;
    private const double ZOOM_OUT_LIMIT = 0.2;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadSamplesAsync();
        Closed += (_, _) => _playback.Dispose();
    }

    private async void ReloadSamples_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        await LoadSamplesAsync();
    }

    private async Task LoadSamplesAsync()
    {
        if (_isLoading)
            return;

        _isLoading = true;
        ReloadButton.IsEnabled = false;
        NormalizeToggle.IsEnabled = false;
        StatusText.Text = "Reading WAV files and calculating transforms...";

        try
        {
            var sampleDirectory = FindSamplesDirectory();
            if (sampleDirectory is null)
            {
                _sampleDirectory = null;
                _samples = Array.Empty<AudioSample>();
                _loadErrors = Array.Empty<string>();
                _points = Array.Empty<PlotPoint>();
                CountText.Text = "0 FILES";
                StatusText.Text = "No samples folder found. Create ./samples and add WAV files.";
                RenderPlot();
                return;
            }

            var result = await Task.Run(() => AnalyzeSamples(sampleDirectory));
            _sampleDirectory = sampleDirectory;
            _samples = result.Samples;
            _loadErrors = result.Errors;
            var samples = _samples;
            var normalize = NormalizeToggle.IsChecked == true;
            _points = await Task.Run(() => ProjectSamples(samples, normalize));
            _zoom = 1;
            _pan = default;
            CountText.Text = $"{_points.Count} FILE{(_points.Count == 1 ? "" : "S")}";
            UpdateAnalysisStatus();
            RenderPlot();
        }
        catch (Exception exception)
        {
            _points = Array.Empty<PlotPoint>();
            _samples = Array.Empty<AudioSample>();
            CountText.Text = "0 FILES";
            StatusText.Text = $"Could not load samples: {exception.Message}";
            RenderPlot();
        }
        finally
        {
            _isLoading = false;
            ReloadButton.IsEnabled = true;
            NormalizeToggle.IsEnabled = _samples.Count > 0;
        }
    }

    private async void NormalizeCoefficients_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isLoading || _samples.Count == 0)
            return;

        NormalizeToggle.IsEnabled = false;
        StatusText.Text = "Recalculating coefficient distances...";
        try
        {
            var samples = _samples;
            var normalize = NormalizeToggle.IsChecked == true;
            _points = await Task.Run(() => ProjectSamples(samples, normalize));
            RenderPlot();
            UpdateAnalysisStatus();
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Could not update coefficient distances: {exception.Message}";
        }
        finally
        {
            NormalizeToggle.IsEnabled = _samples.Count > 0;
        }
    }

    private void UpdateAnalysisStatus()
    {
        var normalization = NormalizeToggle.IsChecked == true ? "unit-L2 coefficients" : "raw coefficients";
        StatusText.Text = _loadErrors.Count == 0
            ? $"{_sampleDirectory}  ·  Haar DWT, mono audio, Euclidean distance on {normalization}"
            : $"Loaded {_points.Count} file(s); skipped {_loadErrors.Count}: {string.Join("; ", _loadErrors)}";
    }

    private static string? FindSamplesDirectory()
    {
        var candidates = new List<string>
        {
            Path.Combine(Directory.GetCurrentDirectory(), "samples"),
            Path.Combine(AppContext.BaseDirectory, "samples")
        };

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            candidates.Add(Path.Combine(directory.FullName, "samples"));
            directory = directory.Parent;
        }

        return candidates.FirstOrDefault(Directory.Exists);
    }

    private static (IReadOnlyList<AudioSample> Samples, IReadOnlyList<string> Errors) AnalyzeSamples(string directory)
    {
        var audioSamples = new List<AudioSample>();
        var errors = new List<string>();

        foreach (var path in Directory.EnumerateFiles(directory, "*.wav", SearchOption.TopDirectoryOnly)
                     .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var samples = WavReader.ReadMonoSamples(path);
                if (samples.Length == 0)
                {
                    errors.Add($"{Path.GetFileName(path)} is empty");
                    continue;
                }

                audioSamples.Add(new AudioSample(Path.GetFileName(path), path, HaarDwt.Transform(samples)));
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(path)}: {exception.Message}");
            }
        }

        return (audioSamples, errors);
    }

    private static IReadOnlyList<PlotPoint> ProjectSamples(IReadOnlyList<AudioSample> samples, bool normalize)
    {
        var vectors = samples
            .Select(sample => normalize ? NormalizeCoefficients(sample.Coefficients) : sample.Coefficients)
            .ToArray();
        var distances = CoefficientDistances(vectors);
        var coordinates = ClassicalMds.Project(distances);
        return samples
            .Select((sample, index) => new PlotPoint(sample.Name, sample.FilePath, coordinates[index].X, coordinates[index].Y))
            .ToArray();
    }

    private static double[] NormalizeCoefficients(double[] coefficients)
    {
        var squaredNorm = 0d;
        foreach (var coefficient in coefficients)
            squaredNorm += coefficient * coefficient;

        var norm = Math.Sqrt(squaredNorm);
        if (norm == 0 || !double.IsFinite(norm))
            return coefficients;

        var normalized = new double[coefficients.Length];
        for (var index = 0; index < coefficients.Length; index++)
            normalized[index] = coefficients[index] / norm;
        return normalized;
    }

    private static double[,] CoefficientDistances(IReadOnlyList<double[]> vectors)
    {
        var distances = new double[vectors.Count, vectors.Count];
        for (var left = 0; left < vectors.Count; left++)
        {
            for (var right = left + 1; right < vectors.Count; right++)
            {
                var leftVector = vectors[left];
                var rightVector = vectors[right];
                var squaredDistance = 0d;
                for (var index = 0; index < Math.Max(leftVector.Length, rightVector.Length); index++)
                {
                    var difference = (index < leftVector.Length ? leftVector[index] : 0d)
                                     - (index < rightVector.Length ? rightVector[index] : 0d);
                    squaredDistance += difference * difference;
                }

                distances[left, right] = distances[right, left] = Math.Sqrt(squaredDistance);
            }
        }

        return distances;
    }

    private void PlotCanvas_SizeChanged(object? sender, SizeChangedEventArgs e) => RenderPlot();

    private void PlotCanvas_PointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (_points.Count == 0 || e.Delta.Y == 0)
            return;

        var oldZoom = _zoom;
        _zoom = Math.Clamp(_zoom * Math.Pow(1.2, e.Delta.Y), ZOOM_OUT_LIMIT, ZOOM_IN_LIMIT);
        var ratio = _zoom / oldZoom;
        var pointer = e.GetPosition(PlotCanvas);
        var centerX = PlotCanvas.Bounds.Width / 2;
        var centerY = PlotCanvas.Bounds.Height / 2;
        _pan = new Vector(
            pointer.X - centerX - (pointer.X - centerX - _pan.X) * ratio,
            pointer.Y - centerY - (pointer.Y - centerY - _pan.Y) * ratio);
        RenderPlot();
        e.Handled = true;
    }

    private async void PlotCanvas_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var properties = e.GetCurrentPoint(PlotCanvas).Properties;
        if (properties.IsRightButtonPressed)
        {
            _isPanning = true;
            _panStartPointer = e.GetPosition(PlotCanvas);
            _panStartOffset = _pan;
            e.Pointer.Capture(PlotCanvas);
            e.Handled = true;
            return;
        }

        if (!properties.IsLeftButtonPressed || _points.Count == 0)
            return;

        var pointer = e.GetPosition(PlotCanvas);
        var point = _points
            .Select(candidate => (Point: candidate, Position: GetScreenPosition(candidate)))
            .Select(candidate => (candidate.Point, Distance: Math.Sqrt(
                Math.Pow(candidate.Position.X - pointer.X, 2) + Math.Pow(candidate.Position.Y - pointer.Y, 2))))
            .Where(candidate => candidate.Distance <= 18)
            .OrderBy(candidate => candidate.Distance)
            .Select(candidate => candidate.Point)
            .FirstOrDefault();

        if (point is null)
            return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            var sample = _samples.FirstOrDefault(candidate => candidate.FilePath == point.FilePath);
            if (sample is not null)
            {
                var dialog = new DwtCoefficientsWindow(sample.Name, sample.Coefficients);
                await dialog.ShowDialog(this);
            }

            e.Handled = true;
            return;
        }

        try
        {
            var playing = _playback.Toggle(point.FilePath);
            StatusText.Text = playing is null ? "Playback stopped" : $"Playing: {point.Name}";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Could not play {point.Name}: {exception.Message}";
        }

        e.Handled = true;
    }

    private void PlotCanvas_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isPanning)
            return;

        var pointer = e.GetPosition(PlotCanvas);
        var delta = pointer - _panStartPointer;
        _pan = _panStartOffset + new Vector(delta.X, delta.Y);
        RenderPlot();
        e.Handled = true;
    }

    private void PlotCanvas_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isPanning)
            return;

        _isPanning = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void RenderPlot()
    {
        if (!IsInitialized || PlotCanvas.Bounds.Width <= 0 || PlotCanvas.Bounds.Height <= 0)
            return;

        PlotCanvas.Children.Clear();
        EmptyText.IsVisible = _points.Count == 0;
        if (_points.Count == 0)
        {
            Canvas.SetLeft(EmptyText, Math.Max(20, (PlotCanvas.Bounds.Width - 340) / 2));
            Canvas.SetTop(EmptyText, Math.Max(20, (PlotCanvas.Bounds.Height - 24) / 2));
            PlotCanvas.Children.Add(EmptyText);
            return;
        }

        var width = PlotCanvas.Bounds.Width;
        var height = PlotCanvas.Bounds.Height;
        const double margin = 72;
        var minX = _points.Min(point => point.X);
        var maxX = _points.Max(point => point.X);
        var minY = _points.Min(point => point.Y);
        var maxY = _points.Max(point => point.Y);
        var scaleX = (width - 2 * margin) / Math.Max(maxX - minX, 1e-9);
        var scaleY = (height - 2 * margin) / Math.Max(maxY - minY, 1e-9);
        var scale = Math.Max(0, Math.Min(scaleX, scaleY));
        var centerX = width / 2;
        var centerY = height / 2;
        var dataCenterX = (minX + maxX) / 2;
        var dataCenterY = (minY + maxY) / 2;

        foreach (var point in _points)
        {
            var (x, y) = GetScreenPosition(point, scale, dataCenterX, dataCenterY, centerX, centerY);
            var marker = new Avalonia.Controls.Shapes.Ellipse
            {
                Width = 12,
                Height = 12,
                Fill = new SolidColorBrush(Color.Parse("#E26D5A")),
                Stroke = new SolidColorBrush(Color.Parse("#FBFCFA")),
                StrokeThickness = 2
            };
            ToolTip.SetTip(marker, point.Name);
            Canvas.SetLeft(marker, x - 6);
            Canvas.SetTop(marker, y - 6);
            PlotCanvas.Children.Add(marker);

            var label = new TextBlock
            {
                Text = point.Name,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#29413D")),
                MaxWidth = Math.Max(90, width / 4),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Canvas.SetLeft(label, x + 10);
            Canvas.SetTop(label, y - 9);
            PlotCanvas.Children.Add(label);
        }
    }

    private Point GetScreenPosition(PlotPoint point)
    {
        var width = PlotCanvas.Bounds.Width;
        var height = PlotCanvas.Bounds.Height;
        const double margin = 72;
        var minX = _points.Min(candidate => candidate.X);
        var maxX = _points.Max(candidate => candidate.X);
        var minY = _points.Min(candidate => candidate.Y);
        var maxY = _points.Max(candidate => candidate.Y);
        var scale = Math.Min(
            (width - 2 * margin) / Math.Max(maxX - minX, 1e-9),
            (height - 2 * margin) / Math.Max(maxY - minY, 1e-9));
        return GetScreenPosition(point, scale, (minX + maxX) / 2, (minY + maxY) / 2, width / 2, height / 2);
    }

    private Point GetScreenPosition(PlotPoint point, double fitScale, double dataCenterX, double dataCenterY, double centerX, double centerY)
    {
        var scale = fitScale * _zoom;
        return new Point(
            centerX + (point.X - dataCenterX) * scale + _pan.X,
            centerY - (point.Y - dataCenterY) * scale + _pan.Y);
    }
}

internal sealed record PlotPoint(string Name, string FilePath, double X, double Y);
internal sealed record AudioSample(string Name, string FilePath, double[] Coefficients);