using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Rendering;
using SkiaSharp;

namespace LemmaPlusPlus.Desktop.Controls;

public sealed class LabelPreview : Control
{
    private Stroke? _label;

    public bool ShowText(string? text, double size)
    {
        try
        {
            _label = string.IsNullOrWhiteSpace(text) ? null :
                StampFactory.CreateText(text, default, size, 0xffe6dcff);
        }
        catch (ArgumentException) { _label = null; }
        InvalidateVisual();
        return _label is null || !StampFactory.HasMathFallback(_label);
    }

    public override void Render(DrawingContext context)
    {
        if (_label != null)
            context.Custom(new PreviewFrame(new Rect(Bounds.Size), _label));
    }

    private sealed class PreviewFrame(Rect area, Stroke label) : ICustomDrawOperation
    {
        public Rect Bounds => area;
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => false;
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
                return;
            using var lease = feature.Lease();
            using var restore = new SKAutoCanvasRestore(lease.SkCanvas);
            double scale = Math.Min(1, Math.Min((area.Width - 22) / (label.Radius * 2),
                (area.Height - 12) * label.Stamp!.Aspect / (label.Radius * 2)));
            if (scale <= 0)
                return;
            lease.SkCanvas.Translate((float)area.Center.X, (float)area.Center.Y);
            lease.SkCanvas.Scale((float)scale);
            InkRenderer.Draw(lease.SkCanvas, [label]);
        }
    }
}
