using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Tests;

public class EditingToolsTests
{
    private static readonly PenStyle Pen = new(0xFF9966CC, 3.5f);
    private static readonly Viewport View = Viewport.Origin;

    [Fact]
    public void CopiedPressureStrokeKeepsItsPaintedBoundsCentered()
    {
        var editor = new InkEditor();
        editor.Begin(DrawingTool.Pen, new(0, 0, 0), Pen, View);
        editor.Move(new(100, 0, 1));
        editor.Finish();
        editor.SelectAll();
        var before = Assert.Single(editor.Selection).Bounds;
        editor.Paste(editor.CopySelection(), new(100, 50));
        var after = Assert.Single(editor.Selection).Bounds;
        Assert.Equal(before.Right - before.Left, after.Right - after.Left, 5);
        Assert.Equal(100, (after.Right + after.Left) / 2, 5);
        Assert.Equal(50, (after.Top + after.Bottom) / 2, 5);
    }

    [Fact]
    public void CutAndPasteKeepPaintOrderAndIndependentSelectedCopies()
    {
        var editor = new InkEditor();
        var first = new Stroke(Pen.Color, [new(10, 0), new(30, 0)]);
        var second = new Stroke(0xFF112233, [new(10, 10), new(30, 10)]);
        editor.Document.Load([first, second]);
        editor.SelectAll();
        var copy = editor.CopySelection();
        editor.Delete();
        editor.Paste(copy, new(100, 50));
        var pasted = editor.Document.Completed;
        Assert.Equal(new InkPoint(90, 45), pasted[0].Points[0]);
        Assert.Equal(new InkPoint(110, 55), pasted[1].Points[1]);
        Assert.Equal(first.Color, pasted[0].Color);
        Assert.Equal(second.Color, pasted[1].Color);
        Assert.NotSame(first, pasted[0]);
        Assert.True(editor.Selection.SetEquals(pasted));
        editor.RecolorSelection(Pen.Color);
        Assert.All(editor.Document.Completed, s => Assert.Equal(Pen.Color, s.Color));
        Assert.Same(second, copy[1]);
        editor.Undo();
        Assert.Same(pasted, editor.Document.Completed);
        editor.Undo();
        Assert.Empty(editor.Document.Completed);
        editor.Undo();
        Assert.Same(first, editor.Document.Completed[0]);
        Assert.Same(second, editor.Document.Completed[1]);
    }

    [Fact]
    public void ScaleAndRotateAboutSharedCenterPreservePressureWidthAndStamp()
    {
        var editor = new InkEditor();
        var stamp = new StampData(2, "Hello", null);
        var label = new Stroke(Pen.Color, [new(100, 100), new(150, 100)], 1, StrokeKind.Stamp, stamp);
        var line = new Stroke(Pen.Color, [new(100, 90, 0.4f), new(110, 90, 0.9f)]);
        editor.Document.Load([label, line]);
        editor.SelectAll();
        editor.ScaleSelection(2);
        var enlarged = editor.Document.Completed;
        Assert.Equal(new InkPoint(120, 80, 0.9f), enlarged[1].Points[1]);
        editor.RotateSelection(90);
        var rotated = editor.Document.Completed;
        Assert.Equal(new InkPoint(100, 200), rotated[0].Points[1]);
        Assert.Equal(new InkPoint(120, 100, 0.4f), rotated[1].Points[0]);
        Assert.Equal(line.Width, rotated[1].Width);
        Assert.Same(stamp, rotated[0].Stamp);
        Assert.True(editor.Selection.SetEquals(rotated));
        editor.Undo();
        Assert.Same(enlarged, editor.Document.Completed);
        editor.Undo();
        Assert.Same(label, editor.Document.Completed[0]);
    }

    [Fact]
    public void StampUsesItsWholeRectangleAndKeepsPositionInPaintOrderOnReplacement()
    {
        var editor = new InkEditor();
        var label = new Stroke(Pen.Color, [new(50, 50), new(80, 50)], 1, StrokeKind.Stamp, new(2, "A", null));
        var replacement = new Stroke(Pen.Color, label.Points, 1, label.Kind, new(2, "B", null));
        var dot = new Stroke(Pen.Color, [new(200, 200)]);
        editor.Document.Load([label, dot]);
        Assert.False(editor.ReplaceSelected(replacement));
        editor.SelectAll();
        Assert.False(editor.ReplaceSelected(replacement));
        editor.Deselect();
        Assert.Null(new SnapOptions(false, true).FindTarget(new(50, 50), View, editor.Document.Completed));

        editor.Begin(DrawingTool.Select, new(0, 0), Pen, View);
        editor.Move(new(100, 0));
        editor.Move(new(100, 60));
        editor.Move(new(0, 60));
        editor.Finish();
        Assert.Empty(editor.Selection); // right midpoint enclosed, bottom corners outside
        editor.Begin(DrawingTool.Select, new(22, 38), Pen, View);
        editor.Finish();
        Assert.Same(label, Assert.Single(editor.Selection));
        Assert.True(editor.ReplaceSelected(replacement));
        Assert.Same(replacement, Assert.Single(editor.Selection));
        Assert.Same(replacement, editor.Document.Completed[0]);
        Assert.Same(dot, editor.Document.Completed[1]);
        editor.Undo();
        Assert.Same(label, editor.Document.Completed[0]);
        editor.Begin(DrawingTool.Eraser, new(22, 38), Pen, View, partialErase: true);
        editor.Finish();
        Assert.Same(dot, Assert.Single(editor.Document.Completed));
    }

    [Fact]
    public void PartialSweepSplitsSparseInkAndMarkerButKeepsGeometryAtomic()
    {
        var editor = new InkEditor();
        var ink = new Stroke(Pen.Color, [new(0, 0, 0.2f), new(100, 0, 0.8f)]);
        var marker = new Stroke(0x669966CC, [new(0, 30), new(100, 30)], 12, StrokeKind.Highlighter);
        var segment = Pen.Shape(DrawingTool.Segment, new(0, 60), new(100, 60));
        editor.Document.Load([ink, marker, segment]);
        var before = editor.Document.Completed;
        editor.Begin(DrawingTool.Eraser, new(50, -20), Pen, View, partialErase: true);
        editor.Move(new(50, 90));
        var preview = editor.CaptureFrame().Completed;
        Assert.Same(before, editor.Document.Completed);
        Assert.Equal(4, preview.Count);
        Assert.Equal(40.5, preview[0].Points[^1].X, 5);
        Assert.Equal(59.5, preview[1].Points[0].X, 5);
        Assert.Equal(0.443f, preview[0].Points[^1].Pressure!.Value, 5);
        Assert.Equal(0.557f, preview[1].Points[0].Pressure!.Value, 5);
        Assert.Equal(37, preview[2].Points[^1].X);
        Assert.Equal(63, preview[3].Points[0].X);
        Assert.All(preview.Skip(2), item =>
        {
            Assert.Equal(StrokeKind.Highlighter, item.Kind);
            Assert.Equal(marker.Color, item.Color);
            Assert.Equal(marker.Width, item.Width);
        });
        editor.Move(new(20, 90));
        editor.Move(new(20, -20));
        editor.Finish();
        Assert.Equal(6, editor.Document.Count);
        editor.Undo();
        Assert.Same(before, editor.Document.Completed);
        Assert.False(editor.Document.CanUndo);
        editor.Redo();
        Assert.Equal(6, editor.Document.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EraserDiameterControlsBothModesInScreenPixels(bool partial)
    {
        var editor = new InkEditor();
        var ink = new Stroke(Pen.Color, [new(0, 0), new(100, 0)], 1);
        editor.Document.Load([ink]);
        var view = View.ZoomAt(0, 0, 2);
        editor.Begin(DrawingTool.Eraser, new(50, 8), Pen, view, partialErase: partial, eraserDiameter: 20);
        editor.Finish();
        Assert.Same(ink, Assert.Single(editor.Document.Completed));
        editor.Begin(DrawingTool.Eraser, new(50, 8), Pen, view, partialErase: partial, eraserDiameter: 40);
        editor.Finish();
        Assert.Equal(partial ? 2 : 0, editor.Document.Completed.Count);
    }

    [Fact]
    public void PartialEraseScalesWithZoomAndCancelledOrMissedGestureLeavesNoHistory()
    {
        var editor = new InkEditor();
        var ink = new Stroke(Pen.Color, [new(0, 0), new(25, 0), new(50, 0), new(75, 0), new(100, 0)], 3);
        editor.Document.Load([ink]);
        var view = View.ZoomAt(0, 0, 2);
        editor.Begin(DrawingTool.Eraser, new(50, 0), Pen, view, partialErase: true);
        var preview = editor.CaptureFrame().Completed;
        Assert.Equal(45, preview[0].Points[^1].X, 6);
        Assert.Equal(55, preview[1].Points[0].X, 6);
        editor.Finish(cancelPreview: true);
        Assert.Same(ink, Assert.Single(editor.CaptureFrame().Completed));
        editor.Begin(DrawingTool.Eraser, new(50, 10), Pen, view, partialErase: true);
        editor.Finish();
        Assert.False(editor.Document.CanUndo);

        editor.Begin(DrawingTool.Eraser, new(10, 0), Pen, view, partialErase: true);
        editor.Move(new(80, 0));
        editor.Finish();
        Assert.Equal(5, editor.Document.Completed[0].Points[^1].X, 6);
        Assert.Equal(85, editor.Document.Completed[1].Points[0].X, 6);
    }

    [Fact]
    public void HeldPenBecomesAdjustableSegmentWithOneUndoStep()
    {
        var editor = new InkEditor();
        editor.Begin(DrawingTool.Pen, new(20, 40, 0.4f), Pen, View);
        editor.Move(new(60, 42, 0.8f));
        editor.Move(new(100, 40, 0.6f));
        var raw = editor.CaptureFrame();
        Assert.True(editor.TryStraighten());
        Assert.Null(editor.CaptureFrame().Active);
        Assert.Equal(StrokeKind.Segment, editor.CaptureOverlay().Shape!.Kind);
        editor.Move(new(120, 75, 0.3f));
        editor.Finish();
        Assert.NotSame(raw.Series, editor.CaptureFrame().Series);
        var line = Assert.Single(editor.Document.Completed);
        Assert.Equal(StrokeKind.Segment, line.Kind);
        Assert.Equal(new InkPoint(20, 40), line.Points[0]);
        Assert.Equal(new InkPoint(120, 75), line.Points[1]);
        editor.Undo();
        Assert.Empty(editor.Document.Completed);
    }

    [Fact]
    public void ShortPenMarksCurvesAndMarkersStayFreehand()
    {
        var editor = new InkEditor();
        editor.Begin(DrawingTool.Pen, new(0, 0), Pen, View);
        editor.Move(new(15, 0));
        Assert.False(editor.TryStraighten());
        editor.Move(new(50, 40));
        editor.Move(new(100, 0));
        Assert.False(editor.TryStraighten());
        editor.Finish();
        Assert.Equal(4, editor.Document.Completed[0].Points.Count);

        editor.Begin(DrawingTool.Highlighter, new(0, 0), Pen, View);
        editor.Move(new(100, 0));
        Assert.False(editor.TryStraighten());
        editor.Finish();
        Assert.Equal(StrokeKind.Highlighter, editor.Document.Completed[1].Kind);
    }
}
