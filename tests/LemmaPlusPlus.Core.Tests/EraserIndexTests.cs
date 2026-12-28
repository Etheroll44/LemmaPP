using System.Collections.Immutable;
using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Tests;

public class EraserIndexTests
{
    private static readonly PenStyle Pen = new(0xff8899aa, 3);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MultipleCutsAcrossGroupsKeepPaintOrderAndUndoAsOneGesture(bool partial)
    {
        var items = Enumerable.Range(0, 257).Select(i =>
        {
            double y = (i * 73 % 257) * 3 - 350;
            return new Stroke((uint)(0xff000000 + i), [new(-40, y, 0), new(40, y, 1)], 3,
                i % 13 == 0 ? StrokeKind.Segment : StrokeKind.Ink);
        }).ToArray();
        items[96] = items[31];
        items[220] = new(0xff224466, [new(150, 100)]);
        var editor = new InkEditor();
        var original = items.ToImmutableList();
        editor.Document.Load(original);
        void Cut(InkEditor target)
        {
            target.Begin(DrawingTool.Eraser, new(-20, -360), Pen, Viewport.Origin, partialErase: partial);
            target.Move(new(-20, 455));
            target.Move(new(18, 455));
            target.Move(new(18, -360));
            target.Move(new(-45, -360));
            target.Move(new(-36, -120));
        }
        Cut(editor);
        editor.Finish(cancelPreview: true);
        Assert.Same(original, editor.Document.Completed);
        Assert.False(editor.Document.CanUndo);
        Cut(editor);
        editor.Finish();
        var result = editor.Document.Completed;
        var expected = items.SelectMany(stroke =>
        {
            var isolated = new InkEditor();
            isolated.Document.Load([stroke]);
            Cut(isolated);
            isolated.Finish();
            return isolated.Document.Completed;
        }).ToArray();
        Assert.Equal(expected.Length, result.Count);
        for (int i = 0; i < result.Count; i++)
        {
            Assert.Equal(expected[i].Color, result[i].Color);
            Assert.Equal(expected[i].Kind, result[i].Kind);
            Assert.True(expected[i].Points.SequenceEqual(result[i].Points));
        }
        Assert.Contains(items[220], result);
        editor.Document.Undo();
        Assert.Same(original, editor.Document.Completed);
        editor.Document.Redo();
        Assert.Same(result, editor.Document.Completed);
    }
}
