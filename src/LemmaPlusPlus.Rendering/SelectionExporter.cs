using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering;

public static class SelectionExporter
{
    // Transparent PNG is useful for compositing. JPEG uses the sketch background for legibility.
    public static byte[] Encode(IReadOnlyList<Stroke> selected, bool jpeg, bool light, int maxSide = 4096)
    {
        if (selected.Count == 0 || maxSide is < 32 or > 4096)
            throw new ArgumentException("Invalid selection.");
        var box = InkEditor.SelectionBounds(selected).Expand(6);
        double width = box.Right - box.Left, height = box.Bottom - box.Top;
        double scale = Math.Min(2, maxSide / Math.Max(width, height));
        int w = Math.Clamp((int)Math.Ceiling(width * scale), 1, maxSide);
        int h = Math.Clamp((int)Math.Ceiling(height * scale), 1, maxSide);
        using var bitmap = new SKBitmap(w, h);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(jpeg ? new SKColor(light ? 0xFFFAFAFD : 0xFF303035) : SKColors.Transparent);
        using var paint = InkRenderer.NewPaint();
        var view = new Viewport(scale, -box.Left * scale, -box.Top * scale);
        foreach (var stroke in selected)
            InkRenderer.DrawStroke(canvas, paint, stroke, view);
        using var data = bitmap.Encode(jpeg ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png, 95)
            ?? throw new InvalidDataException("Could not encode the selection.");
        return data.ToArray();
    }

    public static void Save(string path, IReadOnlyList<Stroke> selected, bool jpeg, bool light, FileStamp? expected)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (jpeg ? ext is not (".jpg" or ".jpeg") : ext != ".png")
            throw new ArgumentException("Wrong file extension.");
        string temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, $".lemma-{Guid.NewGuid():N}.tmp");
        try
        {
            var bytes = Encode(selected, jpeg, light);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            if (FileStamp.Read(path) != expected)
                throw new FileChangedException();
            File.Move(temporary, path, overwrite: expected.HasValue);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
