namespace LemmaPlusPlus.Core.Ink;

/// <summary>Angles run counterclockwise from the positive X axis. Canvas Y increases downward.</summary>
public readonly record struct GeometryMeasure(double Length, double Degrees)
{
    public static GeometryMeasure Between(InkPoint start, InkPoint end)
    {
        double angle = Math.Atan2(start.Y - end.Y, end.X - start.X) * 180 / Math.PI;
        return new(start.DistanceTo(end), angle < 0 ? angle + 360 : angle);
    }

    public InkPoint From(InkPoint start)
    {
        var (sin, cos) = double.SinCosPi(Degrees / 180);
        return new(start.X + Length * cos, start.Y - Length * sin);
    }

    public static InkPoint Constrain(InkPoint start, InkPoint end)
    {
        var measure = Between(start, end);
        double angle = Math.Round(measure.Degrees / 15) * 15;
        return new GeometryMeasure(measure.Length, angle).From(start);
    }

    public Stroke? Resize(Stroke stroke)
    {
        if (stroke.Kind is not (StrokeKind.Segment or StrokeKind.Circle) ||
            !double.IsFinite(Length) || Length <= 0 || !double.IsFinite(Degrees))
            return null;
        var start = stroke.Points[0];
        var end = From(start);
        if (Math.Abs(end.X) > 1e12 || Math.Abs(end.Y) > 1e12 || start.DistanceTo(end) == 0)
            return null;
        return new Stroke(stroke.Color, [start, end], stroke.Width, stroke.Kind);
    }
}
