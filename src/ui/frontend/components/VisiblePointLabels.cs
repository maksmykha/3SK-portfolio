using _3SK.DATA_CONTROL;
using ScottPlot;

namespace _3SK.UI;

// Beschriftet die Punkte der Map mit ihrem Dateinamen, aber nur die, die gerade im sichtbaren Bereich liegen,
// und nur, wenn es nicht zu viele sind. Ein eigenes Text-Plottable pro Punkt würde bei Tausenden Samples
// jeden Frame Tausende Texte zeichnen, und Zoomen/Verschieben würde ruckeln.
// Ist zu viel sichtbar, wird nichts beschriftet: Durch Hineinzoomen erscheinen die Namen.
internal sealed class VisiblePointLabels(
    IReadOnlyList<KeyValuePair<FileIdentifier, (double x, double y)>> points,
    Color fontColor) : IPlottable
{
    public const int MaxLabels = 150;

    public bool IsVisible { get; set; } = true;

    public IAxes Axes { get; set; } = new Axes();

    public IEnumerable<LegendItem> LegendItems => LegendItem.None;

    // Die Labels sollen das automatische Skalieren nicht beeinflussen, das übernimmt der Scatter
    public AxisLimits GetAxisLimits() => AxisLimits.NoLimits;

    public void Render(RenderPack rp)
    {
        var area = rp.DataRect;
        var visible = new List<(string Name, Pixel Position)>(MaxLabels + 1);
        foreach (var (sample, (x, y)) in points)
        {
            var pixel = Axes.GetPixel(new Coordinates(x, y));
            if (!area.Contains(pixel))
            {
                continue;
            }

            visible.Add((sample.FileNameWithoutExtension, pixel));
            if (visible.Count > MaxLabels)
            {
                return;
            }
        }

        var label = new LabelStyle
        {
            FontSize = 10,
            ForeColor = fontColor,
            Alignment = Alignment.MiddleLeft,
            OffsetX = 5,
            OffsetY = -5,
        };

        using var paint = Paint.NewDisposablePaint();
        foreach (var (name, position) in visible)
        {
            label.Text = name;
            label.Render(rp.Canvas, position, paint);
        }
    }
}
