using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace _3SK.UI;

// Kleiner Drehknopf wie in FL Studio: nach oben/unten ziehen, Mausrad oder Pfeiltasten ändern den Wert,
// Doppelklick setzt ihn auf den Standard zurück. Bipolar (z. B. Panning): der Bogen beginnt in der Mitte.
public sealed class Knob : Control
{
    // Winkel des Bogens: von unten links (-135°) über oben bis unten rechts (+135°)
    private const double StartAngle = -135;
    private const double EndAngle = 135;
    // So viele Pixel Mausweg braucht es für den ganzen Bereich
    private const double DragPixelsForFullRange = 150;

    private double value;
    private Point? dragStart;
    private double dragStartValue;

    public double Minimum { get; init; }
    public double Maximum { get; init; } = 1;
    public double DefaultValue { get; init; }
    public bool IsBipolar { get; init; }
    // Text für den Tooltip, z. B. "Volume 80 %"
    public Func<double, string> Format { get; init; } = value => $"{value:0.##}";

    // Meldet jede Änderung, auch beim Setzen von außen
    public event Action<double>? ValueChanged;

    public double Value
    {
        get => value;
        set
        {
            var clamped = Math.Clamp(value, Minimum, Maximum);
            if (clamped == this.value)
            {
                return;
            }

            this.value = clamped;
            ToolTip.SetTip(this, $"{Format(clamped)}\nDrag up/down, double-click to reset");
            InvalidateVisual();
            ValueChanged?.Invoke(clamped);
        }
    }

    public Knob()
    {
        Width = 26;
        Height = 26;
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.SizeNorthSouth);
        // Beim Themewechsel neu zeichnen, die Pinsel ändern ihre Farbe
        void Redraw() => InvalidateVisual();
        AttachedToVisualTree += (_, _) => ThemeResources.ThemeChanged += Redraw;
        DetachedFromVisualTree += (_, _) => ThemeResources.ThemeChanged -= Redraw;
    }

    // Erst nach dem Initializer, damit Minimum, Maximum und Format schon stehen
    public Knob WithValue(double initial)
    {
        value = double.NaN;
        Value = initial;
        return this;
    }

    private double Range => Maximum - Minimum;

    private double Fraction => Range <= 0 ? 0 : (value - Minimum) / Range;

    public override void Render(DrawingContext context)
    {
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = Math.Min(Bounds.Width, Bounds.Height) / 2 - 2;
        context.DrawEllipse(ThemeResources.Raised, new Pen(ThemeResources.ControlBorder, 1), center, radius, radius);

        var arcRadius = radius - 3;
        var valueAngle = StartAngle + Fraction * (EndAngle - StartAngle);
        context.DrawGeometry(null, new Pen(ThemeResources.Border, 2), Arc(center, arcRadius, StartAngle, EndAngle));
        var fromAngle = IsBipolar ? 0 : StartAngle;
        if (Math.Abs(valueAngle - fromAngle) > 0.5)
        {
            context.DrawGeometry(null, new Pen(ThemeResources.Accent, 2.5, lineCap: PenLineCap.Round),
                Arc(center, arcRadius, Math.Min(fromAngle, valueAngle), Math.Max(fromAngle, valueAngle)));
        }

        // Zeiger von der Mitte zum Wert
        context.DrawLine(new Pen(ThemeResources.PrimaryText, 2, lineCap: PenLineCap.Round),
            PointAt(center, 2, valueAngle), PointAt(center, arcRadius - 1, valueAngle));
    }

    // Winkel in Grad, 0 = oben, im Uhrzeigersinn
    private static Point PointAt(Point center, double radius, double angle)
    {
        var radians = angle * Math.PI / 180;
        return new Point(center.X + radius * Math.Sin(radians), center.Y - radius * Math.Cos(radians));
    }

    private static StreamGeometry Arc(Point center, double radius, double from, double to)
    {
        var geometry = new StreamGeometry();
        using var arc = geometry.Open();
        arc.BeginFigure(PointAt(center, radius, from), false);
        arc.ArcTo(PointAt(center, radius, to), new Size(radius, radius), 0, to - from > 180, SweepDirection.Clockwise);
        arc.EndFigure(false);
        return geometry;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs args)
    {
        base.OnPointerPressed(args);
        if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (args.ClickCount >= 2)
        {
            Value = DefaultValue;
            dragStart = null;
        }
        else
        {
            dragStart = args.GetPosition(this);
            dragStartValue = value;
            args.Pointer.Capture(this);
        }

        Focus();
        args.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs args)
    {
        base.OnPointerMoved(args);
        if (dragStart is { } start)
        {
            var moved = start.Y - args.GetPosition(this).Y;
            Value = dragStartValue + moved / DragPixelsForFullRange * Range;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs args)
    {
        base.OnPointerReleased(args);
        dragStart = null;
        args.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs args)
    {
        base.OnPointerWheelChanged(args);
        Value += Math.Sign(args.Delta.Y) * Range / 20;
        args.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs args)
    {
        base.OnKeyDown(args);
        var change = args.Key switch
        {
            Key.Up or Key.Right => Range / 20,
            Key.Down or Key.Left => -Range / 20,
            _ => 0
        };
        if (change != 0)
        {
            Value += change;
            args.Handled = true;
        }
    }
}
