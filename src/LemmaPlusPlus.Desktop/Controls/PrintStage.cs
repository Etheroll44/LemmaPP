using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Rendering;
using SkiaSharp;

namespace LemmaPlusPlus.Desktop.Controls;

/// <summary>Frames live in drawing coordinates. A drag edits only a temporary outline until release.</summary>
public sealed class PrintStage : Control
{
    private enum Drag { None, Pan, Add, Move, Resize }
    private readonly record struct Layout(ImmutableList<InkBounds> Pages, int Index);

    private readonly List<Layout> _undo = [], _redo = [];
    private Sketch? _sketch;
    private InkLayer? _layer;
    private InkBounds _content;
    private Viewport _view;
    private IPointer? _pointer;
    private Drag _drag;
    private Point _start;
    private InkPoint _fixed;
    private InkBounds? _draft;
    private static readonly IBrush Active = Brush("#AF95FF"), Passive = Brush("#8973C3");
    private static readonly IBrush Tint = Brush("#166F48D8"), Badge = Brush("#6848BD");
    private static IBrush Brush(string color) => new ImmutableSolidColorBrush(Color.Parse(color));

    internal ImmutableList<InkBounds> Frames { get; private set; } = [];
    internal int Selected { get; private set; } = -1;
    internal bool Adding { get; private set; }
    internal bool Preview { get; private set; }
    internal bool CanUndo => _undo.Count != 0;
    internal bool CanRedo => _redo.Count != 0;
    internal bool ReverseZoom { get; set; }
    internal PdfOptions Options { get; set; }
    internal event Action? Changed;

    internal void Begin(Sketch sketch, int pageIndex = 0)
    {
        End();
        _sketch = sketch;
        _content = PdfExporter.DrawingBounds(sketch);
        Frames = sketch.PrintFrames;
        Selected = Frames.IsEmpty ? -1 : Math.Clamp(pageIndex, 0, Frames.Count - 1);
        Preview = false;
        Fit();
        Update();
    }

    internal void End()
    {
        ResetDrag();
        _undo.Clear();
        _redo.Clear();
        _sketch = null;
        _layer?.Dispose();
        _layer = null;
        Adding = false;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _layer?.Dispose();
        _layer = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void Update()
    {
        InvalidateVisual();
        Changed?.Invoke();
    }

    internal void SetPreview(bool preview)
    {
        ResetDrag();
        Adding = false;
        Preview = preview;
        Update();
    }

    internal void ToggleAdd()
    {
        ResetDrag();
        Preview = false;
        Adding = !Adding && Frames.Count < PdfExporter.PageLimit;
        Update();
    }

    internal void Select(int offset)
    {
        if (Frames.IsEmpty)
            return;
        ResetDrag();
        Adding = false;
        Selected = Math.Clamp(Selected + offset, 0, Frames.Count - 1);
        if (!new Rect(Bounds.Size).Intersects(Screen(Frames[Selected])))
            Fit();
        Update();
    }

    internal void Remove()
    {
        if (Selected >= 0)
            Commit(Frames.RemoveAt(Selected), Math.Min(Selected, Frames.Count - 2));
    }

    internal void Reorder(int delta)
    {
        int next = Selected + delta;
        if (Selected >= 0 && next >= 0 && next < Frames.Count)
            Commit(Frames.RemoveAt(Selected).Insert(next, Frames[Selected]), next);
    }

    private void Commit(ImmutableList<InkBounds> frames, int selected)
    {
        ResetDrag();
        Adding = false;
        _undo.Add(new(Frames, Selected));
        if (_undo.Count > 128)
            _undo.RemoveAt(0);
        _redo.Clear();
        Frames = frames;
        Selected = selected;
        Update();
    }

    internal void Undo(bool redo = false)
    {
        var source = redo ? _redo : _undo;
        if (source.Count == 0)
            return;
        ResetDrag();
        Adding = false;
        (redo ? _undo : _redo).Add(new(Frames, Selected));
        (Frames, Selected) = source[^1];
        source.RemoveAt(source.Count - 1);
        Update();
    }

    internal void Fit()
    {
        var box = _content;
        foreach (var frame in Frames)
            box = box.Union(frame);
        double width = Bounds.Width, height = Bounds.Height;
        double scale = Math.Min(8, Math.Min(Math.Max(1, width - 84) / (box.Right - box.Left),
            Math.Max(1, height - 84) / (box.Bottom - box.Top)));
        _view = new(scale, (width - (box.Left + box.Right) * scale) / 2,
            (height - (box.Top + box.Bottom) * scale) / 2);
        InvalidateVisual();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_sketch is not null && _drag == Drag.None)
            Fit();
    }

    internal void Zoom(double factor, Point? at = null)
    {
        if (_drag != Drag.None || Preview)
            return;
        var point = at ?? new Rect(Bounds.Size).Center;
        var anchor = _view.ToWorld(point.X, point.Y);
        double scale = Math.Clamp(_view.Zoom * factor, 1e-10, 8);
        _view = new(scale, point.X - anchor.X * scale, point.Y - anchor.Y * scale);
        InvalidateVisual();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        Zoom(Math.Pow(1.15, Math.Clamp(ReverseZoom ? -e.Delta.Y : e.Delta.Y, -5, 5)), e.GetPosition(this));
        e.Handled = true;
    }

    private Rect Screen(InkBounds frame)
    {
        var a = _view.ToScreen(new(frame.Left, frame.Top));
        var b = _view.ToScreen(new(frame.Right, frame.Bottom));
        return new Rect(new Point(a.X, a.Y), new Point(b.X, b.Y));
    }

    private (int Index, Drag Mode) Hit(Point point)
    {
        if (!Adding)
        {
            if (Selected >= 0)
            {
                var rect = Screen(Frames[Selected]);
                bool left = Math.Abs(point.X - rect.Left) < 10, top = Math.Abs(point.Y - rect.Top) < 10;
                if ((left || Math.Abs(point.X - rect.Right) < 10) &&
                    (top || Math.Abs(point.Y - rect.Bottom) < 10))
                {
                    _fixed = _view.ToWorld(left ? rect.Right : rect.Left, top ? rect.Bottom : rect.Top);
                    return (Selected, Drag.Resize);
                }
                if (rect.Contains(point))
                    return (Selected, Drag.Move);
            }
            for (int i = Frames.Count - 1; i >= 0; i--)
                if (Screen(Frames[i]).Contains(point))
                    return (i, Drag.Move);
        }
        return (-1, Frames.Count < PdfExporter.PageLimit ? Drag.Add : Drag.None);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (_sketch is null || Preview || _pointer is not null)
            return;
        var point = e.GetCurrentPoint(this);
        _start = point.Position;
        if (point.Properties.IsMiddleButtonPressed || point.Properties.IsRightButtonPressed)
            _drag = Drag.Pan;
        else if (point.Properties.IsLeftButtonPressed)
        {
            var hit = Hit(_start);
            _drag = hit.Mode;
            if (hit.Index >= 0)
                Selected = hit.Index;
            if (_drag == Drag.Add)
                _fixed = _view.ToWorld(_start.X, _start.Y);
        }
        if (_drag == Drag.None)
            return;
        Focus();
        _pointer = e.Pointer;
        _pointer.Capture(this);
        e.Handled = true;
        Update();
    }

    private void Move(Point point)
    {
        var delta = point - _start;
        if (_drag == Drag.Pan)
        {
            _view = _view.Pan(delta.X, delta.Y);
            _start = point;
        }
        else if (_drag == Drag.Move)
        {
            var frame = Frames[Selected];
            double dx = delta.X / _view.Zoom, dy = delta.Y / _view.Zoom;
            _draft = new(frame.Left + dx, frame.Top + dy, frame.Right + dx, frame.Bottom + dy);
        }
        else
        {
            var end = _view.ToWorld(point.X, point.Y);
            _draft = InkBounds.At(_fixed).Union(InkBounds.At(end));
        }
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (e.Pointer == _pointer)
        {
            Move(e.GetPosition(this));
            e.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_pointer != e.Pointer)
            return;
        Move(e.GetPosition(this));
        e.Handled = true;
        var draft = _draft;
        var action = _drag;
        ResetDrag();
        if (draft is not { } box)
            return;
        // Keep all frame coordinates within the editable document format's range.
        if (box.Left < -1e12 || box.Top < -1e12 || box.Right > 1e12 || box.Bottom > 1e12)
            return;
        var delta = e.GetPosition(this) - _start;
        if (action == Drag.Move && double.Hypot(delta.X, delta.Y) < 2)
            return;
        if (action != Drag.Move && (Screen(box).Width < 10 || Screen(box).Height < 10))
            return;
        if (action == Drag.Add)
            Commit(Frames.Add(box), Frames.Count);
        else
            Commit(Frames.SetItem(Selected, box), Selected);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        if (e.Pointer == _pointer)
            ResetDrag();
        base.OnPointerCaptureLost(e);
    }

    private void ResetDrag()
    {
        var previous = _pointer;
        _pointer = null;
        _draft = null;
        _drag = Drag.None;
        if (previous?.Captured == this)
            previous.Capture(null);
        InvalidateVisual();
    }

    internal bool Cancel()
    {
        if (_pointer is null && !Adding && !Preview)
            return false;
        SetPreview(false);
        return true;
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        if (_sketch is null || bounds.Width <= 0 || bounds.Height <= 0)
            return;
        context.DrawRectangle(Brushes.Transparent, null, bounds);
        if (Preview)
        {
            var region = Selected < 0 ? _content : Frames[Selected];
            context.Custom(new PreviewPage(bounds, _sketch, region, Options.ForFrame(region)));
            return;
        }

        context.Custom(new PadFrame(bounds, _sketch.Paper, _sketch.ShowGrid, _sketch.GridSpacing,
            _view, _layer ??= new InkLayer(), new InkFrame(_sketch, _sketch.Strokes, null),
            new Overlay([], [], [], default, null, null)));
        for (int i = 0; i < Frames.Count; i++)
            if (i != Selected)
                DrawOutline(context, Screen(Frames[i]), i, false);
        if (Selected >= 0)
            DrawOutline(context, Screen(_drag == Drag.Add ? Frames[Selected] : _draft ?? Frames[Selected]),
                Selected, _drag != Drag.Add);
        if (_drag == Drag.Add && _draft is { } draft)
            DrawOutline(context, Screen(draft), Frames.Count, true);
    }

    private static void DrawOutline(DrawingContext context, Rect rect, int index, bool selected)
    {
        var pen = new Pen(selected ? Active : Passive, selected ? 2 : 1.5);
        context.DrawRectangle(selected ? Tint : null, pen, rect);
        if (selected)
            foreach (var corner in new[] { rect.TopLeft, rect.TopRight, rect.BottomLeft, rect.BottomRight })
                context.DrawRectangle(Brushes.White, pen, new Rect(corner.X - 4, corner.Y - 4, 8, 8), 2, 2);
        var label = new FormattedText((index + 1).ToString(CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 13, Brushes.White);
        var badge = new Rect(rect.Left + 8, rect.Top + 8, Math.Max(23, label.Width + 10), 23);
        context.DrawRectangle(selected ? Badge : Passive, null, badge, 5, 5);
        context.DrawText(label, new Point(badge.Center.X - label.Width / 2, badge.Center.Y - label.Height / 2));
    }

    internal sealed class PreviewPage(Rect bounds, Sketch sketch, InkBounds region, PdfOptions options, float padding = 22)
        : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
                return;
            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;
            using var restore = new SKAutoCanvasRestore(canvas);
            var page = options.PageSize;
            float scale = Math.Min(((float)Bounds.Width - 2 * padding) / page.Width,
                ((float)Bounds.Height - 2 * padding) / page.Height);
            if (scale <= 0)
                return;
            canvas.Translate(((float)Bounds.Width - page.Width * scale) / 2, ((float)Bounds.Height - page.Height * scale) / 2);
            canvas.Scale(scale);
            PdfExporter.DrawPage(canvas, sketch, region, options);
        }
    }
}
