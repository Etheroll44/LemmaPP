using System.Collections.Immutable;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering;

public enum PrintSize { A4, A5, Letter }

// One millimeter on paper corresponds to four drawing units in the original A4 frame.
public readonly record struct SheetFormat(PrintSize Size, bool Landscape)
{
    private static readonly PrintSize[] Sizes = Enum.GetValues<PrintSize>();

    private (double Width, double Height) Millimeters => Size switch
    {
        PrintSize.A5 => (148, 210),
        PrintSize.Letter => (215.9, 279.4),
        _ => (210, 297)
    };

    public InkBounds Frame(double x, double y)
    {
        var (w, h) = Millimeters;
        if (Landscape)
            (w, h) = (h, w);
        return new(x, y, x + 4 * w, y + 4 * h);
    }

    public static SheetFormat? Detect(InkBounds frame)
    {
        double width = frame.Right - frame.Left, height = frame.Bottom - frame.Top;
        foreach (var size in Sizes)
        {
            var format = new SheetFormat(size, width > height);
            var expected = format.Frame(0, 0);
            if (Math.Abs(width - expected.Right) < 0.001 && Math.Abs(height - expected.Bottom) < 0.001)
                return format;
        }
        return null;
    }

    internal SKSize Points
    {
        get
        {
            var (w, h) = Millimeters;
            var portrait = new SKSize((float)(w * 72 / 25.4), (float)(h * 72 / 25.4));
            return Landscape ? new SKSize(portrait.Height, portrait.Width) : portrait;
        }
    }
}

public readonly record struct PdfOptions(PrintSize Size, bool Landscape, bool KeepPaper, bool IncludeGrid,
    bool MatchSheets = false)
{
    internal const float PointsPerMillimeter = 72f / 25.4f;

    public SKSize PageSize => new SheetFormat(Size, Landscape).Points;

    public PdfOptions ForFrame(InkBounds frame) =>
        MatchSheets && SheetFormat.Detect(frame) is { } sheet
            ? this with { Size = sheet.Size, Landscape = sheet.Landscape }
            : this;
}

/// <summary>Preview and export use the same clipping rectangle and vector drawing commands in PDF points.</summary>
public static class PdfExporter
{
    public const int PageLimit = 100;
    private const float Margin = 10 * PdfOptions.PointsPerMillimeter;

    public static InkBounds DrawingBounds(Sketch drawing)
    {
        if (drawing.Strokes.IsEmpty)
            return new(-240, -320, 240, 320);
        var bounds = drawing.Strokes[0].Bounds;
        foreach (var stroke in drawing.Strokes)
            bounds = bounds.Union(stroke.Bounds);
        return bounds.Expand(1);
    }

    public static void DrawPage(SKCanvas canvas, Sketch drawing, InkBounds frame, PdfOptions options)
    {
        var size = options.PageSize;
        double width = frame.Right - frame.Left;
        double height = frame.Bottom - frame.Top;
        if (!(width > 0 && height > 0 && double.IsFinite(width) && double.IsFinite(height)))
            throw new ArgumentOutOfRangeException(nameof(frame));

        // Cap enlargement for very small selections, especially a single pen tap.
        double scale = Math.Min(8, Math.Min((size.Width - 2 * Margin) / width, (size.Height - 2 * Margin) / height));
        double left = (size.Width - width * scale) / 2;
        double top = (size.Height - height * scale) / 2;
        var view = new Viewport(scale, left - frame.Left * scale, top - frame.Top * scale);
        var crop = new SKRect((float)left, (float)top, (float)(size.Width - left), (float)(size.Height - top));

        using var restore = new SKAutoCanvasRestore(canvas);
        using var paint = InkRenderer.NewPaint();
        bool dark = options.KeepPaper && drawing.Paper is PaperKind.Canvas or PaperKind.DarkGrid;
        paint.Color = options.KeepPaper ? new SKColor(dark ? 0xFF303035 : 0xFFFAFAFD) : SKColors.White;
        canvas.DrawRect(0, 0, size.Width, size.Height, paint);
        canvas.ClipRect(crop);
        if (options.IncludeGrid)
            DrawGrid(canvas, drawing, view, crop, dark);

        foreach (var stroke in drawing.Strokes)
        {
            if (!frame.Intersects(stroke.Bounds))
                continue;
            uint? color = options.KeepPaper || stroke.Stamp?.Image != null ? null : PrintColor(stroke.Color);
            InkRenderer.DrawStroke(canvas, paint, stroke, view, colorOverride: color);
        }
    }

    private static void DrawGrid(SKCanvas canvas, Sketch drawing, Viewport view, SKRect crop, bool dark)
    {
        double step = view.GridStep(drawing.GridSpacing) * view.Zoom;
        double x0 = (view.X % step + step) % step;
        double y0 = (view.Y % step + step) % step;
        using var paint = new SKPaint
        {
            IsAntialias = true, StrokeWidth = 0.45f,
            Color = new SKColor(dark ? 0xFF585563 : 0xFFCCD9EE)
        };
        if (drawing.Paper == PaperKind.Canvas)
        {
            for (double y = y0; y <= crop.Bottom; y += step)
            for (double x = x0; x <= crop.Right; x += step)
                canvas.DrawCircle((float)x, (float)y, 0.7f, paint);
        }
        else
        {
            for (double x = x0; x <= crop.Right; x += step)
                canvas.DrawLine((float)x, crop.Top, (float)x, crop.Bottom, paint);
            for (double y = y0; y <= crop.Bottom; y += step)
                canvas.DrawLine(crop.Left, (float)y, crop.Right, (float)y, paint);
        }
    }

    private static uint PrintColor(uint argb)
    {
        // Preserve the familiar palette on white. Keep arbitrary dark RGB values unchanged.
        var color = new SKColor(argb);
        double brightness = 0.213 * color.Red + 0.715 * color.Green + 0.072 * color.Blue;
        double scale = Math.Min(1, 115 / Math.Max(1, brightness));
        return argb switch
        {
            0xFFB398FF => 0xFF7349CD,
            0xFFF2F1F7 => 0xFF272632,
            0xFF79DFCC => 0xFF008575,
            0xFFF8CE76 => 0xFFAD6509,
            0xFFFF928F => 0xFFC03B50,
            0xFFFFFFFF => 0xFF272632,
            _ => (uint)new SKColor((byte)(color.Red * scale), (byte)(color.Green * scale),
                (byte)(color.Blue * scale), color.Alpha)
        };
    }

    public static void Save(string path, Sketch drawing, ImmutableList<InkBounds> frames,
        PdfOptions options, FileStamp? expected)
    {
        if (!path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a PDF file.", nameof(path));
        if (frames.Count > PageLimit)
            throw new ArgumentOutOfRangeException(nameof(frames));
        if (frames.IsEmpty)
            frames = [DrawingBounds(drawing)];

        string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        string temporary = Path.Combine(directory, $".lemma-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var document = SKDocument.CreatePdf(temporary, new SKDocumentPdfMetadata
            {
                Title = drawing.Title, Creator = "Lemma++", RasterDpi = 300, EncodingQuality = 100
            }) ?? throw new IOException("Unable to create the PDF."))
            {
                foreach (var frame in frames)
                {
                    var page = options.ForFrame(frame);
                    var size = page.PageSize;
                    var canvas = document.BeginPage(size.Width, size.Height);
                    DrawPage(canvas, drawing, frame, page);
                    document.EndPage();
                }
                document.Close();
            }

            // Do not publish a truncated stream or replace a file changed while rendering.
            using (var file = File.OpenRead(temporary))
            {
                Span<byte> end = stackalloc byte[16];
                file.Seek(-end.Length, SeekOrigin.End);
                file.ReadExactly(end);
                if (end.IndexOf("%%EOF"u8) < 0)
                    throw new InvalidDataException("Incomplete PDF.");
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
