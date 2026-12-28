using System.Collections.Immutable;

namespace LemmaPlusPlus.Core.Ink;

internal static class HitTest
{
    // Test the whole eraser sweep so a fast drag cannot jump past a thin line.
    public static bool Touches(Stroke stroke, InkPoint a, InkPoint b, double radius)
    {
        var sweep = InkBounds.At(a).Union(InkBounds.At(b)).Expand(radius);
        if (!stroke.Bounds.Intersects(sweep))
            return false;

        var points = stroke.Points;
        var start = points[0];
        if (stroke.Kind == StrokeKind.Stamp)
            return stroke.Stamp!.Touches(start, points[1], a, b, radius);
        if (stroke.Kind == StrokeKind.Circle)
        {
            double tolerance = radius + stroke.Width / 2;
            return Distance(start, a, b) <= stroke.Radius + tolerance
                && Math.Max(a.DistanceTo(start), b.DistanceTo(start)) >= stroke.Radius - tolerance;
        }

        if (Distance(start, a, b) <= radius + stroke.WidthAt(start) / 2)
            return true;
        foreach (var end in points)
        {
            if (start == end)
                continue;
            double halfWidth = (stroke.WidthAt(start) + stroke.WidthAt(end)) / 4;
            double tolerance = radius + halfWidth;
            if (sweep.Intersects(InkBounds.At(start).Union(InkBounds.At(end)).Expand(halfWidth)) &&
                (Crosses(a, b, start, end) || Distance(a, start, end) <= tolerance ||
                 Distance(b, start, end) <= tolerance || Distance(start, a, b) <= tolerance ||
                 Distance(end, a, b) <= tolerance))
                return true;
            start = end;
        }

        return false;
    }

    internal static double Distance(InkPoint p, InkPoint a, InkPoint b)
    {
        double x = b.X - a.X, y = b.Y - a.Y;
        double lengthSquared = x * x + y * y;
        if (lengthSquared == 0)
            return p.DistanceTo(a);
        double t = Math.Clamp(((p.X - a.X) * x + (p.Y - a.Y) * y) / lengthSquared, 0, 1);
        return p.DistanceTo(a.Offset(t * x, t * y));
    }

    private static double Side(InkPoint a, InkPoint b, InkPoint p) =>
        (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    private static bool Crosses(InkPoint a, InkPoint b, InkPoint c, InkPoint d) =>
        Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;

    public static ImmutableHashSet<Stroke> Enclosed(ImmutableList<InkPoint> lasso, ImmutableList<Stroke> strokes)
    {
        if (lasso.Count < 3)
            return [];

        var polygon = lasso.ToArray();
        var box = InkBounds.At(polygon[0]);
        foreach (var p in polygon)
            box = box.Union(InkBounds.At(p));

        bool Inside(InkPoint p)
        {
            bool inside = false;
            var a = polygon[^1];
            foreach (var b in polygon)
            {
                if ((a.Y > p.Y) != (b.Y > p.Y) &&
                    p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                    inside = !inside;
                a = b;
            }
            return inside;
        }

        bool Contains(Stroke stroke)
        {
            if (!stroke.Bounds.Intersects(box))
                return false;
            if (stroke.Kind == StrokeKind.Stamp)
                return stroke.Stamp!.Corners(stroke.Points[0], stroke.Points[1]).All(Inside);
            if (stroke.Kind != StrokeKind.Circle)
                return stroke.Points.All(Inside);
            var center = stroke.Points[0];
            double r = stroke.Radius;
            return Inside(center) && Inside(center.Offset(r, 0)) && Inside(center.Offset(-r, 0))
                && Inside(center.Offset(0, r)) && Inside(center.Offset(0, -r));
        }

        return strokes.Where(Contains).ToImmutableHashSet();
    }
}
