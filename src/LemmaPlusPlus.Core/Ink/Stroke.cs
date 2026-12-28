using System.Collections.Immutable;

namespace LemmaPlusPlus.Core.Ink;

public enum StrokeKind { Ink, Point, Segment, Circle, Highlighter, Stamp }

public sealed class Stroke
{
    public StrokeKind Kind { get; }
    public StampData? Stamp { get; }
    public double Radius => Points[0].DistanceTo(Points[^1]);
    public uint Color { get; }
    public ImmutableList<InkPoint> Points { get; }
    public float Width { get; }
    public InkBounds Bounds { get; }

    public Stroke(uint color, ImmutableList<InkPoint> points, float width = 3.5f, StrokeKind kind = StrokeKind.Ink,
        StampData? stamp = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(points.Count);
        Kind = kind;
        Stamp = stamp;
        Color = color;
        Points = points;
        Width = width;
        if (kind == StrokeKind.Stamp)
        {
            ArgumentNullException.ThrowIfNull(stamp);
            Bounds = stamp.Bounds(points[0], points[1]);
            return;
        }
        var previous = points[0];
        Bounds = SampleBounds(previous);
        if (kind == StrokeKind.Circle)
        {
            Bounds = Bounds.Expand(Radius);
            return;
        }
        if (points.Count > 1)
        {
            foreach (var point in points)
            {
                Bounds = ExtendBounds(Bounds, previous, point);
                previous = point;
            }
        }
    }

    private Stroke(Stroke previous, InkPoint next)
    {
        Kind = previous.Kind;
        Stamp = previous.Stamp;
        Color = previous.Color;
        Width = previous.Width;
        Points = previous.Points.Add(next);
        Bounds = ExtendBounds(previous.Bounds, previous.Points[^1], next);
    }

    internal Stroke Append(InkPoint next) => new(this, next);
    public Stroke Offset(double dx, double dy) =>
        new(Color, Points.ConvertAll(p => p.Offset(dx, dy)), Width, Kind, Stamp);

    // Keep fine marks visible even at minimum pressure.
    public float WidthAt(InkPoint p) => p.Pressure is float pressure
        ? Width * (1.5f / 3.5f + 2f * Math.Clamp(pressure, 0, 1)) : Width;

    private InkBounds SampleBounds(InkPoint point) => InkBounds.At(point).Expand(WidthAt(point) / 2);

    // Both live samples and reconstructed strokes must account for the segment's round caps.
    private InkBounds ExtendBounds(InkBounds bounds, InkPoint last, InkPoint next)
    {
        double start = WidthAt(last) / 2, end = WidthAt(next) / 2;
        double radius = (start + end) / 2;
        if (radius > start)
            bounds = bounds.Union(InkBounds.At(last).Expand(radius));
        return bounds.Union(InkBounds.At(next).Expand(Math.Max(end, radius)));
    }
}
