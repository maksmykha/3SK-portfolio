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
    private IReadOnlyList<PlotPoint> _points = Array.Empty<PlotPoint>();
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
        StatusText.Text = "Reading WAV files and calculating transforms...";

        try
        {
            var sampleDirectory = FindSamplesDirectory();
            if (sampleDirectory is null)
            {
                _points = Array.Empty<PlotPoint>();
                CountText.Text = "0 FILES";
                StatusText.Text = "No samples folder found. Create ./samples and add WAV files.";
                RenderPlot();
                return;
            }

            var result = await Task.Run(() => AnalyzeSamples(sampleDirectory));
            _points = result.Points;
            _zoom = 1;
            _pan = default;
            CountText.Text = $"{_points.Count} FILE{(_points.Count == 1 ? "" : "S")}";
            StatusText.Text = result.Errors.Count == 0
                ? $"{sampleDirectory}  ·  Haar DWT, mono audio, Euclidean coefficient distance"
                : $"Loaded {_points.Count} file(s); skipped {result.Errors.Count}: {string.Join("; ", result.Errors)}";
            RenderPlot();
        }
        catch (Exception exception)
        {
            _points = Array.Empty<PlotPoint>();
            CountText.Text = "0 FILES";
            StatusText.Text = $"Could not load samples: {exception.Message}";
            RenderPlot();
        }
        finally
        {
            _isLoading = false;
            ReloadButton.IsEnabled = true;
        }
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

    private static (IReadOnlyList<PlotPoint> Points, IReadOnlyList<string> Errors) AnalyzeSamples(string directory)
    {
        var coefficients = new List<(string Name, string Path, double[] Values)>();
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

                coefficients.Add((Path.GetFileName(path), path, HaarDwt.Transform(samples)));
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(path)}: {exception.Message}");
            }
        }

        var distances = CoefficientDistances(coefficients.Select(item => item.Values).ToArray());
        var coordinates = ClassicalMds.Project(distances);
        var points = coefficients.Select((item, index) => new PlotPoint(item.Name, item.Path, coordinates[index].X, coordinates[index].Y)).ToArray();
        return (points, errors);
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

    private void PlotCanvas_PointerPressed(object? sender, PointerPressedEventArgs e)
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