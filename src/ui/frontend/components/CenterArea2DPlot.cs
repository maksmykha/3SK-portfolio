using _3SK.DATA_CONTROL;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ScottPlot;
using ScottPlot.Avalonia;

namespace _3SK.UI;

public sealed class CenterArea2DPlot : Border
{
    private const double SampleHitRadius = 20;
    private const double SampleDragThreshold = 6;
    private readonly AvaPlot plot;
    private readonly TextBlock emptyMessage;
    private readonly TextBlock dragError = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Border dragFeedback;
    private Dictionary<FileIdentifier, (double x, double y)> points = new();
    private Dictionary<FileIdentifier, (FileIdentifier, double)[]> neighbours = new();
    private FileIdentifier? selectedSample;
    private FileIdentifier? neighbourSample;
    private uint neighbourCount;
    private SamplePress? samplePress;

    private sealed record SamplePress(FileIdentifier Sample, Point Origin, PointerPressedEventArgs Event)
    {
        public bool DragRequested { get; set; }
    }

    public event Action<FileIdentifier, bool>? SampleClicked;

    public CenterArea2DPlot(uint neighbourCount)
    {
        this.neighbourCount = neighbourCount;
        plot = new AvaPlot();
        plot.Menu?.Clear();
        plot.Plot.Axes.Bottom.TickLabelStyle.IsVisible = false;
        plot.Plot.Axes.Bottom.Label.IsVisible = false;
        plot.Plot.Axes.Bottom.MajorTickStyle.Length = 0;
        plot.Plot.Axes.Bottom.MinorTickStyle.Length = 0;
        plot.Plot.Axes.Bottom.LockSize(24);
        plot.Plot.Axes.Left.TickLabelStyle.IsVisible = false;
        plot.Plot.Axes.Left.Label.IsVisible = false;
        plot.Plot.Axes.Left.MajorTickStyle.Length = 0;
        plot.Plot.Axes.Left.MinorTickStyle.Length = 0;
        plot.Plot.Axes.Left.LockSize(24);
        emptyMessage = new TextBlock
        {
            Text = "No visualization data received yet.",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        dragFeedback = new Border
        {
            Child = dragError,
            Background = ThemeResources.Surface,
            Padding = new Thickness(10, 6),
            Margin = new Thickness(12),
            CornerRadius = new CornerRadius(6),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            IsVisible = false
        };
        Child = new Grid
        {
            Children =
            {
                plot,
                emptyMessage,
                dragFeedback
            }
        };

        // A left drag that starts on a sample belongs to the file, not to ScottPlot's pan gesture.
        AddHandler(PointerPressedEvent, OnSamplePointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnSamplePointerMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnSamplePointerReleased, RoutingStrategies.Tunnel);
        plot.PointerCaptureLost += (_, args) =>
        {
            if (samplePress?.Event.Pointer == args.Pointer)
            {
                samplePress = null;
            }
        };
        plot.AttachedToVisualTree += (_, _) => RenderPlot(autoScale: true);
    }

    public void SetNeighbourCount(uint count)
    {
        neighbourCount = count;
        RenderPlot();
    }

    public void UpdatePlot(
        Dictionary<FileIdentifier, (double x, double y)> scatterPlotData,
        Dictionary<FileIdentifier, (FileIdentifier, double)[]> sortedDistancesPerSample)
    {
        points = scatterPlotData;
        neighbours = sortedDistancesPerSample;
        if (samplePress is { } press && !points.ContainsKey(press.Sample))
        {
            EndSamplePress(press);
        }
        if (neighbourSample is not null && !points.ContainsKey(neighbourSample))
        {
            neighbourSample = null;
        }

        emptyMessage.IsVisible = points.Count == 0;
        RenderPlot(autoScale: true);
    }

    public void SetSelectedSample(FileIdentifier? sample, bool setNeighbourAnchor)
    {
        selectedSample = sample;
        if (setNeighbourAnchor)
        {
            neighbourSample = sample;
        }

        RenderPlot();
    }

    private void OnSamplePointerPressed(object? sender, PointerPressedEventArgs args)
    {
        if (samplePress is not null)
        {
            return;
        }

        var button = args.GetCurrentPoint(plot).Properties.PointerUpdateKind;
        if (button is not (PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed))
        {
            return;
        }

        dragFeedback.IsVisible = false;
        var position = args.GetPosition(plot);
        if (FindSample(position) is not { } sample)
        {
            return;
        }

        if (button == PointerUpdateKind.RightButtonPressed)
        {
            SampleClicked?.Invoke(sample, false);
            return;
        }

        args.Handled = true;
        plot.Focus();
        args.Pointer.Capture(plot);
        samplePress = new SamplePress(sample, position, args);
    }

    private async void OnSamplePointerMoved(object? sender, PointerEventArgs args)
    {
        if (samplePress is not { } press || args.Pointer != press.Event.Pointer)
        {
            return;
        }

        args.Handled = true;
        if (!args.GetCurrentPoint(plot).Properties.IsLeftButtonPressed)
        {
            EndSamplePress(press);
            return;
        }

        Vector movement = args.GetPosition(plot) - press.Origin;
        if (press.DragRequested || movement.SquaredLength < SampleDragThreshold * SampleDragThreshold)
        {
            return;
        }

        press.DragRequested = true;
        try
        {
            var storageProvider = TopLevel.GetTopLevel(plot)?.StorageProvider;
            var file = storageProvider is null ? null : await storageProvider.TryGetFileFromPathAsync(press.Sample.FullPath);
            if (!ReferenceEquals(samplePress, press))
            {
                return;
            }

            if (file is null)
            {
                ShowDragError("The sample file could not be opened for dragging.");
                return;
            }

            await SampleFileDrag.StartAsync(press.Event, file);
        }
        catch (Exception exception) when (SampleFileDrag.IsFileDragError(exception))
        {
            ShowDragError($"Could not drag sample: {exception.Message}");
        }
        finally
        {
            if (ReferenceEquals(samplePress, press))
            {
                EndSamplePress(press);
            }
        }
    }

    private void OnSamplePointerReleased(object? sender, PointerReleasedEventArgs args)
    {
        if (samplePress is not { } press || args.Pointer != press.Event.Pointer
            || args.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        args.Handled = true;
        EndSamplePress(press);
        Vector movement = args.GetPosition(plot) - press.Origin;
        if (!press.DragRequested && movement.SquaredLength < SampleDragThreshold * SampleDragThreshold)
        {
            SampleClicked?.Invoke(press.Sample, true);
        }
    }

    private void EndSamplePress(SamplePress press)
    {
        samplePress = null;
        if (press.Event.Pointer.Captured == plot)
        {
            press.Event.Pointer.Capture(null);
        }
    }

    private FileIdentifier? FindSample(Point position)
    {
        FileIdentifier? nearest = null;
        var nearestDistance = SampleHitRadius * SampleHitRadius;
        var displayScale = plot.DisplayScale;
        var dataRect = plot.Plot.LastRender.DataRect;
        foreach (var (sample, (x, y)) in points)
        {
            var pixel = plot.Plot.GetPixel(new Coordinates(x, y));
            if (!dataRect.Contains(pixel))
            {
                continue;
            }

            var dx = pixel.X / displayScale - position.X;
            var dy = pixel.Y / displayScale - position.Y;
            var distance = dx * dx + dy * dy;
            if (distance <= nearestDistance && (nearest is null || distance < nearestDistance))
            {
                nearest = sample;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private void ShowDragError(string message)
    {
        dragError.Text = message;
        dragFeedback.IsVisible = true;
    }

    private void RenderPlot(bool autoScale = false)
    {
        plot.Plot.Clear();

        if (points.Count > 0)
        {
            var orderedPoints = points.ToArray();
            var xValues = orderedPoints.Select(item => item.Value.x).ToArray();
            var yValues = orderedPoints.Select(item => item.Value.y).ToArray();
            var scatter = plot.Plot.Add.Scatter(xValues, yValues);
            var accent = ThemeResources.AccentColor;
            scatter.Color = new ScottPlot.Color(accent.R, accent.G, accent.B);
            scatter.MarkerSize = 8;
            scatter.LineWidth = 0;

            var darkMode = Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
            plot.Plot.Add.Plottable(new VisiblePointLabels(
                orderedPoints, darkMode ? ScottPlot.Colors.White : ScottPlot.Colors.Black));

            if (neighbourSample is not null)
            {
                DrawNeighbours(neighbourSample);
            }

            if (selectedSample is not null && points.TryGetValue(selectedSample, out var selected))
            {
                var highlight = plot.Plot.Add.Scatter(new[] { selected.x }, new[] { selected.y });
                highlight.MarkerSize = 13;
                highlight.LineWidth = 0;
            }
        }

        if (autoScale && points.Count > 0)
        {
            plot.Plot.Axes.AutoScale();
        }

        ApplyTheme();
        plot.Refresh();
    }

    private void DrawNeighbours(FileIdentifier sample)
    {
        if (neighbourCount == 0 || !neighbours.TryGetValue(sample, out var sorted) || sorted.Length == 0)
        {
            return;
        }

        foreach (var (neighbour, _) in sorted.Take((int)Math.Min(neighbourCount, (uint)sorted.Length)))
        {
            if (points.TryGetValue(neighbour, out var location)
                && points.TryGetValue(sample, out var selected))
            {
                var line = plot.Plot.Add.Line(selected.x, selected.y, location.x, location.y);
                line.LineWidth = 1.5f;
            }
        }
    }

    private void ApplyTheme()
    {
        var darkMode = Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
        var background = ScottPlot.Color.FromHex(darkMode ? "#282B32" : "#FAFAFA");
        plot.Plot.FigureBackground.Color = background;
        plot.Plot.DataBackground.Color = darkMode
            ? ScottPlot.Color.FromHex("#20232A")
            : ScottPlot.Color.FromHex("#FFFFFF");
        plot.Plot.Axes.Color(darkMode ? ScottPlot.Colors.White : ScottPlot.Colors.Black);
        plot.Plot.Grid.MajorLineColor = ScottPlot.Color.FromHex(darkMode ? "#3C414B" : "#D0D0D0");
    }
}
