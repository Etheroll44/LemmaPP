using System.Collections.Immutable;

namespace LemmaPlusPlus.Core.Ink;

public readonly record struct Overlay(ImmutableHashSet<Stroke> Selection, ImmutableHashSet<Stroke> Hidden,
    ImmutableList<InkPoint> Lasso, InkPoint Offset, Stroke? Shape, InkPoint? Target);

/// <summary>One pointer gesture previews changes and commits a single history entry on release.</summary>
public sealed class InkEditor
{
    private enum Gesture { Idle, Write, Erase, Lasso, Move, Construct }

    private Gesture _gesture;
    private InkPoint _start;
    private InkPoint _last;
    private InkPoint _filtered;
    private InkPoint _offset;
    private DrawingTool _tool;
    private PenStyle _style;
    private SnapOptions _snap;
    private Viewport _view;
    private double _eraseRadius;
    private EraserIndex? _eraseIndex;
    private ImmutableList<InkPoint> _lasso = [];
    private ImmutableHashSet<Stroke> _erased = [];
    private InkFrame? _preview;
    private Stroke? _shape;
    private InkPoint? _target;

    public InkDocument Document { get; } = new();
    public InkFrame CaptureFrame() => _preview ?? Document.Capture();
    public ImmutableHashSet<Stroke> Selection { get; private set; } = [];
    public Overlay CaptureOverlay() => new(Selection, _offset != default ? Selection : _erased,
        _lasso, _offset, _shape, _target);

    public void Begin(DrawingTool tool, InkPoint input, PenStyle style, Viewport view, SnapOptions snap = default,
        bool partialErase = false, double eraserDiameter = 14)
    {
        if (_gesture != Gesture.Idle)
            Finish();
        _style = style;
        _view = view;
        _tool = tool;
        _snap = snap;
        _start = _last = input;
        if (tool != DrawingTool.Select)
            Deselect();

        switch (tool)
        {
            case DrawingTool.Pen or DrawingTool.Highlighter:
                _gesture = Gesture.Write;
                _filtered = InkSample(input);
                Document.Begin(_filtered, style.Color, style.Width, tool == DrawingTool.Highlighter);
                break;
            case DrawingTool.Eraser:
                _eraseRadius = Math.Clamp(eraserDiameter, 2, 96) / (2 * view.Zoom);
                _gesture = Gesture.Erase;
                _eraseIndex = new(Document.Completed);
                if (partialErase)
                    _preview = Document.Capture();
                Erase(input);
                break;
            case DrawingTool.Select:
                BeginSelection(input);
                break;
            case DrawingTool.Point or DrawingTool.Segment or DrawingTool.Circle:
                _gesture = Gesture.Construct;
                _start = Resolve(input);
                _shape = _style.Shape(tool, _start, _start);
                break;
        }
    }

    private void BeginSelection(InkPoint input)
    {
        if (!Selection.IsEmpty && SelectionBounds(Selection).Expand(5 / _view.Zoom).Intersects(InkBounds.At(input)))
        {
            _gesture = Gesture.Move;
            return;
        }

        Deselect();
        if (Pick(input, _view) is { } stroke)
        {
            Selection = [stroke];
            _gesture = Gesture.Move;
            return;
        }
        _gesture = Gesture.Lasso;
        _lasso = [input];
    }

    private Stroke? Pick(InkPoint input, Viewport view)
    {
        for (int i = Document.Completed.Count - 1; i >= 0; i--)
        {
            var stroke = Document.Completed[i];
            if (HitTest.Touches(stroke, input, input, 5 / view.Zoom))
                return stroke;
        }
        return null;
    }

    public void ToggleSelectionAt(InkPoint input, Viewport view)
    {
        if (Pick(input, view) is { } stroke)
            Selection = Selection.Contains(stroke) ? Selection.Remove(stroke) : Selection.Add(stroke);
    }

    public void Construct(Construction choice, PenStyle style)
    {
        var stroke = choice.Draw(style);
        Document.Add(stroke);
        Selection = [stroke];
    }

    public static InkBounds SelectionBounds(IEnumerable<Stroke> selection) =>
        selection.Select(s => s.Bounds).Aggregate((a, b) => a.Union(b));

    private InkPoint Resolve(InkPoint input)
    {
        _target = _snap.FindTarget(input, _view, Document.Completed);
        return _target ?? input with { Pressure = null };
    }

    private InkPoint InkSample(InkPoint input) =>
        _tool == DrawingTool.Highlighter ? input with { Pressure = null } : input;

    public void Move(InkPoint input, bool constrainAngle = false)
    {
        if (input == _last)
            return;

        switch (_gesture)
        {
            case Gesture.Write when _shape is not null:
                _shape = StraightLine(input);
                break;
            case Gesture.Write:
                var sample = InkSample(input);
                double weight = Math.Clamp(_style.Smoothing, 0, 0.85);
                _filtered = weight == 0 ? sample : sample.Offset(
                    (_filtered.X - sample.X) * weight, (_filtered.Y - sample.Y) * weight);
                Document.Move(_filtered);
                break;
            case Gesture.Erase:
                Erase(input);
                break;
            case Gesture.Move:
                _offset = new(input.X - _start.X, input.Y - _start.Y);
                break;
            case Gesture.Lasso:
                if (_lasso[^1].DistanceTo(input) * _view.Zoom >= 2)
                    _lasso = _lasso.Add(input);
                break;
            case Gesture.Construct:
                if (constrainAngle && _tool == DrawingTool.Segment)
                {
                    _target = null;
                    _shape = _style.Shape(_tool, _start, GeometryMeasure.Constrain(_start, input));
                }
                else
                    _shape = _style.Shape(_tool, _start, Resolve(input));
                break;
        }
        _last = input;
    }

    private Stroke StraightLine(InkPoint end) => _style.Shape(DrawingTool.Segment,
        _start with { Pressure = null }, end with { Pressure = null });

    public bool TryStraighten()
    {
        if (_gesture != Gesture.Write || _tool != DrawingTool.Pen || _shape is not null ||
            Document.Capture().Active is not { } ink)
            return false;

        // Ignore dots, short marks, loops and handwriting even when the pen pauses.
        double length = _start.DistanceTo(_last);
        if (length * _view.Zoom < 24)
            return false;
        double tolerance = Math.Max(5 / _view.Zoom, length * 0.12);
        double traveled = 0;
        var previous = _start;
        foreach (var sample in ink.Points)
        {
            traveled += previous.DistanceTo(sample);
            if (traveled > length * 1.35 || HitTest.Distance(sample, _start, _last) > tolerance)
                return false;
            previous = sample;
        }

        // Draw the adjustable segment as an overlay without baking the previous pen path.
        _preview = new InkFrame(new object(), Document.Completed, null);
        _shape = StraightLine(_last);
        return true;
    }

    private void Erase(InkPoint point)
    {
        var index = _eraseIndex!;
        if (_preview is { } preview)
        {
            _preview = PartialEraser.Sweep(index, preview, _last, point, _eraseRadius);
            return;
        }
        foreach (var (stroke, _, _, _) in index.Candidates(Document.Completed.Count, _last, point, _eraseRadius))
        {
            if (!_erased.Contains(stroke) && HitTest.Touches(stroke, _last, point, _eraseRadius))
                _erased = _erased.Add(stroke);
        }
    }

    public void Finish(bool cancelPreview = false)
    {
        switch (_gesture)
        {
            case Gesture.Write when _shape is { Radius: > 0 } && !cancelPreview:
                Document.End(_shape);
                break;
            case Gesture.Write:
                // Finish at the exact tip position even when smoothing is enabled.
                Document.Move(InkSample(_last));
                Document.End();
                break;
            case Gesture.Erase when _preview is { } preview && !cancelPreview:
                Document.Commit(preview.Completed);
                break;
            case Gesture.Erase when !_erased.IsEmpty && !cancelPreview:
                Document.Commit(Document.Completed.RemoveAll(_erased.Contains));
                break;
            case Gesture.Move when _offset != default && !cancelPreview:
                Transform(stroke => stroke.Offset(_offset.X, _offset.Y));
                break;
            case Gesture.Lasso when !cancelPreview:
                Selection = HitTest.Enclosed(_lasso, Document.Completed);
                break;
            case Gesture.Construct when _shape is not null && !cancelPreview:
                if (_tool == DrawingTool.Point || _shape.Radius > 0)
                    Document.Add(_shape);
                break;
        }

        _gesture = Gesture.Idle;
        _preview = null;
        _eraseIndex = null;
        _erased = [];
        _lasso = [];
        _offset = default;
        _shape = null;
        _target = null;
    }

    public void SelectAll() => Selection = Document.Completed.ToImmutableHashSet();
    public void Deselect() => Selection = [];
    public void Duplicate(double distance) => Transform(stroke => stroke.Offset(distance, distance), duplicate: true);

    // A selection is a hash set. Traverse the document to preserve paint order on paste.
    public ImmutableList<Stroke> CopySelection() => Document.Completed.Where(Selection.Contains).ToImmutableList();

    public void Paste(ImmutableList<Stroke> strokes, InkPoint center)
    {
        if (strokes.IsEmpty)
            return;
        var source = Center(strokes);
        var copies = strokes.ConvertAll(stroke => stroke.Offset(center.X - source.X, center.Y - source.Y));
        Document.Commit(Document.Completed.AddRange(copies), append: true);
        Selection = copies.ToImmutableHashSet();
    }

    public void RecolorSelection(uint color)
    {
        if (Selection.Any(stroke => stroke.Color != color))
            Transform(s => s.Color == color ? s : new Stroke(color, s.Points, s.Width, s.Kind, s.Stamp));
    }

    public bool ReplaceSelected(Stroke replacement)
    {
        if (Selection.Count != 1 || Document.Completed.Contains(replacement))
            return false;
        int index = Document.Completed.IndexOf(Selection.Single());
        if (index < 0)
            return false;
        Document.Commit(Document.Completed.SetItem(index, replacement));
        Selection = [replacement];
        return true;
    }

    public void ScaleSelection(double factor)
    {
        if (factor <= 0 || !double.IsFinite(factor) || factor == 1)
            return;
        TransformPoints(factor, 0);
    }

    public void RotateSelection(double degrees)
    {
        if (!double.IsFinite(degrees) || degrees % 360 == 0)
            return;
        // Positive rotation is clockwise in the canvas's downward Y axis.
        var (sin, cos) = double.SinCosPi(degrees / 180);
        TransformPoints(cos, sin);
    }

    private static InkPoint Center(IEnumerable<Stroke> strokes)
    {
        var box = SelectionBounds(strokes);
        return new((box.Left + box.Right) / 2, (box.Top + box.Bottom) / 2);
    }

    private void TransformPoints(double cos, double sin)
    {
        if (Selection.IsEmpty)
            return;
        var center = Center(Selection);
        InkPoint Map(InkPoint sample)
        {
            double x = sample.X - center.X, y = sample.Y - center.Y;
            return new(center.X + cos * x - sin * y, center.Y + sin * x + cos * y, sample.Pressure);
        }
        Transform(s => new(s.Color, s.Points.ConvertAll(Map), s.Width, s.Kind, s.Stamp));
    }

    public void Delete()
    {
        if (Selection.IsEmpty)
            return;
        Document.Commit(Document.Completed.RemoveAll(Selection.Contains));
        Deselect();
    }

    private void Transform(Func<Stroke, Stroke> map, bool duplicate = false)
    {
        if (Selection.IsEmpty)
            return;

        var next = Document.Completed.ToBuilder();
        var moved = ImmutableHashSet.CreateBuilder<Stroke>();
        for (int i = 0; i < Document.Completed.Count; i++)
        {
            var stroke = Document.Completed[i];
            if (!Selection.Contains(stroke))
                continue;
            var copy = map(stroke);
            moved.Add(copy);
            if (duplicate)
                next.Add(copy);
            else
                next[i] = copy;
        }
        Document.Commit(next.ToImmutable(), append: duplicate);
        Selection = moved.ToImmutable();
    }

    public void Clear() { Deselect(); Document.Clear(); }
    public void Undo() { Deselect(); Document.Undo(); }
    public void Redo() { Deselect(); Document.Redo(); }
}
