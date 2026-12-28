using System.Runtime.CompilerServices;
using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering;

/// <summary>Canvas labels and embedded images use the same transform in the editor and PDF export.</summary>
public static class StampFactory
{
    private static readonly ConditionalWeakTable<StampData, LabelLayout> Labels = new();
    private static readonly ConditionalWeakTable<StampData, SKImage> Images = new();

    public static bool HasMathFallback(Stroke label) =>
        label.Stamp is { Text: not null } stamp && Labels.GetValue(stamp, static item => new LabelLayout(item.Text!)).HasFallback;

    public static Stroke CreateText(string text, InkPoint center, double height, uint color)
    {
        text = text.ReplaceLineEndings("\n").Trim().Replace("\t", "    ");
        if (text.Length is 0 or > 4096 || height <= 0 || !double.IsFinite(height))
            throw new ArgumentException("Invalid label.");
        var layout = new LabelLayout(text);
        double width = layout.Width * height / LabelLayout.Em;
        var stamp = new StampData((double)layout.Width / layout.Height, text, null);
        Labels.Add(stamp, layout);
        return new(color, [center, center.Offset(width / 2, 0)], kind: StrokeKind.Stamp, stamp: stamp);
    }

    public static Stroke CreateImage(byte[] bytes, InkPoint center, double maxWidth, double maxHeight)
    {
        if (bytes.Length is 0 or > 12582912 || maxWidth <= 0 || maxHeight <= 0)
            throw new InvalidDataException();
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data) ?? throw new InvalidDataException();
        int w = codec.Info.Width, h = codec.Info.Height;
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or
                SKEncodedImageFormat.Webp or SKEncodedImageFormat.Bmp or SKEncodedImageFormat.Gif) ||
            w <= 0 || h <= 0 || (long)w * h > 16_000_000)
            throw new InvalidDataException();
        using var bitmap = SKBitmap.Decode(codec) ?? throw new InvalidDataException();
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100) ?? throw new InvalidDataException();
        if (encoded.Size > 12582912)
            throw new InvalidDataException();
        var stamp = new StampData((double)w / h, null, encoded.ToArray());
        var width = w * Math.Min(1, Math.Min(maxWidth / w, maxHeight / h));
        return new(0xff000000, [center, center.Offset(width / 2, 0)], kind: StrokeKind.Stamp, stamp: stamp);
    }

    internal static void Draw(SKCanvas canvas, SKPaint paint, Stroke stroke, Viewport view)
    {
        var stamp = stroke.Stamp!;
        var center = view.ToScreen(stroke.Points[0]);
        var right = view.ToScreen(stroke.Points[1]);
        var w = (float)center.DistanceTo(right);
        var h = (float)(w / stamp.Aspect);
        if (w <= 0 || h <= 0)
            return;
        using var restore = new SKAutoCanvasRestore(canvas);
        canvas.Translate((float)center.X, (float)center.Y);
        canvas.RotateRadians((float)Math.Atan2(right.Y - center.Y, right.X - center.X));
        if (stamp.Text is not null)
        {
            var layout = Labels.GetValue(stamp, static item => new LabelLayout(item.Text!));
            canvas.Translate(-w, -h);
            canvas.Scale(2 * w / layout.Width, 2 * h / layout.Height);
            layout.Draw(canvas, paint);
        }
        else
        {
            var image = Images.GetValue(stamp, static item => SKImage.FromEncodedData(item.Image!.Value.ToArray()));
            var rect = new SKRect(-w, -h, w, h);
            if (image is not null)
                canvas.DrawImage(image, rect, new SKSamplingOptions(SKFilterMode.Linear));
            else
                canvas.DrawRect(rect, paint);
        }
    }
}
