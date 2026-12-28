using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering;

public readonly record struct Paper(bool Light, bool Dots, bool ShowGrid, double Spacing = 24)
{
    public void Draw(SKCanvas canvas, float width, float height, Viewport view)
    {
        using var paint = new SKPaint { Color = new SKColor(Light ? 0xFFFAFAFD : 0xFF303035) };
        canvas.DrawRect(0, 0, width, height, paint);
        if (!ShowGrid)
            return;

        double step = view.GridStep(Spacing) * view.Zoom;
        double x0 = (view.X % step + step) % step;
        double y0 = (view.Y % step + step) % step;
        if (Dots)
        {
            paint.IsAntialias = true;
            paint.Color = new SKColor(0xFF4D4C55);
            for (double y = y0; y <= height; y += step)
            for (double x = x0; x <= width; x += step)
                canvas.DrawCircle((float)x, (float)y, 0.95f, paint);
        }
        else
        {
            paint.Color = new SKColor(Light ? 0xFFBFCFEF : 0xFF575265);
            for (double x = x0; x <= width; x += step)
                canvas.DrawRect((float)x, 0, 1, height, paint);
            for (double y = y0; y <= height; y += step)
                canvas.DrawRect(0, (float)y, width, 1, paint);
        }
    }
}
