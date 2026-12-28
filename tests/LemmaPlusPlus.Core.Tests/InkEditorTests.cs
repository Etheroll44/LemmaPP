using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Tests;

public class InkEditorTests
{
    private static readonly PenStyle Pen = new(0xFF9966CC, 3);

    [Fact]
    public void SmoothingPreservesTheTipAndMarkerDoesNotBecomeASnapTarget()
    {
        var editor = new InkEditor();
        editor.Begin(DrawingTool.Pen, new(10, 10), new(0xFF112233, 3, 0.5), Viewport.Origin);
        editor.Move(new(20, 20, 0.3f));
        editor.Move(new(50, 50, 0.7f));
        editor.Finish();
        var ink = Assert.Single(editor.Document.Completed);
        Assert.Equal(new InkPoint(15, 15, 0.3f), ink.Points[1]);
        Assert.Equal(new InkPoint(50, 50, 0.7f), ink.Points[^1]);
        Draw(editor, DrawingTool.Highlighter, new(77, 60, 1), new(100, 120, 0));
        var marker = editor.Document.Completed[1];
        Assert.Equal(12, marker.Width);
        Assert.All(marker.Points, p => Assert.Null(p.Pressure));
        Assert.Equal(StrokeKind.Highlighter, marker.Kind);
        Assert.Null(new SnapOptions(false, true).FindTarget(new(77, 60), Viewport.Origin, editor.Document.Completed));
    }

    private static void Draw(InkEditor editor, DrawingTool tool, InkPoint a, InkPoint b,
        SnapOptions snap = default)
    {
        editor.Begin(tool, a, Pen, Viewport.Origin, snap);
        editor.Move(b);
        editor.Finish();
    }

    [Fact]
    public void OneFastEraserSweepIsOneUndoStep()
    {
        var editor = new InkEditor();
        Draw(editor, DrawingTool.Pen, new(20, 0), new(20, 100));
        Draw(editor, DrawingTool.Segment, new(80, 0), new(80, 100));
        Draw(editor, DrawingTool.Circle, new(120, 50), new(140, 50));
        var original = editor.Document.Completed;
        Draw(editor, DrawingTool.Eraser, new(0, 50), new(160, 50));
        Assert.Empty(editor.Document.Completed);
        editor.Undo();
        Assert.Same(original, editor.Document.Completed);
        editor.Redo();
        Assert.Empty(editor.Document.Completed);
        editor.Undo();
        editor.Clear();
        Assert.False(editor.Document.CanRedo);
        editor.Undo();
        Assert.Equal(3, editor.Document.Count);
    }

    [Fact]
    public void GeometrySnapsToEndpointsBeforeGridAndHandwritingStaysFree()
    {
        var editor = new InkEditor();
        Draw(editor, DrawingTool.Segment, new(5, 6), new(42, 51));
        var snap = new SnapOptions(true, true, 24);
        Draw(editor, DrawingTool.Circle, new(45, 50, 0.9f), new(75, 96), snap);
        var circle = editor.Document.Completed[1];
        Assert.Equal(new InkPoint(42, 51), circle.Points[0]);
        Assert.Equal(new InkPoint(72, 96), circle.Points[1]);
        Assert.Equal(42 - circle.Radius - 1.5, circle.Bounds.Left, 5);
        Draw(editor, DrawingTool.Pen, new(5, 3, 0.4f), new(45, 50, 1), snap);
        Assert.Equal(new InkPoint(45, 50, 1), editor.Document.Completed[2].Points[1]);
        Draw(editor, DrawingTool.Point, new(-73, 90), new(-73, 90), snap);
        Assert.Equal(new InkPoint(-72, 96), Assert.Single(editor.Document.Completed[3].Points));
    }

    [Fact]
    public void LassoMovesAndDuplicatesOnlyEnclosedStrokes()
    {
        var editor = new InkEditor();
        Draw(editor, DrawingTool.Pen, new(21, 21), new(42, 51));
        Draw(editor, DrawingTool.Point, new(60, 30), new(60, 30));
        Draw(editor, DrawingTool.Segment, new(100, 50), new(110, 75));
        editor.Begin(DrawingTool.Select, new(0, 0), Pen, Viewport.Origin);
        editor.Move(new(80, 0));
        editor.Move(new(80, 80));
        editor.Move(new(0, 80));
        editor.Finish();
        Assert.Equal(2, editor.Selection.Count);

        Draw(editor, DrawingTool.Select, new(26, 30), new(66, 30));
        Assert.Equal(61, editor.Document.Completed[0].Points[0].X);
        Assert.Equal(100, editor.Document.Completed[1].Points[0].X);
        Assert.Equal(100, editor.Document.Completed[2].Points[0].X);
        editor.Duplicate(20);
        Assert.Equal(5, editor.Document.Count);
        Assert.Equal(2, editor.Selection.Count);
        editor.Delete();
        Assert.Equal(3, editor.Document.Count);
        editor.Undo();
        Assert.Equal(5, editor.Document.Count);
        editor.Undo();
        editor.Undo();
        Assert.Equal(21, editor.Document.Completed[0].Points[0].X);
    }

    [Fact]
    public void CircleIsHollowAndCancelledPreviewsDoNotEditTheDrawing()
    {
        var editor = new InkEditor();
        Draw(editor, DrawingTool.Circle, new(100, 80), new(140, 80));
        Draw(editor, DrawingTool.Eraser, new(100, 80), new(98, 80));
        Assert.Single(editor.Document.Completed);

        editor.Begin(DrawingTool.Eraser, new(140, 80), Pen, Viewport.Origin);
        Assert.Single(editor.CaptureOverlay().Hidden);
        editor.Finish(cancelPreview: true);
        Assert.Empty(editor.CaptureOverlay().Hidden);
        editor.Begin(DrawingTool.Segment, new(20, 20), Pen, Viewport.Origin);
        editor.Move(new(80, 80));
        Assert.NotNull(editor.CaptureOverlay().Shape);
        editor.Finish(cancelPreview: true);
        Assert.Single(editor.Document.Completed);
        editor.Undo();
        Assert.Empty(editor.Document.Completed);
    }
}
