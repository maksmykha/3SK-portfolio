using _3SK.DATA_CONTROL;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using ScottPlot;
using ScottPlot.Avalonia;

namespace _3SK.UI;

public sealed class CenterArea2DPlot : Border
{
    private readonly AvaPlot plot;
    private readonly TextBlock emptyMessage;
    private Dictionary<FileIdentifier, (double x, double y)> points = new();
    private Dictionary<FileIdentifier, (FileIdentifier, double)[]> neighbours = new();
    private FileIdentifier? selectedSample;
    private uint neighbourCount;
    private bool showNeighbours;

    public event Action<FileIdentifier?>? SampleSelected;
    public event Action<string>? SearchResultChanged;

    public CenterArea2DPlot(uint neighbourCount)
    {
        this.neighbourCount = neighbourCount;
        plot = new AvaPlot();
        emptyMessage = new TextBlock
        {
            Text = "No visualization data received yet.",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        Child = new Grid
        {
            Children =
            {
                plot,
                emptyMessage
            }
        };

        plot.PointerPressed += OnPointerPressed;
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
        if (selectedSample is not null && !points.ContainsKey(selectedSample))
        {
            selectedSample = null;
            SampleSelected?.Invoke(null);
        }

        emptyMessage.IsVisible = points.Count == 0;
        RenderPlot(autoScale: true);
    }

    public void SearchSample(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            SearchResultChanged?.Invoke("Enter a sample identifier to search.");
            return;
        }

        var match = points.Keys.FirstOrDefault(sample =>
            sample.ToString()?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);

        if (match is null)
        {
            SearchResultChanged?.Invoke("No matching sample identifier was found.");
            return;
        }

        selectedSample = match;
        showNeighbours = false;
        SampleSelected?.Invoke(match);
        SearchResultChanged?.Invoke("Sample selected.");
        RenderPlot();
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs args)
    {
        if (points.Count == 0)
        {
            return;
        }

        var properties = args.GetCurrentPoint(plot).Properties;
        if (!properties.IsLeftButtonPressed && !properties.IsRightButtonPressed)
        {
            return;
        }

        var position = args.GetPosition(plot);
        var nearestPoint = points
            .Select(point =>
            {
                var pixel = plot.Plot.GetPixel(new Coordinates(point.Value.x, point.Value.y));
                var deltaX = pixel.X - position.X;
                var deltaY = pixel.Y - position.Y;
                return (point.Key, DistanceSquared: deltaX * deltaX + deltaY * deltaY);
            })
            .MinBy(point => point.DistanceSquared);

        if (nearestPoint.DistanceSquared > 400)
        {
            return;
        }

        selectedSample = nearestPoint.Key;
        showNeighbours = properties.IsLeftButtonPressed;
        SampleSelected?.Invoke(nearestPoint.Key);
        RenderPlot();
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
            scatter.MarkerSize = 8;
            scatter.LineWidth = 0;

            var darkMode = Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
            foreach (var (sample, location) in orderedPoints)
            {
                var label = plot.Plot.Add.Text(sample.FileNameWithoutExtension, location.x, location.y);
                label.LabelFontSize = 10;
                label.LabelFontColor = darkMode ? ScottPlot.Colors.White : ScottPlot.Colors.Black;
                label.Alignment = Alignment.MiddleLeft;
                label.OffsetX = 5;
                label.OffsetY = -5;
            }

            if (selectedSample is not null && points.TryGetValue(selectedSample, out var selected))
            {
                if (showNeighbours)
                {
                    DrawNeighbours(selectedSample);
                }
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
        var background = ScottPlot.Color.FromHex(darkMode ? "#1E1E1E" : "#FAFAFA");
        plot.Plot.FigureBackground.Color = background;
        plot.Plot.DataBackground.Color = darkMode
            ? ScottPlot.Color.FromHex("#171717")
            : ScottPlot.Color.FromHex("#FFFFFF");
        plot.Plot.Axes.Color(darkMode ? ScottPlot.Colors.White : ScottPlot.Colors.Black);
        plot.Plot.Grid.MajorLineColor = ScottPlot.Color.FromHex(darkMode ? "#505050" : "#D0D0D0");
    }
}
