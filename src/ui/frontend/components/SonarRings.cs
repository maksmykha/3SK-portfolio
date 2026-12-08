using ScottPlot;
using SkiaSharp;

namespace _3SK.UI;

// Konzentrische Ringe um das ausgewählte Sample, wie ein Sonar-Echo. Gezeichnet in Pixeln statt in
// Datenkoordinaten, weil die Achsen der Map unterschiedlich skaliert sind und Kreise sonst zu Ellipsen würden.
internal sealed class SonarRings(Coordinates center, Avalonia.Media.Color color) : IPlottable
{
    private static readonly float[] Radii = [16, 30, 46];

    public bool IsVisible { get; set; } = true;

    public IAxes Axes { get; set; } = new Axes();

    public IEnumerable<LegendItem> LegendItems => LegendItem.None;

    // Die Ringe sollen das automatische Skalieren nicht beeinflussen
    public AxisLimits GetAxisLimits() => AxisLimits.NoLimits;

    public void Render(RenderPack rp)
    {
        var pixel = Axes.GetPixel(center);
        if (!rp.DataRect.Contains(pixel))
        {
            return;
        }

        using var paint = new SKPaint { IsStroke = true, IsAntialias = true, StrokeWidth = 1.2f };
        for (var i = 0; i < Radii.Length; i++)
        {
            // Nach außen hin schwächer, wie ein abklingendes Echo
            var alpha = (byte)(150 - i * 45);
            paint.Color = new SKColor(color.R, color.G, color.B, alpha);
            rp.Canvas.DrawCircle(pixel.X, pixel.Y, Radii[i], paint);
        }
    }
}
