namespace LemmaPlusPlus.Core.Ink;

public readonly record struct SnapOptions(bool Grid, bool Endpoints, double Spacing = 24)
{
    public InkPoint? FindTarget(InkPoint input, Viewport view, IReadOnlyList<Stroke> strokes)
    {
        InkPoint? target = null;
        double best = 10 / view.Zoom;
        if (Endpoints)
        {
            foreach (var stroke in strokes)
            {
                if (stroke.Kind is StrokeKind.Ink or StrokeKind.Highlighter or StrokeKind.Stamp)
                    continue;
                foreach (var point in stroke.Points)
                {
                    double distance = point.DistanceTo(input);
                    if (distance <= best)
                    {
                        target = point;
                        best = distance;
                    }
                }
            }
        }

        if (target is null && Grid)
        {
            double step = view.GridStep(Spacing);
            target = new(Math.Round(input.X / step) * step, Math.Round(input.Y / step) * step);
        }
        return target;
    }
}

public enum DrawingTool { Pen, Eraser, Select, Hand, Point, Segment, Circle, Highlighter }

public readonly record struct PenStyle(uint Color, float Width, double Smoothing = 0)
{
    public Stroke Shape(DrawingTool tool, InkPoint origin, InkPoint end) => tool switch
    {
        DrawingTool.Point => new(Color, [end], Math.Max(6, Width * 2), StrokeKind.Point),
        DrawingTool.Segment => new(Color, [origin, end], Width, StrokeKind.Segment),
        DrawingTool.Circle => new(Color, [origin, end], Width, StrokeKind.Circle),
        _ => throw new ArgumentOutOfRangeException(nameof(tool))
    };
}
