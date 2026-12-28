using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Rendering;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering.Tests;

public class InkRendererTests
{
    private const uint Violet = 0xFFB398FF;

    [Fact]
    public void AShortTapLeavesAColoredDotOnAnOtherwiseClearFrame()
    {
        using var bitmap = new SKBitmap(32, 32);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        InkRenderer.Draw(canvas, [new Stroke(Violet, [new InkPoint(16, 16)])]);

        Assert.Equal(new SKColor(Violet), bitmap.GetPixel(16, 16));
        Assert.Equal(0, bitmap.GetPixel(0, 0).Alpha);
    }

    [Fact]
    public void AStrokeCanWidenAsPressureIncreases()
    {
        using var bitmap = new SKBitmap(120, 32);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        InkRenderer.Draw(canvas, [new Stroke(Violet, [
            new(5, 16, 0), new(45, 16, 0), new(75, 16, 1), new(115, 16, 1)
        ])]);

        Assert.True(bitmap.GetPixel(25, 16).Alpha > 0);
        Assert.Equal(0, bitmap.GetPixel(25, 19).Alpha);
        Assert.True(bitmap.GetPixel(95, 19).Alpha > 0);
    }
}
