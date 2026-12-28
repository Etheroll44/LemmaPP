using System.Buffers.Binary;

namespace LemmaPlusPlus.Core.Ink;

/// <summary>A text block or PNG. Two document points give the center and right edge midpoint.</summary>
public sealed class StampData
{
    public long PixelCount { get; }
    public double Aspect { get; }
    public string? Text { get; }
    public ReadOnlyMemory<byte>? Image { get; }

    public StampData(double aspect, string? text, byte[]? image)
    {
        if (!double.IsFinite(aspect) || aspect is < 0.001 or > 1000 ||
            (text == null) == (image == null) ||
            text is not null && (string.IsNullOrWhiteSpace(text) || text.Length > 4096) ||
            image is { Length: 0 or > 12582912 })
            throw new ArgumentException("Invalid label or image data.");
        Aspect = aspect;
        Text = text;
        if (image is not null)
        {
            if (image.Length < 33 || !image.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
                !image.AsSpan(12, 4).SequenceEqual("IHDR"u8))
                throw new ArgumentException("Expected a PNG image.");
            int width = BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(16));
            int height = BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(20));
            PixelCount = (long)width * height;
            if (width <= 0 || height <= 0 || PixelCount > 16_000_000)
                throw new ArgumentException("Invalid image dimensions.");
            Image = image.ToArray();
        }
    }

    public InkPoint[] Corners(InkPoint center, InkPoint right)
    {
        double x = right.X - center.X, y = right.Y - center.Y;
        double vx = -y / Aspect, vy = x / Aspect;
        return [center.Offset(-x - vx, -y - vy), center.Offset(x - vx, y - vy),
            center.Offset(x + vx, y + vy), center.Offset(-x + vx, -y + vy)];
    }

    public InkBounds Bounds(InkPoint center, InkPoint right)
    {
        double x = Math.Abs(right.X - center.X), y = Math.Abs(right.Y - center.Y);
        double w = x + y / Aspect, h = y + x / Aspect;
        return new(center.X - w, center.Y - h, center.X + w, center.Y + h);
    }

    public bool Touches(InkPoint center, InkPoint right, InkPoint a, InkPoint b, double radius)
    {
        // Transform the sweep to the object's axes and clip it to both coordinate ranges.
        double half = center.DistanceTo(right);
        if (half < 1e-10)
            return false;
        double c = (right.X - center.X) / half, s = (right.Y - center.Y) / half;
        double from = 0, to = 1;
        bool Clip(double dx, double dy, double extent)
        {
            double start = (a.X - center.X) * dx + (a.Y - center.Y) * dy;
            double delta = (b.X - a.X) * dx + (b.Y - a.Y) * dy;
            if (Math.Abs(delta) < 1e-12)
                return Math.Abs(start) <= extent + radius;
            var t0 = (-extent - radius - start) / delta;
            var t1 = (extent + radius - start) / delta;
            from = Math.Max(from, Math.Min(t0, t1));
            to = Math.Min(to, Math.Max(t0, t1));
            return to >= from;
        }
        return Clip(c, s, half) && Clip(-s, c, half / Aspect);
    }
}
