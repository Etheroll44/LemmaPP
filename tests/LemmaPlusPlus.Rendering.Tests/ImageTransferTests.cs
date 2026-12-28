using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering.Tests;

public class ImageTransferTests
{
    [Theory]
    [InlineData(SKEncodedImageFormat.Webp)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    public void ImageTransferRoundTripsSharedFormats(SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(48, 24);
        bitmap.Erase(SKColors.Coral);
        using var source = bitmap.Encode(format, 95);
        var picture = StampFactory.CreateImage(source.ToArray(), new(-700, -530), 450, 450);
        Assert.Equal(2, picture.Stamp!.Aspect);
        foreach (bool jpeg in new[] { false, true })
        {
            var bytes = SelectionExporter.Encode([picture], jpeg, false);
            using var raster = SKBitmap.Decode(bytes);
            Assert.Equal(120, raster.Width);
            Assert.Equal(72, raster.Height);
            Assert.True(raster.GetPixel(60, 36).Red > 225);
            Assert.Equal(jpeg ? 255 : 0, raster.GetPixel(2, 2).Alpha);
        }
    }

    [Fact]
    public void ExportIsBoundedEvenIfSelectionSpansTheCanvas()
    {
        var line = new Stroke(0xff211277, [new(-1e9, 0), new(1e9, 100)], 2, StrokeKind.Segment);
        var data = SelectionExporter.Encode([line], false, false);
        using var image = SKBitmap.Decode(data);
        Assert.Equal(4096, image.Width);
        Assert.Equal(1, image.Height);
        Assert.Throws<ArgumentException>(() => SelectionExporter.Encode([], true, false));
    }
}
