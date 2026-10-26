using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using WavAudioAnalyzer.Audio;

namespace WavAudioAnalyzer.UI;

public sealed record SimilarityPlotPoint(AudioFile AudioFile, double X, double Y);

public sealed class SimilarityPlot : Control
{
    private IReadOnlyList<SimilarityPlotPoint> _points = [];
    private Point? _lastPointer;
    private Point _pan;
    private double _zoom = 1;
    private bool _isDragging;

    public event Action<AudioFile>? AudioSelected;

    public SimilarityPlot()
    {
        ClipToBounds = true;
        Focusable = true;
    }

    public void SetPoints(IReadOnlyList<SimilarityPlotPoint> points)
    {
        var maximumCoordinate = points
            .SelectMany(point => new[] { Math.Abs(point.X), Math.Abs(point.Y) })
            .DefaultIfEmpty(0)
            .Max();
        _points = maximumCoordinate <= 0
            ? points
            : points.Select(point => point with
            {
                X = point.X / maximumCoordinate,
                Y = point.Y / maximumCoordinate
            }).ToArray();
        _pan = default;
        _zoom = 1;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Brushes.White, new Rect(Bounds.Size));
        if (_points.Count == 0)
        {
            return;
        }

        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var scale = Math.Max(1, Math.Min(Bounds.Width, Bounds.Height) * 0.38) * _zoom;
        foreach (var point in _points)
        {
            var location = new Point(
                center.X + _pan.X + point.X * scale,
                center.Y + _pan.Y - point.Y * scale);
            context.DrawEllipse(Brushes.CornflowerBlue, new Pen(Brushes.DarkBlue, 1.5), location, 7, 7);
            var label = new FormattedText(
                point.AudioFile.Name,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface("Arial"),
                12,
                Brushes.Black);
            context.DrawText(label, new Point(location.X - label.Width / 2, location.Y - 24));
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _lastPointer = e.GetPosition(this);
            _isDragging = false;
            e.Pointer.Capture(this);
            e.Handled = true;
        }

        base.OnPointerPressed(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_lastPointer is { } last && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            var current = e.GetPosition(this);
            var delta = current - last;
            if (Math.Abs(delta.X) + Math.Abs(delta.Y) > 2)
            {
                _isDragging = true;
            }

            _pan += delta;
            _lastPointer = current;
            InvalidateVisual();
            e.Handled = true;
        }

        base.OnPointerMoved(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_lastPointer is { } pointer)
        {
            if (!_isDragging)
            {
                var selected = FindPoint(pointer);
                if (selected is not null)
                {
                    AudioSelected?.Invoke(selected.AudioFile);
                }
            }

            e.Pointer.Capture(null);
            _lastPointer = null;
            e.Handled = true;
        }

        base.OnPointerReleased(e);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        var pointer = e.GetPosition(this);
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var worldX = (pointer.X - center.X - _pan.X) / _zoom;
        var worldY = (pointer.Y - center.Y - _pan.Y) / _zoom;
        _zoom = Math.Clamp(_zoom * (e.Delta.Y > 0 ? 1.15 : 1 / 1.15), 0.2, 12);
        _pan = new Point(pointer.X - center.X - worldX * _zoom,
            pointer.Y - center.Y - worldY * _zoom);
        InvalidateVisual();
        e.Handled = true;
        base.OnPointerWheelChanged(e);
    }

    private SimilarityPlotPoint? FindPoint(Point location)
    {
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var scale = Math.Max(1, Math.Min(Bounds.Width, Bounds.Height) * 0.38) * _zoom;
        return _points
            .Select(point => new
            {
                Point = point,
                Distance = Math.Sqrt(
                    Math.Pow(center.X + _pan.X + point.X * scale - location.X, 2) +
                    Math.Pow(center.Y + _pan.Y - point.Y * scale - location.Y, 2))
            })
            .Where(item => item.Distance <= 14)
            .OrderBy(item => item.Distance)
            .Select(item => item.Point)
            .FirstOrDefault();
    }
}
