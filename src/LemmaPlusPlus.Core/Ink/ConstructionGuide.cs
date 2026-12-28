namespace LemmaPlusPlus.Core.Ink;

public enum ConstructionKind
{
    Midpoint, PerpendicularBisector, Join, Perpendicular, Parallel, Intersection, AngleBisector,
    Center, Radius, Circumcircle
}

/// <summary>A proposed construction, independent of the current ink style.</summary>
public readonly record struct Construction(ConstructionKind Kind, InkPoint Start, InkPoint? End = null)
{
    public Stroke Draw(PenStyle style) => End is { } end
        ? style.Shape(Kind == ConstructionKind.Circumcircle ? DrawingTool.Circle : DrawingTool.Segment, Start, end)
        : style.Shape(DrawingTool.Point, Start, Start);
}

public sealed record ConstructionGuide(IReadOnlyList<Construction> Choices, double? Angle = null)
{
    private const double Epsilon = 1e-8;
    public static readonly ConstructionGuide Empty = new([]);

    public static ConstructionGuide For(IReadOnlyCollection<Stroke> selected)
    {
        if (selected.Count is 0 or > 3)
            return Empty;
        var items = selected.OrderBy(s => s.Points[0].X).ThenBy(s => s.Points[0].Y).ToArray();
        var segments = items.Where(s => s.Kind == StrokeKind.Segment && s.Radius > Epsilon).ToArray();
        var points = items.Where(s => s.Kind == StrokeKind.Point).Select(s => s.Points[0]).ToArray();
        var choices = new List<Construction>();
        double? angle = null;

        void Suggest(ConstructionKind kind, InkPoint start, InkPoint? end = null)
        {
            static bool Valid(InkPoint p) => Math.Abs(p.X) <= 1e12 && Math.Abs(p.Y) <= 1e12;
            if (Valid(start) && (end is not { } last || Valid(last) && start.DistanceTo(last) > Epsilon))
                choices.Add(new(kind, start, end));
        }

        if (items.Length == 1 && items[0] is { Kind: StrokeKind.Circle } circle)
        {
            Suggest(ConstructionKind.Center, circle.Points[0]);
            Suggest(ConstructionKind.Radius, circle.Points[0], circle.Points[1]);
        }
        else if (items.Length == 1 && segments.Length == 1)
        {
            var a = segments[0].Points[0];
            var b = segments[0].Points[1];
            double dx = (b.X - a.X) / 2, dy = (b.Y - a.Y) / 2;
            var middle = a.Offset(dx, dy);
            Suggest(ConstructionKind.Midpoint, middle);
            Suggest(ConstructionKind.PerpendicularBisector, middle.Offset(-dy, dx), middle.Offset(dy, -dx));
        }
        else if (items.Length == 2 && points.Length == 2 && points[0].DistanceTo(points[1]) > Epsilon)
        {
            Suggest(ConstructionKind.Join, points[0], points[1]);
            Suggest(ConstructionKind.Midpoint, points[0].Offset((points[1].X - points[0].X) / 2,
                (points[1].Y - points[0].Y) / 2));
        }
        else if (items.Length == 2 && points.Length == 1 && segments.Length == 1)
        {
            var p = points[0];
            var a = segments[0].Points[0];
            var b = segments[0].Points[1];
            double dx = b.X - a.X, dy = b.Y - a.Y;
            // Do not clamp t. An obtuse triangle can have an altitude outside the side.
            double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / (dx * dx + dy * dy);
            var foot = a.Offset(dx * t, dy * t);
            if (p.DistanceTo(foot) > Epsilon)
            {
                Suggest(ConstructionKind.Perpendicular, p, foot);
                Suggest(ConstructionKind.Parallel, p.Offset(-dx / 2, -dy / 2), p.Offset(dx / 2, dy / 2));
            }
        }
        else if (items.Length == 2 && segments.Length == 2)
        {
            var a = segments[0].Points[0];
            var b = segments[0].Points[1];
            var c = segments[1].Points[0];
            var d = segments[1].Points[1];
            if (b.DistanceTo(c) <= Epsilon || b.DistanceTo(d) <= Epsilon)
                (a, b) = (b, a);
            if (a.DistanceTo(d) <= Epsilon)
                (c, d) = (d, c);

            double x = b.X - a.X, y = b.Y - a.Y, u = d.X - c.X, v = d.Y - c.Y;
            double cross = x * v - y * u;
            if (a.DistanceTo(c) <= Epsilon)
            {
                double first = segments[0].Radius, second = segments[1].Radius;
                angle = Math.Atan2(Math.Abs(cross), x * u + y * v) * 180 / Math.PI;
                // The internal bisector meets the opposite side in the ratio of the two arms.
                if (Math.Abs(cross) > Epsilon * first * second)
                    Suggest(ConstructionKind.AngleBisector, a, b.Offset(
                        (d.X - b.X) * first / (first + second), (d.Y - b.Y) * first / (first + second)));
            }
            else if (Math.Abs(cross) > Epsilon * segments[0].Radius * segments[1].Radius)
            {
                double t = ((c.X - a.X) * v - (c.Y - a.Y) * u) / cross;
                double s = ((c.X - a.X) * y - (c.Y - a.Y) * x) / cross;
                if (t is >= 0 and <= 1 && s is >= 0 and <= 1)
                    Suggest(ConstructionKind.Intersection, a.Offset(t * x, t * y));
            }
        }
        else if (points.Length == 3)
        {
            var a = points[0];
            double x = points[1].X - a.X, y = points[1].Y - a.Y;
            double u = points[2].X - a.X, v = points[2].Y - a.Y;
            double det = 2 * (x * v - y * u);
            double aa = x * x + y * y, bb = u * u + v * v;
            if (Math.Abs(det) > Epsilon * Math.Max(aa, bb))
                Suggest(ConstructionKind.Circumcircle,
                    a.Offset((v * aa - y * bb) / det, (x * bb - u * aa) / det), a);
        }
        return choices.Count == 0 && angle is null ? Empty : new(choices, angle);
    }
}
