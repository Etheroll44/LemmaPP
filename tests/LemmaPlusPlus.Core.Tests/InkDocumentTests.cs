using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Tests;

public class InkDocumentTests
{
    private const uint Violet = 0xFFB398FF;

    [Fact]
    public void HoverAndStrayReleaseLeaveNoInk()
    {
        var pad = new InkDocument();
        pad.Move(new InkPoint(3, 5));
        pad.End();

        Assert.False(pad.IsDrawing);
        Assert.Empty(pad.Snapshot());
    }

    [Fact]
    public void TapMakesASingleDotEvenIfAMoveRepeatsThePoint()
    {
        var pad = new InkDocument();
        var point = new InkPoint(20, 10);
        pad.Begin(point, Violet);
        pad.Move(point);
        pad.End();

        var stroke = Assert.Single(pad.Snapshot());
        Assert.Equal(point, Assert.Single(stroke.Points));
        Assert.Null(point.Pressure);
        Assert.Equal(Violet, stroke.Color);
    }

    [Fact]
    public void AnOlderFrameIsUnaffectedByLaterInputAndClear()
    {
        var pad = new InkDocument();
        pad.Begin(new InkPoint(2, 1, 0), Violet);
        var firstFrame = pad.Snapshot();
        pad.Move(new InkPoint(2, 1, 1));
        pad.End();
        var lastFrame = pad.Snapshot();
        pad.Clear();

        Assert.Equal(0f, Assert.Single(Assert.Single(firstFrame).Points).Pressure);
        Assert.Equal(2, Assert.Single(lastFrame).Points.Count);
        Assert.Equal(1f, lastFrame[0].Points[^1].Pressure);
        Assert.Empty(pad.Snapshot());
    }

    [Fact]
    public void ConsecutiveStrokesKeepSeparateSamplesAndColors()
    {
        var pad = new InkDocument();
        pad.Begin(new InkPoint(5, 6), Violet);
        pad.End();
        pad.Begin(new InkPoint(30, 40), 0xFFFFFFFF);

        Assert.Equal(2, pad.Count);
        Assert.True(pad.IsDrawing);
        var frame = pad.Snapshot();
        Assert.Equal(Violet, frame[0].Color);
        Assert.Equal(0xFFFFFFFF, frame[1].Color);
        Assert.Equal(30, Assert.Single(frame[1].Points).X);
    }

    [Fact]
    public void ClearingDuringContactPreventsAStaleMoveFromResumingTheStroke()
    {
        var pad = new InkDocument();
        pad.Begin(new InkPoint(10, 10), Violet);
        pad.Clear();
        pad.Move(new InkPoint(100, 100));
        pad.End();

        Assert.Equal(0, pad.Count);
        Assert.False(pad.IsDrawing);
    }
}
