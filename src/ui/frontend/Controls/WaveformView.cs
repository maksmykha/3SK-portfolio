using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace _3SK.UI;

internal sealed class WaveformView : Control
{
    private float[]? amplitudes;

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
        var pen = new Pen(Brushes.CornflowerBlue, 1);
        var baselinePen = new Pen(Brushes.Gray, 1);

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
