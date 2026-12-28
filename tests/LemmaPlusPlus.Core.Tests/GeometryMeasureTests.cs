using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Tests;

public class GeometryMeasureTests
{
    [Theory]
    [InlineData(0, 3, 0)]
    [InlineData(90, 0, -3)]
    [InlineData(180, -3, 0)]
    [InlineData(270, 0, 3)]
    public void PositiveAnglesTurnUpFromTheRight(double angle, double dx, double dy)
    {
        InkPoint start = new(123, -30);
        GeometryMeasure measure = new(3, angle);
        var end = measure.From(start);
        Assert.Equal(start.Offset(dx, dy), end);
        Assert.Equal(measure, GeometryMeasure.Between(start, end));
    }

    [Fact]
    public void LockAngleKeepsTheSnappedStartAndSkipsOnlyTheEndSnap()
    {
        var ed = new InkEditor();
        ed.Begin(DrawingTool.Segment, new(13, 9), new(0xffcc88aa, 3), Viewport.Origin, new(true, false));
        ed.Move(new(46, 1), constrainAngle: true);
        Assert.Null(ed.CaptureOverlay().Target);
        ed.Finish();
        var line = Assert.Single(ed.Document.Completed);
        Assert.Equal(new InkPoint(24, 0), line.Points[0]);
        Assert.Equal(0, line.Points[1].Y);
        Assert.Equal(Math.Sqrt(485), line.Radius, 8);
        var changed = new GeometryMeasure(7, -30).Resize(line);
        Assert.NotNull(changed);
        Assert.Equal(330, GeometryMeasure.Between(changed.Points[0], changed.Points[1]).Degrees, 8);
        Assert.Equal(line.Width, changed.Width);
        Assert.Equal(line.Color, changed.Color);
        Assert.Null(new GeometryMeasure(1e15, 0).Resize(line));
        Assert.Null(new GeometryMeasure(double.PositiveInfinity, 0).Resize(line));
        Assert.Null(new GeometryMeasure(0, 90).Resize(line));
    }
}
