using System.Collections.Immutable;

namespace LemmaPlusPlus.Core.Ink;

/// <summary>Short-lived groups in paint order. Skip whole regions between consecutive eraser samples.</summary>
internal sealed class EraserIndex
{
    private const int GroupSize = 32;
    private readonly List<Group> _groups;

    public EraserIndex(ImmutableList<Stroke> strokes)
    {
        _groups = new((strokes.Count + GroupSize - 1) / GroupSize);
        Group? group = null;
        foreach (var stroke in strokes)
        {
            if (group is null || group.Strokes.Count == GroupSize)
            {
                group = new Group(stroke.Bounds);
                _groups.Add(group);
            }
            group.Strokes.Add(stroke);
            group.Bounds = group.Bounds.Union(stroke.Bounds);
        }
    }

    public sealed class Group(InkBounds bounds)
    {
        public InkBounds Bounds = bounds;
        public List<Stroke> Strokes { get; } = new(GroupSize);

        public void Replace(int local, List<Stroke> pieces)
        {
            Strokes.RemoveAt(local);
            Strokes.InsertRange(local, pieces);
            foreach (var piece in pieces)
                Bounds = Bounds.Union(piece.Bounds);
        }
    }

    // Visit hits back to front so splitting or removing the current stroke never
    // invalidates a pending index. Newly cut ends participate on the next sample.
    public IEnumerable<(Stroke Stroke, int Index, Group Group, int Local)> Candidates(
        int count, InkPoint a, InkPoint b, double radius)
    {
        var sweep = InkBounds.At(a).Union(InkBounds.At(b)).Expand(radius);
        for (int g = _groups.Count - 1; g >= 0; g--)
        {
            var group = _groups[g];
            count -= group.Strokes.Count;
            if (!group.Bounds.Intersects(sweep))
                continue;
            for (int i = group.Strokes.Count - 1; i >= 0; i--)
            {
                var stroke = group.Strokes[i];
                if (stroke.Bounds.Intersects(sweep))
                    yield return (stroke, count + i, group, i);
            }
        }
    }
}
