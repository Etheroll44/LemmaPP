using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering.Tests;

public class EraserLayerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReleasingAfterAMissedSampleCannotLeaveThePreviousImageBehind(bool partial)
    {
        var editor = new InkEditor();
        editor.Document.Load([
            new Stroke(0xffcc88aa, [new(10, 4), new(10, 60)]),
            new Stroke(0xffaabbcc, [new(40, 4), new(40, 60)])
        ]);
        using var bitmap = new SKBitmap(64, 64);
        using var canvas = new SKCanvas(bitmap);
        using var layer = new InkLayer();
        var paper = new Paper(true, false, false);
        editor.Begin(DrawingTool.Eraser, new(10, 25), new(0xff000000, 3), Viewport.Origin,
            partialErase: partial);
        layer.Draw(canvas, 64, 64, paper, Viewport.Origin, editor.CaptureFrame(), editor.CaptureOverlay().Hidden);
        Assert.NotEqual(bitmap.GetPixel(10, 25), bitmap.GetPixel(40, 25));
        editor.Move(new(40, 25));
        editor.Finish();
        layer.Draw(canvas, 64, 64, paper, Viewport.Origin, editor.CaptureFrame());
        Assert.Equal(bitmap.GetPixel(0, 0), bitmap.GetPixel(40, 25));
        editor.Undo();
        layer.Draw(canvas, 64, 64, paper, Viewport.Origin, editor.CaptureFrame());
        Assert.NotEqual(bitmap.GetPixel(0, 0), bitmap.GetPixel(40, 25));
    }

    [Fact]
    public void DifferentDrawingWithSameSurvivorCountCannotReusePreview()
    {
        var editor = new InkEditor();
        editor.Document.Load([
            new Stroke(0xffcc88aa, [new(10, 25)]),
            new Stroke(0xffaabbcc, [new(40, 25)])
        ]);
        using var bitmap = new SKBitmap(64, 64);
        using var canvas = new SKCanvas(bitmap);
        using var layer = new InkLayer();
        var paper = new Paper(true, false, false);
        editor.Begin(DrawingTool.Eraser, new(10, 25), new(0xff000000, 3), Viewport.Origin);
        layer.Draw(canvas, 64, 64, paper, Viewport.Origin, editor.CaptureFrame(), editor.CaptureOverlay().Hidden);
        editor.Finish();
        editor.Document.Load([new Stroke(0xffccbb88, [new(20, 25)])]);
        layer.Draw(canvas, 64, 64, paper, Viewport.Origin, editor.CaptureFrame());
        Assert.Equal(bitmap.GetPixel(0, 0), bitmap.GetPixel(40, 25));
        Assert.NotEqual(bitmap.GetPixel(0, 0), bitmap.GetPixel(20, 25));
    }

    [Theory]
    [InlineData(true, 1f)]
    [InlineData(true, 1.25f)]
    [InlineData(false, 1.5f)]
    [InlineData(false, 2f)]
    public void ErasedRegionsMatchFullReplayAcrossSkippedFramesAndCancellation(bool partial, float scale)
    {
        var editor = new InkEditor();
        var doc = editor.Document;
        for (int i = 0; i < 80; i++)
        {
            double x = i * 4.5;
            doc.Add(new Stroke(0xff7099ff, [new(x, 32, 0), new(x, 74, 1)], 3));
        }
        doc.Add(new Stroke(0xfffdbb00, [new(0, 76), new(300, 76)], 7, StrokeKind.Highlighter));
        doc.Add(new Stroke(0xff83cbab, [new(45, 80), new(50, 80)], 3, StrokeKind.Circle));
        var paper = new Paper(true, false, true);
        var view = new Viewport(1.13, -2.45, 5.5);
        using var bitmap = new SKBitmap(360, 240);
        using var canvas = new SKCanvas(bitmap);
        using var layer = new InkLayer();
        canvas.Clear();
        canvas.Scale(scale);
        void Compare()
        {
            var frame = editor.CaptureFrame();
            var excluded = editor.CaptureOverlay().Hidden;
            var hidden = excluded.IsEmpty ? null : excluded;
            layer.Draw(canvas, 180, 120, paper, view, frame, hidden);
            using var expected = new SKBitmap(360, 240);
            using var replay = new SKCanvas(expected);
            replay.Clear();
            replay.Scale(scale);
            using var fresh = new InkLayer();
            fresh.Draw(replay, 180, 120, paper, view, frame, hidden);
            Assert.True(expected.GetPixelSpan().SequenceEqual(bitmap.GetPixelSpan()));
        }
        Compare();
        foreach (bool cancel in new[] { true, false })
        {
            editor.Begin(DrawingTool.Eraser, new(-5, 48), new(0xff999999, 3), view, partialErase: partial);
            for (int i = 0; i < 60; i++)
            {
                editor.Move(new(i * 5, 48));
                if (i is 3 or 5 or 10 or 32 or 36 or 59)
                    Compare();
            }
            editor.Finish(cancel);
            Compare();
        }
        doc.Undo();
        Compare();
    }
}
