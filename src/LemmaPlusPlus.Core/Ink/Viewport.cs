namespace LemmaPlusPlus.Core.Ink;

public readonly record struct InkBounds(double Left, double Top, double Right, double Bottom)
{
    public static InkBounds At(InkPoint p) => new(p.X, p.Y, p.X, p.Y);
    public InkBounds Expand(double r) => new(Left - r, Top - r, Right + r, Bottom + r);
    public InkBounds Union(InkBounds other) => new(
        Math.Min(Left, other.Left), Math.Min(Top, other.Top),
        Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));
    public bool Intersects(InkBounds other) => Left <= other.Right && Right >= other.Left
        && Top <= other.Bottom && Bottom >= other.Top;
    public bool Contains(InkBounds other) => Left <= other.Left && Right >= other.Right
        && Top <= other.Top && Bottom >= other.Bottom;
}

/// <summary>Scale and translation in logical screen pixels. Each sketch owns its view.</summary>
public readonly record struct Viewport(double Zoom, double X, double Y)
{
    public static Viewport Origin => new(1, 0, 0);
    public InkPoint ToWorld(double x, double y) => new((x - X) / Zoom, (y - Y) / Zoom);
    public InkPoint ToScreen(InkPoint p) => new(p.X * Zoom + X, p.Y * Zoom + Y);
    public Viewport Pan(double dx, double dy) => new(Zoom, X + dx, Y + dy);

    public Viewport ZoomAt(double x, double y, double factor)
    {
        var anchor = ToWorld(x, y);
        double scale = Math.Clamp(Zoom * factor, 0.1, 8);
        return new(scale, x - anchor.X * scale, y - anchor.Y * scale);
    }

    public static Viewport Fit(IReadOnlyList<Stroke> strokes, double width, double height)
    {
        if (strokes.Count == 0)
            return Origin;

        var box = strokes[0].Bounds;
        foreach (var stroke in strokes)
            box = box.Union(stroke.Bounds);
        double scale = Math.Clamp(Math.Min((width - 72) / (box.Right - box.Left),
            (height - 72) / (box.Bottom - box.Top)), 0.1, 8);
        return new(scale, (width - (box.Left + box.Right) * scale) / 2,
            (height - (box.Top + box.Bottom) * scale) / 2);
    }

    // Thin out the grid at small zooms. Geometry snaps to these same visible intersections.
    public double GridStep(double spacing)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Zoom);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spacing);
        while (spacing * Zoom < 8)
            spacing *= 2;
        return spacing;
    }
}
