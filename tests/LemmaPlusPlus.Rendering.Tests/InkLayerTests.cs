using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering.Tests;

public class InkLayerTests
{
    private const uint Violet = 0xFFB398FF;
    private static readonly Paper Dark = new(false, true, false);

    [Fact]
    public void HighlighterDoesNotDarkenAtSampleJointsOrOnRelease()
    {
        using var bitmap = new SKBitmap(128, 80);
        using var canvas = new SKCanvas(bitmap);
        using var layer = new InkLayer();
        var pad = new InkDocument();
        pad.Begin(new(12, 40), Violet, 4, highlighter: true);
        pad.Move(new(60, 40));
        layer.Draw(canvas, 128, 80, Dark, Viewport.Origin, pad.Capture());
        var first = bitmap.GetPixel(24, 40);
        Assert.NotEqual(new SKColor(Violet), first);
        Assert.NotEqual(bitmap.GetPixel(24, 20), first);
        pad.Move(new(115, 40));
        pad.Move(new(20, 40));
        layer.Draw(canvas, 128, 80, Dark, Viewport.Origin, pad.Capture());
        Assert.Equal(first, bitmap.GetPixel(60, 40));
        pad.End();
        layer.Draw(canvas, 128, 80, Dark, Viewport.Origin, pad.Capture());
        Assert.Equal(first, bitmap.GetPixel(60, 40));
        pad.Undo();
        layer.Draw(canvas, 128, 80, Dark, Viewport.Origin, pad.Capture());
        Assert.Equal(bitmap.GetPixel(24, 20), bitmap.GetPixel(60, 40));
    }

    [Theory]
    [InlineData(1f, 19, -21)]
    [InlineData(2f, -23.5, 14.5)]
    [InlineData(1.25f, 16, -24)]
    [InlineData(1f, 13.25, 16.75)]
    public void ScrollingMatchesDirectDrawingIncludingNewlyVisibleEdges(float scale, double dx, double dy)
    {
        var pad = new InkDocument();
        for (int i = -40; i < 160; i += 13)
        {
            pad.Begin(new(i, -30), Violet, 4);
            pad.Move(new(i, 150));
            pad.End();
        }
        using var layer = new InkLayer();
        using var bitmap = new SKBitmap(320, 320);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear();
        canvas.Scale(scale);
        var paper = new Paper(true, false, true);
        var view = Viewport.Origin.Pan(dx, dy);
        layer.Draw(canvas, 128, 128, paper, Viewport.Origin, pad.Capture());
        layer.Draw(canvas, 128, 128, paper, view, pad.Capture());
        using var other = new InkLayer();
        using var expected = new SKBitmap(320, 320);
        using var replay = new SKCanvas(expected);
        replay.Clear();
        replay.Scale(scale);
        other.Draw(replay, 128, 128, paper, view, pad.Capture());
        Assert.True(expected.GetPixelSpan().SequenceEqual(bitmap.GetPixelSpan()));
    }

    [Fact]
    public void IncrementalFramesMatchReplayingTheWholeDrawingEvenWhenFramesAreSkipped()
    {
        using var bitmap = new SKBitmap(128, 96);
        using var canvas = new SKCanvas(bitmap);
        using var layer = new InkLayer();
        var pad = new InkDocument();
        pad.Begin(new(3, 5, 0), Violet);
        pad.Move(new(20, 32, 1));
        var early = pad.Capture();
        layer.Draw(canvas, 128, 96, Dark, Viewport.Origin, early);
        pad.Move(new(50, 20, 0.4f));
        pad.End();
        pad.Begin(new(80, 56), 0xFFEDC991, 8);
        pad.End();
        pad.Begin(new(40, 64), Violet);
        pad.Move(new(40, 88));
        layer.Draw(canvas, 128, 96, Dark, Viewport.Origin, pad.Capture());

        using var expected = new SKBitmap(128, 96);
        using var replay = new SKCanvas(expected);
        Dark.Draw(replay, 128, 96, Viewport.Origin);
        InkRenderer.Draw(replay, pad.Snapshot());
        Assert.True(expected.GetPixelSpan().SequenceEqual(bitmap.GetPixelSpan()));

        layer.Draw(canvas, 128, 96, Dark, Viewport.Origin, early);
        Assert.NotEqual(new SKColor(Violet), bitmap.GetPixel(40, 80));
        Assert.Equal(new SKColor(Violet), bitmap.GetPixel(20, 32));
    }

    [Fact]
    public void LayerRefreshesOnPanZoomScaleClearAndDocumentSwitch()
    {
        using var bitmap = new SKBitmap(200, 200);
        using var canvas = new SKCanvas(bitmap);
        using var layer = new InkLayer();
        var pad = new InkDocument();
        pad.Begin(new(-10, -20), Violet, 6);
        pad.End();
        var view = new Viewport(2, 60, 80);
        layer.Draw(canvas, 100, 100, Dark, Viewport.Origin, pad.Capture());
        layer.Draw(canvas, 100, 100, Dark, view, pad.Capture());
        Assert.Equal(new SKColor(Violet), bitmap.GetPixel(40, 40));

        canvas.Scale(2);
        layer.Draw(canvas, 100, 100, Dark, view, pad.Capture());
        Assert.Equal(new SKColor(Violet), bitmap.GetPixel(80, 80));
        var other = new InkDocument();
        other.Begin(new(4, 4), 0xFF00AA00);
        other.End();
        layer.Draw(canvas, 100, 100, Dark, view, other.Capture());
        Assert.NotEqual(new SKColor(Violet), bitmap.GetPixel(80, 80));
        Assert.Equal(new SKColor(0xFF00AA00), bitmap.GetPixel(136, 176));
        other.Clear();
        layer.Draw(canvas, 100, 100, Dark, view, other.Capture());
        Assert.NotEqual(new SKColor(0xFF00AA00), bitmap.GetPixel(136, 176));
    }
}
