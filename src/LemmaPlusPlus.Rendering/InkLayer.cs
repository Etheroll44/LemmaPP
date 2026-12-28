using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering;

/// <summary>
/// One viewport-sized raster per visible editor. Only the render thread draws.
/// The UI thread can detach the control while a queued frame still references the layer.
/// </summary>
public sealed class InkLayer : IDisposable
{
    private readonly Lock _gate = new();
    private SKSurface? _surface;
    private object? _series;
    private IReadOnlySet<Stroke>? _hidden;
    private IReadOnlyList<Stroke>? _preview;
    private (float Width, float Height, float Scale, Viewport View, Paper Paper) _key;
    private int _completed;
    private int _samples;
    private bool _disposed;

    public void Draw(SKCanvas target, float width, float height, Paper paper, Viewport view, InkFrame frame,
        IReadOnlySet<Stroke>? hidden = null)
    {
        if (width <= 0 || height <= 0)
            return;

        lock (_gate)
        {
            if (_disposed)
                return;

            // Limit scratch memory to about 64 MiB even on very large HiDPI displays.
            float scale = Math.Min(Math.Abs(target.TotalMatrix.ScaleX),
                MathF.Sqrt(16_000_000f / (width * height)));
            if (scale <= 0)
                return;

            var key = (width, height, scale, view, paper);
            int pixelsX = (int)Math.Ceiling(width * scale);
            int pixelsY = (int)Math.Ceiling(height * scale);
            if (_surface is null || _key.Width != width || _key.Height != height || _key.Scale != scale)
            {
                _surface?.Dispose();
                _surface = SKSurface.Create(new SKImageInfo(pixelsX, pixelsY));
                _surface.Canvas.Scale(scale);
                _series = null;
            }

            var canvas = _surface.Canvas;
            var marker = frame.Active?.Kind == StrokeKind.Highlighter ? frame.Active : null;
            int activeCount = marker is null ? frame.Active?.Points.Count ?? 0 : 0;
            if (_key.View != view && _series == frame.Series && _key.Paper == paper &&
                _hidden == hidden && _completed == frame.Completed.Count && _samples == 0 && activeCount == 0 &&
                TryPan(_surface, view, pixelsX, pixelsY, frame, hidden))
            {
                _key = key;
            }
            if (_series is not null && _key == key && _samples == 0 && frame.Active is null &&
                (_series != frame.Series || _hidden != hidden) &&
                TryRefreshRegion(canvas, pixelsX, pixelsY, frame, hidden))
            {
                _series = frame.Series;
                _completed = frame.Completed.Count;
                _hidden = hidden;
            }
            if (_series != frame.Series || _key != key || _hidden != hidden || _completed > frame.Completed.Count
                || (_completed == frame.Completed.Count && _samples > activeCount))
            {
                _key = key;
                _hidden = hidden;
                _series = frame.Series;
                _completed = _samples = 0;
                paper.Draw(canvas, pixelsX / scale, pixelsY / scale, view);
            }

            if (_completed < frame.Completed.Count || _samples < activeCount)
            {
                using var paint = InkRenderer.NewPaint();
                var visible = InkBounds.At(view.ToWorld(0, 0))
                    .Union(InkBounds.At(view.ToWorld(pixelsX / scale, pixelsY / scale))).Expand(1 / (scale * view.Zoom));
                for (; _completed < frame.Completed.Count; _completed++)
                {
                    var stroke = frame.Completed[_completed];
                    if (visible.Intersects(stroke.Bounds) && hidden?.Contains(stroke) != true)
                        InkRenderer.DrawStroke(canvas, paint, stroke, view, _samples);
                    _samples = 0;
                }

                if (marker is null && frame.Active is { } active)
                {
                    InkRenderer.DrawStroke(canvas, paint, active, view, _samples);
                    _samples = activeCount;
                }
            }

            _preview = hidden is { Count: > 0 } || frame.Changes.Count > 0 ? frame.Completed : null;
            using var restore = new SKAutoCanvasRestore(target);
            target.ClipRect(new SKRect(0, 0, width, height));
            target.Scale(1 / scale);
            target.DrawSurface(_surface, 0, 0, null);
            // The active highlighter is composited once per frame, then baked on release.
            if (marker is not null)
            {
                target.Scale(scale);
                using var paint = InkRenderer.NewPaint();
                InkRenderer.DrawStroke(target, paint, marker, view);
            }
        }
    }

    // Restrict repainting to changed strokes. For a different drawing, a gap in
    // the cut history or a different view we replay the entire viewport instead.
    private bool TryRefreshRegion(SKCanvas canvas, int width, int height, InkFrame frame, IReadOnlySet<Stroke>? hidden)
    {
        // On pen-up the committed drawing often matches the last eraser preview.
        // A partial cut keeps its immutable list. Whole-stroke erasing removes
        // hidden strokes, so verify all survivors in paint order before reuse.
        if (_preview is not null && hidden is not { Count: > 0 } && _series != frame.Series)
        {
            if (_hidden is not { Count: > 0 })
            {
                if (ReferenceEquals(_preview, frame.Completed))
                    return true;
            }
            else if (_preview.Count - _hidden.Count == frame.Completed.Count &&
                _preview.Where(stroke => !_hidden.Contains(stroke)).SequenceEqual(frame.Completed))
                return true;
        }

        InkBounds? dirty = null;
        if (_series == frame.Series)
        {
            if (_completed != frame.Completed.Count)
                return false;
        }
        else
        {
            for (int i = frame.Changes.Count - 1; i >= 0; i--)
            {
                var change = frame.Changes[i];
                dirty = dirty?.Union(change.Bounds) ?? change.Bounds;
                if (change.PreviousSeries == _series && change.PreviousCount == _completed)
                    break;
                if (i == 0)
                    return false;
            }
            if (dirty is null)
                return false;
        }

        if (_hidden != hidden)
        {
            void IncludeDifference(IReadOnlySet<Stroke>? before, IReadOnlySet<Stroke>? after)
            {
                if (before is null)
                    return;
                foreach (var stroke in before)
                    if (after?.Contains(stroke) != true)
                        dirty = dirty?.Union(stroke.Bounds) ?? stroke.Bounds;
            }
            IncludeDifference(_hidden, hidden);
            IncludeDifference(hidden, _hidden);
        }
        if (dirty is not { } area)
            return true;

        var view = _key.View;
        float scale = _key.Scale;
        var a = view.ToScreen(new(area.Left, area.Top));
        var b = view.ToScreen(new(area.Right, area.Bottom));
        // Align the clip with device pixels and allow for antialiasing on both sides.
        var clip = new SKRect((float)Math.Max(0, Math.Floor(a.X * scale) - 2),
            (float)Math.Max(0, Math.Floor(a.Y * scale) - 2),
            (float)Math.Min(width, Math.Ceiling(b.X * scale) + 2),
            (float)Math.Min(height, Math.Ceiling(b.Y * scale) + 2));
        if (clip.Width <= 0 || clip.Height <= 0)
            return true;

        // Skia antialiases clipped paths slightly differently right at the clip edge.
        // Draw a border around the patch, then copy only the untouched interior.
        if (clip.Width * clip.Height > width * height / 2f)
            return false;
        const int border = 8;
        int left = Math.Max(0, (int)clip.Left - border), top = Math.Max(0, (int)clip.Top - border);
        int right = Math.Min(width, (int)clip.Right + border), bottom = Math.Min(height, (int)clip.Bottom + border);
        using var patch = SKSurface.Create(new SKImageInfo(right - left, bottom - top));
        if (patch is null)
            return false;
        var buffer = patch.Canvas;
        buffer.Translate(-left, -top);
        buffer.Scale(scale);
        _key.Paper.Draw(buffer, width / scale, height / scale, view);
        var visible = InkBounds.At(view.ToWorld(clip.Left / scale, clip.Top / scale))
            .Union(InkBounds.At(view.ToWorld(clip.Right / scale, clip.Bottom / scale))).Expand(1 / (scale * view.Zoom));
        using var paint = InkRenderer.NewPaint();
        foreach (var stroke in frame.Completed)
            if (visible.Intersects(stroke.Bounds) && hidden?.Contains(stroke) != true)
                InkRenderer.DrawStroke(buffer, paint, stroke, view);
        using var restore = new SKAutoCanvasRestore(canvas);
        canvas.ResetMatrix();
        canvas.ClipRect(clip);
        canvas.DrawSurface(patch, left, top);
        return true;
    }

    // Reuse the overlap only for exact physical-pixel shifts. Fractional translations
    // and zoom changes must rasterize from the original geometry to avoid blur and drift.
    private bool TryPan(SKSurface surface, Viewport view, int width, int height, InkFrame frame,
        IReadOnlySet<Stroke>? hidden)
    {
        float scale = _key.Scale;
        if (view.Zoom != _key.View.Zoom)
            return false;
        double x = (view.X - _key.View.X) * scale, y = (view.Y - _key.View.Y) * scale;
        if (Math.Abs(x) >= width || Math.Abs(y) >= height ||
            Math.Abs(x - Math.Round(x)) > 1e-5 || Math.Abs(y - Math.Round(y)) > 1e-5)
            return false;

        int dx = (int)Math.Round(x), dy = (int)Math.Round(y);
        var canvas = surface.Canvas;
        using var restore = new SKAutoCanvasRestore(canvas);
        canvas.ResetMatrix();
        using (var old = surface.Snapshot())
            canvas.DrawImage(old, dx, dy);
        canvas.ClipRect(new SKRect(dx, dy, width + dx, height + dy), SKClipOperation.Difference);
        canvas.Scale(scale);
        _key.Paper.Draw(canvas, width / scale, height / scale, view);

        double fringe = 1 / (scale * view.Zoom);
        var topLeft = view.ToWorld(0, 0);
        var bottomRight = view.ToWorld(width / scale, height / scale);
        var visible = InkBounds.At(topLeft).Union(InkBounds.At(bottomRight)).Expand(fringe);
        var cached = InkBounds.At(_key.View.ToWorld(0, 0))
            .Union(InkBounds.At(_key.View.ToWorld(width / scale, height / scale))).Expand(-fringe);
        using var paint = InkRenderer.NewPaint();
        foreach (var stroke in frame.Completed)
        {
            if (visible.Intersects(stroke.Bounds) && !cached.Contains(stroke.Bounds) && hidden?.Contains(stroke) != true)
                InkRenderer.DrawStroke(canvas, paint, stroke, view);
        }
        return true;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _preview = null;
            _hidden = null;
            _surface?.Dispose();
            _surface = null;
        }
    }
}
