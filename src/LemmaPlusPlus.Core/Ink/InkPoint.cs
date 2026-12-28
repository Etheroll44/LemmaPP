namespace LemmaPlusPlus.Core.Ink;

/// <summary>Document coordinates. Preserve precision when panning far from the origin.</summary>
public readonly record struct InkPoint(double X, double Y, float? Pressure = null)
{
    public InkPoint Offset(double dx, double dy) => new(X + dx, Y + dy, Pressure);
    public double DistanceTo(InkPoint other) => double.Hypot(X - other.X, Y - other.Y);
}
