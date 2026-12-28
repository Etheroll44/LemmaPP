using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Tests;

public class ViewportTests
{
    [Theory]
    [InlineData(0.01, 0.1)]
    [InlineData(1.75, 1.75)]
    [InlineData(50, 8)]
    public void ZoomKeepsThePointerAnchored(double factor, double expected)
    {
        var view = Viewport.Origin.Pan(-50, 120);
        var before = view.ToWorld(80, 90);
        var zoomed = view.ZoomAt(80, 90, factor);
        Assert.Equal(expected, zoomed.Zoom);
        Assert.Equal(before, zoomed.ToWorld(80, 90));
        Assert.True(zoomed.GridStep(24) * zoomed.Zoom >= 8);
    }

    [Fact]
    public void FitCentersInkFarFromTheOrigin()
    {
        var pad = new InkDocument();
        pad.Begin(new(-90_000_000, 10), 0);
        pad.Move(new(-90_000_000, 110));
        pad.End();
        var view = Viewport.Fit(pad.Completed, 800, 600);
        var center = view.ToScreen(new(-90_000_000, 60));
        Assert.Equal(400, center.X, 5);
        Assert.Equal(300, center.Y, 5);
    }
}
