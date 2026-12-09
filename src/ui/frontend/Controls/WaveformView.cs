using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace _3SK.UI;

internal sealed class WaveformView : Control
{
    private float[]? amplitudes;

    // Die Wellenform zeichnet ihre Farben selbst, nach einem Theme-Wechsel also neu zeichnen.
    // Nur angemeldet, solange sie angezeigt wird, damit das statische Ereignis sie nicht festhält.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ThemeResources.ThemeChanged += InvalidateVisual;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ThemeResources.ThemeChanged -= InvalidateVisual;
        base.OnDetachedFromVisualTree(e);
    }

    public void SetAmplitudes(float[]? values)
    {
        amplitudes = values;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (amplitudes is null || amplitudes.Length == 0 || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var centerY = Bounds.Height / 2;
        var amplitudeScale = Math.Max(0, (Bounds.Height - 16) / 2);
        var slotWidth = Bounds.Width / amplitudes.Length;
        // Vertikaler Verlauf: kräftig an den Spitzen, blasser zur Mittellinie hin, wie eine Welle
        var waveBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(ThemeResources.SeaglassColor, 0),
                new GradientStop(ThemeResources.PrimaryColor, 0.5),
                new GradientStop(ThemeResources.SeaglassColor, 1)
            }
        };
        var pen = new Pen(waveBrush, Math.Max(1, slotWidth * 0.6));
        var baselinePen = new Pen(ThemeResources.Border, 1);

        context.DrawLine(baselinePen, new Point(0, centerY), new Point(Bounds.Width, centerY));
        for (var index = 0; index < amplitudes.Length; index++)
        {
            var x = (index + 0.5) * slotWidth;
            var extent = amplitudes[index] * amplitudeScale;
            context.DrawLine(
                pen,
                new Point(x, centerY - extent),
                new Point(x, centerY + extent));
        }
    }
}
