using System.Collections.Immutable;

namespace LemmaPlusPlus.Core.Ink;

/// <summary>Cut ink along the entire swept tip, including between widely spaced samples.</summary>
internal static class PartialEraser
{
    public static InkFrame Sweep(EraserIndex index, InkFrame frame,
        InkPoint a, InkPoint b, double radius)
    {
        var strokes = frame.Completed;
        InkBounds? changed = null;
        ImmutableList<Stroke>.Builder? next = null;
        foreach (var (stroke, position, group, local) in index.Candidates(strokes.Count, a, b, radius))
        {
            if (!HitTest.Touches(stroke, a, b, radius))
                continue;

            // Geometry and stamps remain indivisible objects.
            List<Stroke>? pieces = stroke.Kind is StrokeKind.Ink or StrokeKind.Highlighter && stroke.Points.Count > 1
                ? Split(stroke, a, b, radius) : [];
            if (pieces is null)
                continue;
            next ??= strokes.ToBuilder();
            next.RemoveAt(position);
            next.InsertRange(position, pieces);
            group.Replace(local, pieces);
            changed = changed?.Union(stroke.Bounds) ?? stroke.Bounds;
            foreach (var piece in pieces)
                changed = changed.Value.Union(piece.Bounds);
        }
        return changed is { } area ? frame.AfterCut(next!.ToImmutable(), area) : frame;
    }

    private static List<Stroke>? Split(Stroke stroke, InkPoint a, InkPoint b, double radius)
    {
        var result = new List<Stroke>();
        var part = ImmutableList.CreateBuilder<InkPoint>();
        void Flush()
        {
            if (part.Count > 1)
                result.Add(new(stroke.Color, part.ToImmutable(), stroke.Width, stroke.Kind));
            part.Clear();
        }

        bool changed = false;
        var sweep = InkBounds.At(a).Union(InkBounds.At(b));
        using var samples = stroke.Points.GetEnumerator();
        samples.MoveNext();
        var previous = samples.Current;
        while (samples.MoveNext())
        {
            var p = previous;
            var q = samples.Current;
            previous = q;
            // Match the rendered segment width and leave room for the new round end caps.
            double r = radius + (stroke.WidthAt(p) + stroke.WidthAt(q)) / 4;
            if (part.Count == 0)
                part.Add(p);
            if (sweep.Intersects(InkBounds.At(p).Union(InkBounds.At(q)).Expand(r)) &&
                Cut(p, q, a, b, r) is { } interval)
            {
                changed = true;
                if (interval.Start > 0)
                    part.Add(Interpolate(p, q, interval.Start));
                Flush();
                if (interval.End >= 1)
                    continue;
                part.Add(Interpolate(p, q, interval.End));
            }
            part.Add(q);
        }
        if (!changed)
            return null;
        Flush();
        return result;
    }

    private static InkPoint Interpolate(InkPoint p, InkPoint q, double t) => new(
        p.X + (q.X - p.X) * t, p.Y + (q.Y - p.Y) * t,
        p.Pressure is float first && q.Pressure is float last
            ? (float)(first + (last - first) * t) : p.Pressure ?? q.Pressure);

    // In a coordinate system along p→q, intersect the horizontal axis with the two
    // end discs and two parallel sides of the eraser capsule. Its cut is one interval.
    private static (double Start, double End)? Cut(InkPoint p, InkPoint q, InkPoint a, InkPoint b, double r)
    {
        double length = p.DistanceTo(q);
        if (length == 0)
            return HitTest.Distance(p, a, b) <= r ? (0, 1) : null;

        double ux = (q.X - p.X) / length, uy = (q.Y - p.Y) / length;
        double x = (a.X - p.X) * ux + (a.Y - p.Y) * uy;
        double y = (a.Y - p.Y) * ux - (a.X - p.X) * uy;
        double dx = (b.X - a.X) * ux + (b.Y - a.Y) * uy;
        double dy = (b.Y - a.Y) * ux - (b.X - a.X) * uy;
        double lo = length, hi = 0;

        void Disc(double cx, double cy)
        {
            if (Math.Abs(cy) > r)
                return;
            double half = Math.Sqrt(Math.Max(0, r * r - cy * cy));
            lo = Math.Min(lo, cx - half);
            hi = Math.Max(hi, cx + half);
        }

        Disc(x, y);
        Disc(x + dx, y + dy);
        if (dy != 0)
        {
            double ratio = r / double.Hypot(dx, dy);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                double t = -(y + sign * ratio * dx) / dy;
                if (t is < 0 or > 1)
                    continue;
                double hit = x + t * dx - sign * ratio * dy;
                lo = Math.Min(lo, hit);
                hi = Math.Max(hi, hit);
            }
        }

        lo = Math.Max(0, lo);
        hi = Math.Min(length, hi);
        return hi - lo > 1e-9 ? (lo / length, hi / length) : null;
    }
}
