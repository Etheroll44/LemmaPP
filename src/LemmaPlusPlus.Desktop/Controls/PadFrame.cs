using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Controls;

internal sealed class PadFrame(Rect bounds, PaperKind kind, bool showGrid, double spacing,
    Viewport view, InkLayer? layer = null, InkFrame frame = default, Overlay overlay = default) : ICustomDrawOperation
{
    public Rect Bounds => bounds;
    public bool HitTest(Point point) => Bounds.Contains(point);
    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
    public void Dispose() { }

    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
            return;

        using var lease = feature.Lease();
        var canvas = lease.SkCanvas;
        var paper = new Paper(kind is PaperKind.Blank or PaperKind.GridPaper,
            kind == PaperKind.Canvas, showGrid, spacing);
        float width = (float)Bounds.Width;
        float height = (float)Bounds.Height;
        if (layer is null)
            paper.Draw(canvas, width, height, view);
        else
        {
            layer.Draw(canvas, width, height, paper, view, frame, overlay.Hidden.IsEmpty ? null : overlay.Hidden);
            OverlayRenderer.Draw(canvas, view, overlay, paper.Light);
        }
    }
}
