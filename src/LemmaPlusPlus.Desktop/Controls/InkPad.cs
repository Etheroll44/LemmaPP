using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Controls;

/// <summary>Routes pointer samples to the current sketch or the isolated pen test.</summary>
public sealed class InkPad : Control
{
    private static readonly IBrush Desk = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse("#7222212C"));
    private static readonly Pen PageBorder = new(Brushes.MediumPurple, 1.5);
    private IPointer? _active;
    private InkLayer? _layer;
    private readonly DispatcherTimer _holdTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private Point? _holdPosition;
    private Point _last;
    private bool _panning;
    private bool _middleButton;
    private bool _erasing;
    private bool _showingRing;
    internal event Action<Point?>? EraserMoved;
    internal event Action<Stroke?>? Measuring;
    internal bool LockAngles { get; set; }
    internal bool AddToSelection { get; set; }
    internal Stroke? ConstructionPreview { get; private set; }

    internal void PreviewConstruction(Construction? choice)
    {
        ConstructionPreview = choice?.Draw(new(Monitor?.IsLight == true ? 0xff00786c : 0xff75e4c9, 2.5f));
        InvalidateVisual();
    }
    internal bool IsDrawing => _active is not null;
    internal bool SpaceHeld { get; set; }
    private DrawingViewModel? Monitor => DataContext as DrawingViewModel;

    public static readonly StyledProperty<bool> ShowGridProperty =
        AvaloniaProperty.Register<InkPad, bool>(nameof(ShowGrid));
    public static readonly StyledProperty<double> GridSpacingProperty =
        AvaloniaProperty.Register<InkPad, double>(nameof(GridSpacing), 24);
    public static readonly StyledProperty<DrawingTool> ToolProperty =
        AvaloniaProperty.Register<InkPad, DrawingTool>(nameof(Tool));
    public static readonly StyledProperty<bool> PartialEraseProperty =
        AvaloniaProperty.Register<InkPad, bool>(nameof(PartialErase));
    public static readonly StyledProperty<bool> StraightenOnHoldProperty =
        AvaloniaProperty.Register<InkPad, bool>(nameof(StraightenOnHold));

    public bool PartialErase
    {
        get => GetValue(PartialEraseProperty);
        set => SetValue(PartialEraseProperty, value);
    }

    public bool StraightenOnHold
    {
        get => GetValue(StraightenOnHoldProperty);
        set => SetValue(StraightenOnHoldProperty, value);
    }

    public DrawingTool Tool
    {
        get => GetValue(ToolProperty);
        set => SetValue(ToolProperty, value);
    }

    public bool ShowGrid
    {
        get => GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    public double GridSpacing
    {
        get => GetValue(GridSpacingProperty);
        set => SetValue(GridSpacingProperty, value);
    }

    static InkPad() => AffectsRender<InkPad>(ShowGridProperty, GridSpacingProperty, ToolProperty);

    public InkPad()
    {
        _holdTimer.Tick += (_, _) =>
        {
            _holdTimer.Stop();
            if (_active?.Captured == this && StraightenOnHold && Monitor?.Editor.TryStraighten() == true)
            {
                _holdPosition = null;
                InvalidateVisual();
            }
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ToolProperty)
        {
            ShowEraser(null);
            Cursor = new Cursor(Tool == DrawingTool.Hand ? StandardCursorType.Hand : StandardCursorType.Cross);
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Finish();
        _layer?.Dispose();
        _layer = null;
        base.OnDetachedFromVisualTree(e);
    }

    public override void Render(DrawingContext context)
    {
        if (Monitor is not { } drawing)
            return;
        var area = new Rect(Bounds.Size);
        context.DrawRectangle(Brushes.Transparent, null, area);
        var overlay = drawing.Editor.CaptureOverlay();
        if (_active is null && ConstructionPreview is not null)
            overlay = overlay with { Shape = ConstructionPreview };
        context.Custom(new PadFrame(area, drawing.Kind, ShowGrid, GridSpacing, drawing.View,
            _layer ??= new InkLayer(), drawing.Editor.CaptureFrame(), overlay));
        if (drawing.Preferences.ShowPageEdges && !drawing.PrintFrames.IsEmpty)
        {
            // Shade gaps in a vertical stack. Custom overlapping PDF crops only need outlines.
            var pages = drawing.PrintFrames;
            bool stack = true;
            for (int i = 1; i < pages.Count; i++)
                if (pages[i].Top < pages[i - 1].Bottom)
                    stack = false;
            double y = 0;
            foreach (var frame in drawing.PrintFrames)
            {
                var a = drawing.View.ToScreen(new(frame.Left, frame.Top));
                var b = drawing.View.ToScreen(new(frame.Right, frame.Bottom));
                var rect = new Rect(new Point(a.X, a.Y), new Point(b.X, b.Y));
                if (stack)
                {
                    double top = Math.Clamp(rect.Top, 0, area.Height);
                    double bottom = Math.Clamp(rect.Bottom, 0, area.Height);
                    double left = Math.Clamp(rect.Left, 0, area.Width);
                    double right = Math.Clamp(rect.Right, 0, area.Width);
                    if (top > y)
                        context.DrawRectangle(Desk, null, new Rect(0, y, area.Width, top - y));
                    if (bottom > top)
                    {
                        context.DrawRectangle(Desk, null, new Rect(0, top, left, bottom - top));
                        context.DrawRectangle(Desk, null, new Rect(right, top, area.Width - right, bottom - top));
                    }
                    y = bottom;
                }
                if (rect.Intersects(area))
                    context.DrawRectangle(null, PageBorder, rect);
            }
            if (stack && y < area.Height)
                context.DrawRectangle(Desk, null, new Rect(0, y, area.Width, area.Height - y));
        }
    }

    internal void Edit(Action<InkEditor> action)
    {
        if (Monitor is not { } drawing)
            return;
        Finish();
        action(drawing.Editor);
        drawing.UpdateState();
        Focus();
        InvalidateVisual();
    }

    internal void Zoom(double factor, Point? at = null)
    {
        if (_active is not null || Monitor is not { IsTest: false } drawing)
            return;

        var center = at ?? new Rect(Bounds.Size).Center;
        drawing.View = drawing.View.ZoomAt(center.X, center.Y, factor);
        InvalidateVisual();
    }

    internal void ResetView(bool fit)
    {
        if (_active is not null || Monitor is not { IsTest: false } drawing)
            return;

        drawing.View = fit
            ? Viewport.Fit(drawing.Pad.Completed, Bounds.Width, Bounds.Height)
            : Viewport.Origin;
        InvalidateVisual();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Monitor is { IsTest: false } drawing && e.Delta.Y != 0)
        {
            double direction = drawing.Preferences.ReverseZoom ? -1 : 1;
            Zoom(Math.Pow(1.15, direction * e.Delta.Y), e.GetPosition(this));
            e.Handled = true;
        }
    }

    private DrawingTool EffectiveTool(PointerPoint point, DrawingViewModel drawing) =>
        !drawing.IsTest && point.Pointer.Type == PointerType.Pen &&
        (point.Properties.IsEraser || (drawing.Preferences.BarrelEraser && point.Properties.IsBarrelButtonPressed))
            ? DrawingTool.Eraser : Tool;

    private void ShowEraser(Point? position)
    {
        if (position.HasValue || _showingRing)
            EraserMoved?.Invoke(position);
        _showingRing = position.HasValue;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_active is not null || Monitor is not { } drawing)
            return;

        var point = e.GetCurrentPoint(this);
        var props = point.Properties;
        drawing.Observe(point, props.IsLeftButtonPressed);
        if (e.Pointer.Type == PointerType.Touch)
            return;

        _middleButton = props.IsMiddleButtonPressed;
        _panning = !drawing.IsTest && (_middleButton || ((Tool == DrawingTool.Hand || SpaceHeld) && props.IsLeftButtonPressed));
        if (!_panning && (!props.IsLeftButtonPressed || (drawing.IsTest && props.IsEraser) ||
            (drawing.Preferences.PenOnly && e.Pointer.Type != PointerType.Pen)))
            return;

        Focus();
        var tool = EffectiveTool(point, drawing);
        if (!_panning && tool == DrawingTool.Select && (AddToSelection || e.KeyModifiers.HasFlag(KeyModifiers.Shift)))
        {
            drawing.Editor.ToggleSelectionAt(Sample(point, drawing), drawing.View);
            drawing.UpdateState();
            InvalidateVisual();
            e.Handled = true;
            return;
        }
        _last = point.Position;
        _active = e.Pointer;
        _active.Capture(this);
        _erasing = !_panning && tool == DrawingTool.Eraser;
        ShowEraser(_erasing ? point.Position : null);
        if (!_panning)
        {
            var prefs = drawing.Preferences;
            var snap = new SnapOptions(prefs.Snap && prefs.SnapGrid && ShowGrid,
                prefs.Snap && prefs.SnapEndpoints, GridSpacing);
            drawing.Editor.Begin(tool, Sample(point, drawing), new(drawing.SelectedColor, (float)prefs.Width, prefs.Smoothing),
                drawing.View, snap, PartialErase, prefs.EraserDiameter);
            if (StraightenOnHold && tool == DrawingTool.Pen && !drawing.IsTest)
                _holdPosition = point.Position;
            drawing.UpdateState();
        }
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_active is not null && e.Pointer != _active)
            return;

        var current = e.GetCurrentPoint(this);
        Monitor?.Observe(current, current.Properties.IsLeftButtonPressed);
        if (Monitor is not { } drawing)
            return;

        bool show = _active is not null ? _erasing :
            !SpaceHeld && e.Pointer.Type != PointerType.Touch &&
            (!drawing.Preferences.PenOnly || e.Pointer.Type == PointerType.Pen) &&
            EffectiveTool(current, drawing) == DrawingTool.Eraser;
        ShowEraser(show ? current.Position : null);
        if (_active is null)
            return;

        if (_panning)
            Pan(drawing, current.Position);
        else
        {
            if (_erasing || Tool is DrawingTool.Pen or DrawingTool.Select or DrawingTool.Highlighter)
            {
                foreach (var point in e.GetIntermediatePoints(this))
                    drawing.Editor.Move(Sample(point, drawing));
            }
            drawing.Editor.Move(Sample(current, drawing), LockAngles || e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            if (!_erasing && Tool is DrawingTool.Segment or DrawingTool.Circle)
                Measuring?.Invoke(drawing.Editor.CaptureOverlay().Shape);
            // Restart only on substantial movement so small pen jitter doesn't cancel a hold.
            if (_holdPosition is { } held && double.Hypot(current.Position.X - held.X, current.Position.Y - held.Y) > 2)
            {
                _holdPosition = current.Position;
                _holdTimer.Stop();
                _holdTimer.Start();
            }
        }
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var current = e.GetCurrentPoint(this);
        if (e.Pointer == _active && Monitor is { } drawing &&
            !(_middleButton ? current.Properties.IsMiddleButtonPressed : current.Properties.IsLeftButtonPressed))
        {
            if (_panning)
                Pan(drawing, current.Position);
            else
                drawing.Editor.Move(Sample(current, drawing), LockAngles || e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            Finish(cancelPreview: false);
            e.Handled = true;
        }

        if (_active is null)
            Monitor?.Observe(current, false);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (e.Pointer == _active)
            Finish();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        ShowEraser(null);
        if (_active is null)
            Monitor?.Pause();
    }

    internal void Finish(bool cancelPreview = true)
    {
        if (cancelPreview || Tool != DrawingTool.Eraser)
            ShowEraser(null);
        _erasing = false;
        _holdTimer.Stop();
        _holdPosition = null;
        var pointer = _active;
        _active = null;
        Measuring?.Invoke(null);
        Monitor?.Editor.Finish(cancelPreview);
        Monitor?.UpdateState();
        if (pointer?.Captured == this)
            pointer.Capture(null);
        Monitor?.Pause();
        InvalidateVisual();
    }

    private void Pan(DrawingViewModel drawing, Point position)
    {
        var delta = position - _last;
        drawing.View = drawing.View.Pan(delta.X, delta.Y);
        _last = position;
    }

    private static InkPoint Sample(PointerPoint point, DrawingViewModel drawing) =>
        drawing.View.ToWorld(point.Position.X, point.Position.Y) with
        {
            Pressure = point.Pointer.Type == PointerType.Pen && drawing.Preferences.UsePressure
                ? (float)Math.Pow(Math.Clamp(point.Properties.Pressure, 0, 1), drawing.Preferences.PressureCurve)
                : null
        };
}
