using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering;

public static class InkRenderer
{
    public static void Draw(SKCanvas canvas, IReadOnlyList<Stroke> strokes)
    {
        using var paint = NewPaint();
        foreach (var stroke in strokes)
            DrawStroke(canvas, paint, stroke, Viewport.Origin);
    }

    internal static SKPaint NewPaint() => new() { IsAntialias = true, StrokeCap = SKStrokeCap.Round };

    // The sample before "start" joins a new section to the last cached segment.
    internal static void DrawStroke(SKCanvas canvas, SKPaint paint, Stroke stroke, Viewport view,
        int start = 0, uint? colorOverride = null)
    {
        var points = stroke.Points;
        if (start >= points.Count)
            return;

        paint.Color = new SKColor(colorOverride ?? stroke.Color);
        if (stroke.Kind == StrokeKind.Stamp)
        {
            StampFactory.Draw(canvas, paint, stroke, view);
            return;
        }
        float zoom = (float)view.Zoom;
        var previous = points[Math.Max(0, start - 1)];
        var a = view.ToScreen(previous);
        float width = stroke.WidthAt(previous) * zoom;
        if (stroke.Kind == StrokeKind.Highlighter)
        {
            // Paint one translucent path so joints and self-crossings retain the same opacity.
            paint.Color = paint.Color.WithAlpha(100);
            paint.StrokeWidth = width;
            if (points.Count == 1)
            {
                canvas.DrawPoint((float)a.X, (float)a.Y, paint);
                return;
            }
            using var path = new SKPath();
            path.MoveTo((float)a.X, (float)a.Y);
            for (int i = 1; i < points.Count; i++)
            {
                var p = view.ToScreen(points[i]);
                path.LineTo((float)p.X, (float)p.Y);
            }
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeJoin = SKStrokeJoin.Round;
            canvas.DrawPath(path, paint);
            paint.Style = SKPaintStyle.Fill;
            return;
        }
        if (stroke.Kind == StrokeKind.Circle && stroke.Radius > 0)
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = width;
            canvas.DrawCircle((float)a.X, (float)a.Y, (float)(stroke.Radius * zoom), paint);
            paint.Style = SKPaintStyle.Fill;
            return;
        }
        if (start == 0)
        {
            paint.StrokeWidth = width;
            canvas.DrawPoint((float)a.X, (float)a.Y, paint);
        }

        for (int i = Math.Max(1, start); i < points.Count; i++)
        {
            var p = points[i];
            var b = view.ToScreen(p);
            float next = stroke.WidthAt(p) * zoom;
            paint.StrokeWidth = (width + next) / 2;
            canvas.DrawLine((float)a.X, (float)a.Y, (float)b.X, (float)b.Y, paint);
            a = b;
            width = next;
        }
    }
}
