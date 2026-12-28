using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Tests;

public class ConstructionGuideTests
{
    private static readonly PenStyle Pen = new(0xff998877, 2);
    private static Stroke Point(double x, double y) => Pen.Shape(DrawingTool.Point, default, new(x, y));
    private static Stroke Segment(double x, double y, double u, double v) =>
        Pen.Shape(DrawingTool.Segment, new(x, y), new(u, v));

    private static Stroke Build(ConstructionKind kind, params Stroke[] strokes) =>
        ConstructionGuide.For(strokes).Choices.Single(c => c.Kind == kind).Draw(Pen);

    [Fact]
    public void PerpendicularBisectorUsesTheMidpointAndRotatedDirection()
    {
        var line = Segment(-1, 1, 5, 9);
        var middle = Build(ConstructionKind.Midpoint, line);
        Assert.Equal(new InkPoint(2, 5), middle.Points[0]);
        var bisector = Build(ConstructionKind.PerpendicularBisector, line);
        Assert.Equal(new InkPoint(-2, 8), bisector.Points[0]);
        Assert.Equal(new InkPoint(6, 2), bisector.Points[1]);
        Assert.Equal(10, bisector.Radius);
    }

    [Fact]
    public void AltitudeCanFallOnTheExtensionOfTheOppositeSide()
    {
        var line = Segment(10, 10, 14, 14);
        var point = Point(20, 12);
        var altitude = Build(ConstructionKind.Perpendicular, line, point);
        Assert.Equal(new InkPoint(16, 16), altitude.Points[1]);
        var parallel = Build(ConstructionKind.Parallel, point, line);
        Assert.Equal(point.Points[0], Build(ConstructionKind.Midpoint, parallel).Points[0]);
        Assert.Empty(ConstructionGuide.For([line, Point(13, 13)]).Choices);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void BisectFromSharedVertexRegardlessOfArmDirection(bool reverseA, bool reverseB)
    {
        var a = reverseA ? Segment(3, 0, 0, 0) : Segment(0, 0, 3, 0);
        var b = reverseB ? Segment(0, 4, 0, 0) : Segment(0, 0, 0, 4);
        Assert.Equal(90, ConstructionGuide.For([a, b]).Angle);
        var bisector = Build(ConstructionKind.AngleBisector, b, a);
        Assert.Equal(new InkPoint(0, 0), bisector.Points[0]);
        Assert.Equal(12d / 7, bisector.Points[1].X, 10);
        Assert.Equal(12d / 7, bisector.Points[1].Y, 10);
    }

    [Fact]
    public void SegmentIntersectionRejectsExtensionsAndParallelLines()
    {
        var a = Segment(0, 0, 8, 8);
        var cross = Build(ConstructionKind.Intersection, a, Segment(2, 5, 7, 5));
        Assert.Equal(new InkPoint(5, 5), cross.Points[0]);
        Assert.Empty(ConstructionGuide.For([a, Segment(0, 1, 5, 6)]).Choices);
        Assert.Empty(ConstructionGuide.For([a, Segment(0, 5, 2, 5)]).Choices);
        Assert.Empty(ConstructionGuide.For([a, Segment(0, 0, -4, -4)]).Choices);
    }

    [Fact]
    public void CircumcircleThroughThreePointsIsStableAtLargeOffsets()
    {
        const double offset = 1e9;
        var a = Point(offset, offset);
        var b = Point(offset + 6, offset);
        var c = Point(offset, offset + 8);
        Assert.Equal(10, Build(ConstructionKind.Join, b, c).Radius);
        var circle = Build(ConstructionKind.Circumcircle, a, c, b);
        Assert.Equal(StrokeKind.Circle, circle.Kind);
        Assert.Equal(5, circle.Radius);
        var center = Build(ConstructionKind.Center, circle);
        Assert.Equal(new InkPoint(offset + 3, offset + 4), center.Points[0]);
        Assert.Equal(5, Build(ConstructionKind.Radius, circle).Radius);
        Assert.Empty(ConstructionGuide.For([a, b, Point(offset + 7, offset)]).Choices);
    }
}
