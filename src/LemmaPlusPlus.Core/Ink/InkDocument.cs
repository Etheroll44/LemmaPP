using System.Collections.Immutable;

namespace LemmaPlusPlus.Core.Ink;

/// <summary>Frames in the same series only append samples and strokes.</summary>
public readonly record struct InkFrame(object Series, ImmutableList<Stroke> Completed, Stroke? Active)
{
    // Consecutive partial cuts can arrive faster than the display refreshes.
    // Keep only small damage records, never the older drawings themselves.
    public ImmutableList<InkDamage> Changes { get; init; } = [];

    internal InkFrame AfterCut(ImmutableList<Stroke> next, InkBounds bounds) =>
        new(new object(), next, null)
        {
            Changes = (Changes.Count < 16 ? Changes : Changes.RemoveAt(0))
                .Add(new(Series, Completed.Count, bounds))
        };
}

public readonly record struct InkDamage(object PreviousSeries, int PreviousCount, InkBounds Bounds);

public sealed class InkDocument
{
    private const int HistoryLimit = 128;
    private readonly List<ImmutableList<Stroke>> _undo = [];
    private readonly Stack<ImmutableList<Stroke>> _redo = [];
    private Stroke? _active;
    private ImmutableList<Stroke> _completed = [];
    private object _series = new();

    public int Count => _completed.Count + (IsDrawing ? 1 : 0);
    public bool IsDrawing => _active is not null;
    public ImmutableList<Stroke> Completed => _completed;
    public bool CanUndo => _undo.Count != 0;
    public bool CanRedo => _redo.Count != 0;

    public void Load(ImmutableList<Stroke> strokes)
    {
        _active = null;
        _completed = strokes;
        _series = new object();
        _undo.Clear();
        _redo.Clear();
    }

    public void Begin(InkPoint point, uint color, float width = 3.5f, bool highlighter = false)
    {
        End();
        _active = highlighter
            ? new Stroke(color, [point], width * 4, StrokeKind.Highlighter)
            : new Stroke(color, [point], width);
    }

    public void Move(InkPoint point)
    {
        if (_active is { } stroke && stroke.Points[^1] != point)
            _active = stroke.Append(point);
    }

    public void End() => End(null);

    internal void End(Stroke? replacement)
    {
        if (_active is null)
            return;

        // A straightened line must replace any cached samples from the pen gesture.
        if (replacement is not null)
            _series = new object();
        Add(replacement ?? _active);
        _active = null;
    }

    public void Add(Stroke stroke) => Commit(_completed.Add(stroke), append: true);

    public void Clear()
    {
        _active = null;
        _series = new object();
        if (!_completed.IsEmpty)
            Commit([]);
    }

    public void Undo()
    {
        End();
        if (!CanUndo)
            return;
        _redo.Push(_completed);
        _completed = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _series = new object();
    }

    public void Redo()
    {
        End();
        if (!_redo.TryPop(out var next))
            return;
        _undo.Add(_completed);
        _completed = next;
        _series = new object();
    }

    internal void Commit(ImmutableList<Stroke> next, bool append = false)
    {
        if (next == _completed)
            return;
        if (_undo.Count == HistoryLimit)
            _undo.RemoveAt(0);
        _undo.Add(_completed);
        _redo.Clear();
        _completed = next;
        if (!append)
            _series = new object();
    }

    // Both the point tree and the stroke tree share unchanged branches across frames.
    public InkFrame Capture() => new(_series, _completed, _active);

    public ImmutableList<Stroke> Snapshot() =>
        _active is null ? _completed : _completed.Add(_active);
}
