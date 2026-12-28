using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering;

public static class OverlayRenderer
{
    public static void Draw(SKCanvas canvas, Viewport view, Overlay overlay, bool light)
    {
        if (overlay.Shape is null && overlay.Lasso.IsEmpty && overlay.Selection.IsEmpty)
            return;

        using var paint = InkRenderer.NewPaint();
        if (overlay.Shape is { } preview)
            InkRenderer.DrawStroke(canvas, paint, preview, view);

        var moved = view.Pan(overlay.Offset.X * view.Zoom, overlay.Offset.Y * view.Zoom);
        if (overlay.Offset != default)
        {
            foreach (var stroke in overlay.Selection)
                InkRenderer.DrawStroke(canvas, paint, stroke, moved);
        }

        paint.Color = new SKColor(light ? 0xFF6843C0 : 0xFFCAB6FF);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 1.5f;
        if (overlay.Target is { } target)
        {
            var p = view.ToScreen(target);
            canvas.DrawCircle((float)p.X, (float)p.Y, 8, paint);
        }

        if (overlay.Selection.IsEmpty && overlay.Lasso.IsEmpty)
            return;

        // A shared bounding box alone can hide which vertices and sides were picked.
        if (overlay.Selection.Count is 2 or 3)
        {
            foreach (var item in overlay.Selection)
            {
                if (item.Kind is not (StrokeKind.Point or StrokeKind.Segment))
                    continue;
                foreach (var point in item.Points)
                {
                    var p = moved.ToScreen(point);
                    canvas.DrawCircle((float)p.X, (float)p.Y, 6, paint);
                }
            }
        }

        using var dash = SKPathEffect.CreateDash([5, 5], 0);
        paint.PathEffect = dash;
        if (!overlay.Selection.IsEmpty)
        {
            var box = InkEditor.SelectionBounds(overlay.Selection);
            var a = moved.ToScreen(new(box.Left, box.Top));
            var b = moved.ToScreen(new(box.Right, box.Bottom));
            canvas.DrawRoundRect(new SKRect((float)a.X - 5, (float)a.Y - 5,
                (float)b.X + 5, (float)b.Y + 5), 4, 4, paint);
        }

        if (!overlay.Lasso.IsEmpty)
        {
            using var path = new SKPath();
            var start = view.ToScreen(overlay.Lasso[0]);
            path.MoveTo((float)start.X, (float)start.Y);
            foreach (var sample in overlay.Lasso)
            {
                var point = view.ToScreen(sample);
                path.LineTo((float)point.X, (float)point.Y);
            }
            path.Close();
            canvas.DrawPath(path, paint);
        }
    }
}
