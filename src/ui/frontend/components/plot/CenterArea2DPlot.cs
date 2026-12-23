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
    // Treffer der Suche (null: keine Suche). Alle anderen Punkte bleiben anklickbar, werden aber ausgeblendet.
    private HashSet<FileIdentifier>? searchResults;
    private FileIdentifier? neighbourSample;
    private FileIdentifier[] visibleNeighbours = [];
    private uint neighbourCount;
    private bool showSampleNames = true;
    private SamplePress? samplePress;
    private Avalonia.Media.Imaging.Bitmap? mapImage;
    // Färbung nach Sample-Art (Kick, Snare ...); die Art wird einmal pro neuer Karte aus dem Namen bestimmt
    private bool colorByCategory;
    private Dictionary<FileIdentifier, SampleCategory> categories = new();
    private readonly StackPanel legendRows = new() { Spacing = 3 };
    private readonly Border legend;

    // Zweites Merkmal neben der Farbe, damit die Art auch ohne Farbunterscheidung erkennbar ist.
    // Die Zeichen in der Legende entsprechen den Formen auf der Map.
    private static readonly (MarkerShape Shape, string Glyph)[] CategoryShapes =
    [
        (MarkerShape.FilledCircle, "●"),
        (MarkerShape.FilledSquare, "■"),
        (MarkerShape.FilledTriangleUp, "▲"),
        (MarkerShape.FilledDiamond, "◆"),
        (MarkerShape.FilledTriangleDown, "▼"),
        (MarkerShape.FilledCircle, "●")
    ];

    // Deckkraft des eigenen Bildes: kräftig genug zum Erkennen, blass genug, dass die Punkte lesbar bleiben.
    // Durch die übrige Transparenz scheint das Wasser des Fensters (Theme) durch.
    private const double MapImageOpacity = 0.35;

    private sealed record SamplePress(FileIdentifier Sample, Point Origin, PointerPressedEventArgs Event)
    {
        public bool DragRequested { get; set; }
    }

    public event Action<FileIdentifier, bool>? SampleClicked;
    public event Action<FileIdentifier?, IReadOnlyList<FileIdentifier>>? NeighboursChanged;

    public CenterArea2DPlot(uint neighbourCount)
    {
        this.neighbourCount = neighbourCount;
        Background = ThemeResources.Water;
        BorderBrush = ThemeResources.Border;
        BorderThickness = new Thickness(1);
        SetValue(ThemedCorners.RadiusProperty, 10d);
        ClipToBounds = true;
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
            Text = "No samples on the map yet. Choose a sample folder on the left.",
            FontFamily = ThemeResources.DisplayFont,
            FontSize = 16,
            Foreground = ThemeResources.SecondaryText,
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
            [ThemedCorners.RadiusProperty] = 6d,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            IsVisible = false
        };
        legend = new Border
        {
            Child = legendRows,
            Background = ThemeResources.Surface,
            BorderBrush = ThemeResources.Border,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 8),
            Margin = new Thickness(12),
            [ThemedCorners.RadiusProperty] = 6d,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            IsHitTestVisible = false,
            IsVisible = false
        };
        // Der Plot bleibt das erste Kind, die Tests greifen über den Index darauf zu
        Child = new Grid
        {
            Children =
            {
                plot,
                emptyMessage,
                dragFeedback,
                legend
            }
        };

        // Beginnt die Ziehgeste auf einem Sample, übernimmt der Datei-Drag die Mausbewegung vor ScottPlot.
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

    // Zeigt ein eigenes Bild hinter den Punkten (null oder show = false: wieder das Wasser des Themes).
    // Gibt bei einem nicht lesbaren Bild den Grund zurück, sonst null.
    public string? SetMapImage(string? path, bool show)
    {
        var previous = mapImage;
        mapImage = null;
        Background = ThemeResources.Water;
        string? error = null;
        if (show && !string.IsNullOrWhiteSpace(path))
        {
            try
            {
                // Auf Bildschirmbreite verkleinert geladen, damit große Fotos nicht unnötig Speicher belegen
                using var stream = File.OpenRead(path);
                mapImage = Avalonia.Media.Imaging.Bitmap.DecodeToWidth(stream, 2560);
                Background = new Avalonia.Media.ImageBrush(mapImage)
                {
                    Stretch = Avalonia.Media.Stretch.UniformToFill,
                    Opacity = MapImageOpacity
                };
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                                  or ArgumentException or NotSupportedException
                                                  or InvalidOperationException)
            {
                error = "The image could not be loaded.";
            }
        }

        previous?.Dispose();
        return error;
    }

    public void SetNeighbourCount(uint count)
    {
        neighbourCount = count;
        UpdateVisibleNeighbours();
        RenderPlot();
    }

    public void SetShowSampleNames(bool showNames)
    {
        if (showSampleNames != showNames)
        {
            showSampleNames = showNames;
            RenderPlot();
        }
    }

    public void SetColorByCategory(bool enabled)
    {
        if (colorByCategory != enabled)
        {
            colorByCategory = enabled;
            RenderPlot();
        }
    }

    public void UpdatePlot(
        Dictionary<FileIdentifier, (double x, double y)> scatterPlotData,
        Dictionary<FileIdentifier, (FileIdentifier, double)[]> sortedDistancesPerSample)
    {
        // Kommt dieselbe Karte noch einmal (z. B. nach einem Rescan ohne Änderungen), bleibt der Zoom des Nutzers
        var unchanged = points.Count == scatterPlotData.Count
            && scatterPlotData.All(point => points.TryGetValue(point.Key, out var old) && old == point.Value);
        points = scatterPlotData;
        categories = points.Keys.ToDictionary(sample => sample, SampleCategories.Classify);
        neighbours = sortedDistancesPerSample;
        if (samplePress is { } press && !points.ContainsKey(press.Sample))
        {
            EndSamplePress(press);
        }
        if (neighbourSample is not null && !points.ContainsKey(neighbourSample))
        {
            neighbourSample = null;
        }

        UpdateVisibleNeighbours();
        emptyMessage.IsVisible = points.Count == 0;
        RenderPlot(autoScale: !unchanged);
    }

    public void SetSearchResults(IReadOnlyCollection<FileIdentifier>? results)
    {
        searchResults = results?.ToHashSet();
        RenderPlot();
    }

    // Schiebt die Map so, dass das Sample in der Mitte liegt; der Zoom bleibt. false, wenn es nicht auf der Map ist.
    public bool CenterOnSample(FileIdentifier sample)
    {
        if (!points.TryGetValue(sample, out var point))
        {
            return false;
        }

        var limits = plot.Plot.Axes.GetLimits();
        var halfWidth = limits.HorizontalSpan / 2;
        var halfHeight = limits.VerticalSpan / 2;
        plot.Plot.Axes.SetLimits(point.x - halfWidth, point.x + halfWidth, point.y - halfHeight, point.y + halfHeight);
        plot.Refresh();
        return true;
    }

    public void SetSelectedSample(FileIdentifier? sample, bool toggleNeighbourAnchor)
    {
        selectedSample = sample;
        if (toggleNeighbourAnchor)
        {
            neighbourSample = Equals(neighbourSample, sample) ? null : sample;
            UpdateVisibleNeighbours();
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
            // Bei einer Suche zuerst die übrigen Punkte blass, darüber die Treffer in voller Farbe
            if (searchResults is { } found)
            {
                AddPointScatters(orderedPoints.Where(item => !found.Contains(item.Key)).ToArray(), FadedOpacity);
                orderedPoints = orderedPoints.Where(item => found.Contains(item.Key)).ToArray();
            }

            AddPointScatters(orderedPoints, 1.0);

            // Bei einer Suche nur die Namen der Treffer, sonst überdecken die blassen Punkte sie
            if (showSampleNames)
            {
                plot.Plot.Add.Plottable(new VisiblePointLabels(orderedPoints, ToPlotColor(ThemeResources.MistColor)));
            }

            if (neighbourSample is not null && points.TryGetValue(neighbourSample, out var anchor))
            {
                DrawNeighbours(anchor);
            }

            if (selectedSample is not null && points.TryGetValue(selectedSample, out var selected))
            {
                plot.Plot.Add.Plottable(new SonarRings(new Coordinates(selected.x, selected.y), ThemeResources.BeaconColor));
                var highlight = plot.Plot.Add.Scatter(new[] { selected.x }, new[] { selected.y });
                highlight.Color = ToPlotColor(ThemeResources.BeaconColor);
                highlight.MarkerSize = 12;
                highlight.MarkerStyle.LineColor = ToPlotColor(ThemeResources.DeepColor);
                highlight.MarkerStyle.LineWidth = 2;
                highlight.LineWidth = 0;
            }
        }

        if (autoScale && points.Count > 0)
        {
            plot.Plot.Axes.AutoScale();
        }

        UpdateLegend();

        ApplyTheme();
        plot.Refresh();
    }

    // Deckkraft der Punkte, die nicht zur Suche passen
    private const double FadedOpacity = 0.15;

    private void AddPointScatters(KeyValuePair<FileIdentifier, (double x, double y)>[] orderedPoints, double opacity)
    {
        if (orderedPoints.Length == 0)
        {
            return;
        }

        if (colorByCategory)
        {
            AddCategoryScatters(orderedPoints, opacity);
            return;
        }

        var xValues = orderedPoints.Select(item => item.Value.x).ToArray();
        var yValues = orderedPoints.Select(item => item.Value.y).ToArray();
        var scatter = plot.Plot.Add.Scatter(xValues, yValues);
        // Leicht transparent, damit dichte Cluster dunkler wirken als einzelne Punkte
        scatter.Color = ToPlotColor(ThemeResources.SeaglassColor).WithAlpha(0.8 * opacity);
        scatter.MarkerSize = 7;
        scatter.LineWidth = 0;
    }

    // Eine Punktwolke pro Art. "Other" zuerst und etwas kleiner, damit die erkannten Arten obenauf liegen.
    private void AddCategoryScatters(KeyValuePair<FileIdentifier, (double x, double y)>[] orderedPoints, double opacity)
    {
        var groups = orderedPoints
            .GroupBy(item => categories.GetValueOrDefault(item.Key, SampleCategory.Other))
            .OrderBy(group => group.Key == SampleCategory.Other ? 0 : 1)
            .ThenBy(group => group.Key);
        foreach (var group in groups)
        {
            var scatter = plot.Plot.Add.Scatter(
                group.Select(item => item.Value.x).ToArray(),
                group.Select(item => item.Value.y).ToArray());
            scatter.Color = ToPlotColor(ThemeResources.CategoryColor(group.Key)).WithAlpha(0.9 * opacity);
            scatter.MarkerShape = CategoryShapes[(int)group.Key].Shape;
            scatter.MarkerSize = group.Key == SampleCategory.Other ? 6 : 8;
            scatter.LineWidth = 0;
        }
    }

    // Legende mit Form, Name und Anzahl jeder Art, die auf der Map vorkommt. Die Schrift bleibt in den
    // Textfarben des Themes, nur das Formzeichen trägt die Farbe der Art.
    private void UpdateLegend()
    {
        legendRows.Children.Clear();
        legend.IsVisible = colorByCategory && points.Count > 0;
        if (!legend.IsVisible)
        {
            return;
        }

        var counts = categories.Values.GroupBy(category => category).ToDictionary(group => group.Key, group => group.Count());
        foreach (var category in Enum.GetValues<SampleCategory>())
        {
            if (!counts.TryGetValue(category, out var count))
            {
                continue;
            }

            var row = new StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    new TextBlock
                    {
                        Text = CategoryShapes[(int)category].Glyph,
                        FontFamily = new Avalonia.Media.FontFamily("Segoe UI Symbol"),
                        Foreground = new Avalonia.Media.SolidColorBrush(ThemeResources.CategoryColor(category)),
                        Width = 14,
                        TextAlignment = Avalonia.Media.TextAlignment.Center
                    },
                    new TextBlock { Text = SampleCategories.DisplayName(category), Foreground = ThemeResources.PrimaryText },
                    new TextBlock { Text = count.ToString(), Foreground = ThemeResources.SecondaryText }
                }
            };
            legendRows.Children.Add(row);
        }
    }

    private void UpdateVisibleNeighbours()
    {
        visibleNeighbours = neighbourSample is not null && neighbours.TryGetValue(neighbourSample, out var sorted)
            ? sorted.Take((int)Math.Min(neighbourCount, (uint)sorted.Length))
                .Select(neighbour => neighbour.Item1)
                .Where(points.ContainsKey)
                .ToArray()
            : [];
        NeighboursChanged?.Invoke(neighbourSample, visibleNeighbours);
    }

    private void DrawNeighbours((double x, double y) selected)
    {
        var beacon = ToPlotColor(ThemeResources.BeaconColor);
        foreach (var neighbour in visibleNeighbours)
        {
            var location = points[neighbour];
            var line = plot.Plot.Add.Line(selected.x, selected.y, location.x, location.y);
            line.LineWidth = 1.5f;
            line.LineColor = beacon.WithAlpha(0.55);
            line.MarkerSize = 0;

            // Nachbarn bekommen einen Ring, damit man sie auch ohne Linie wiederfindet
            var ring = plot.Plot.Add.Marker(location.x, location.y, MarkerShape.OpenCircle, 12, beacon);
            ring.MarkerStyle.LineWidth = 1.5f;
        }
    }

    private static ScottPlot.Color ToPlotColor(Avalonia.Media.Color color) => new(color.R, color.G, color.B, color.A);

    // Die Map ist das Meer: Wasser-Verlauf wie das Fenster, Gitter nur als schwaches Kartennetz
    // Punkte, Linien und Gitter bekommen ihre Farben beim Zeichnen, nach einem Theme-Wechsel also neu zeichnen.
    // Nur angemeldet, solange die Map angezeigt wird, damit das statische Ereignis sie nicht festhält.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ThemeResources.ThemeChanged += RedrawForTheme;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ThemeResources.ThemeChanged -= RedrawForTheme;
        base.OnDetachedFromVisualTree(e);
    }

    private void RedrawForTheme() => RenderPlot();

    private void ApplyTheme()
    {
        // Transparent, damit der Wasser-Verlauf des Rahmens durchscheint
        plot.Plot.FigureBackground.Color = ScottPlot.Colors.Transparent;
        plot.Plot.DataBackground.Color = ScottPlot.Colors.Transparent;
        plot.Plot.Axes.Color(ScottPlot.Colors.Transparent);
        plot.Plot.Axes.Frame(false);
        plot.Plot.Grid.MajorLineColor = ToPlotColor(ThemeResources.SeamColor).WithAlpha(0.7);
        plot.Plot.Grid.MajorLinePattern = LinePattern.Dotted;
    }
}
