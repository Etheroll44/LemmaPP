using System.Text;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering.Tests;

public class PdfExporterTests
{
    private static Sketch Drawing => new(Guid.NewGuid(), "Diagram", PaperKind.DarkGrid, true, 24,
        0, Viewport.Origin, [new Stroke(0xFFFFFFFF, [new(-50, 0), new(50, 0)], 3)]);

    [Fact]
    public void SketchKeepsLabelsSharedImagesRgbAndFramesAcrossReopen()
    {
        using var bitmap = new SKBitmap(32, 24);
        bitmap.Erase(SKColors.Coral);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var image = StampFactory.CreateImage(png.ToArray(), new(100, 150), 32, 24);
        var label = StampFactory.CreateText("Решение\nS = 6", new(250, 45), 24, 0xff17c5a5);
        var sketch = Drawing with
        {
            CustomColor = label.Color, Strokes = [label, image, image.Offset(40, 0)],
            PrintFrames = [new(0, 0, 400, 90), new(0, 100, 400, 190)]
        };
        var dir = Directory.CreateTempSubdirectory("lemma-reopen-");
        var path = Path.Combine(dir.FullName, "note.lemma");
        try
        {
            var file = LemmaFile.Save(path, sketch, null);
            var restored = LemmaFile.Read(path);
            Assert.Equal(sketch.PrintFrames.ToArray(), restored.PrintFrames.ToArray());
            Assert.Equal(sketch.CustomColor, restored.CustomColor);
            Assert.Equal(label.Stamp!.Text, restored.Strokes[0].Stamp!.Text);
            Assert.Same(restored.Strokes[1].Stamp, restored.Strokes[2].Stamp);
            using var page = new SKBitmap(612, 792);
            using var canvas = new SKCanvas(page);
            InkRenderer.Draw(canvas, restored.Strokes);
            Assert.Equal(SKColors.Coral, page.GetPixel(140, 150));
            Assert.Throws<InvalidDataException>(() => LemmaFile.Save(path,
                sketch with { PrintFrames = [new(30, 0, 20, 20)] }, file));
            Assert.Equal(3, LemmaFile.Read(path).Strokes.Count);
        }
        finally
        {
            File.Delete(path);
            dir.Delete();
        }
    }

    [Fact]
    public void SquareCropOnLetterPaperClipsTheInkAndAdaptsItToWhite()
    {
        var options = new PdfOptions(PrintSize.Letter, true, false, false);
        Assert.Equal(new SKSize(792, 612), options.PageSize);
        using var bitmap = new SKBitmap(792, 612);
        using var canvas = new SKCanvas(bitmap);
        var sketch = Drawing;
        var crop = new InkBounds(-40, -40, 40, 40);
        PdfExporter.DrawPage(canvas, sketch, crop, options);
        Assert.Equal(SKColors.White, bitmap.GetPixel(70, 306)); // Crossing line cropped at the left edge.
        Assert.Equal(new SKColor(0xFF272632), bitmap.GetPixel(396, 306));
        PdfExporter.DrawPage(canvas, sketch, crop, options with { KeepPaper = true });
        Assert.Equal(new SKColor(0xFF303035), bitmap.GetPixel(70, 306));
        Assert.Equal(SKColors.White, bitmap.GetPixel(396, 306));
        Assert.Equal(0xFFFFFFFF, sketch.Strokes[0].Color);
    }

    [Fact]
    public void PreviewShowsAnOptionalGridEvenOnAnEmptyDrawing()
    {
        using var bitmap = new SKBitmap(612, 792);
        using var canvas = new SKCanvas(bitmap);
        var sketch = Drawing with { Strokes = [] };
        var options = new PdfOptions(PrintSize.Letter, false, false, true);
        PdfExporter.DrawPage(canvas, sketch, PdfExporter.DrawingBounds(sketch), options);
        Assert.NotEqual(SKColors.White, bitmap.GetPixel(306, 396));
        Assert.Equal(SKColors.White, bitmap.GetPixel(312, 402));
        PdfExporter.DrawPage(canvas, sketch, PdfExporter.DrawingBounds(sketch), options with { IncludeGrid = false });
        Assert.Equal(SKColors.White, bitmap.GetPixel(306, 396));
    }

    [Fact]
    public void EmbeddedPicturesRetainTheirOwnColorsOnWhitePaper()
    {
        using var bitmap = new SKBitmap(32, 32);
        var pixel = new SKColor(0xFFFF928F);
        bitmap.Erase(pixel);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var picture = StampFactory.CreateImage(png.ToArray(), new(0, 0), 32, 32);
        var sketch = Drawing with { Strokes = [picture] };
        using var page = new SKBitmap(612, 792);
        using var canvas = new SKCanvas(page);
        PdfExporter.DrawPage(canvas, sketch, new(-40, -40, 40, 40), new(PrintSize.Letter, false, false, false));
        Assert.Equal(pixel, page.GetPixel(306, 396));
        Assert.Equal(SKColors.White, page.GetPixel(32, 32));
    }

    [Fact]
    public void MixedPdfUsesEachSheetSizeAndFallsBackForCustomFrames()
    {
        var path = Path.Combine(Path.GetTempPath(), $"lemma-{Guid.NewGuid():N}.pdf");
        try
        {
            var options = new PdfOptions(PrintSize.Letter, false, false, false, MatchSheets: true);
            var a5 = new SheetFormat(PrintSize.A5, true).Frame(15, 25);
            var letter = new SheetFormat(PrintSize.Letter, true).Frame(5, 800);
            var crop = new InkBounds(5, 2000, 60, 2100);
            Assert.Equal(options.PageSize, (options with { MatchSheets = false }).ForFrame(a5).PageSize);
            PdfExporter.Save(path, Drawing, [a5, letter, crop], options, null);
            var contents = Encoding.Latin1.GetString(File.ReadAllBytes(path));
            var boxes = System.Text.RegularExpressions.Regex.Matches(contents, @"/MediaBox\s*\[0 0 ([\d.]+) ([\d.]+)\]");
            Assert.Equal(3, boxes.Count);
            Assert.StartsWith("595.", boxes[0].Groups[1].Value);
            Assert.StartsWith("419.", boxes[0].Groups[2].Value);
            Assert.Equal("792", boxes[1].Groups[1].Value);
            Assert.Equal("612", boxes[1].Groups[2].Value);
            Assert.Equal("612", boxes[2].Groups[1].Value);
            Assert.Equal("792", boxes[2].Groups[2].Value);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ARealPdfCanReplaceOnlyTheExpectedFileAndKeepsInkAsVectors()
    {
        var directory = Directory.CreateTempSubdirectory("lemma-печать-");
        try
        {
            string path = Path.Combine(directory.FullName, "пример.pdf");
            var drawing = Drawing;
            PdfExporter.Save(path, drawing, [], default, null);
            var contents = Encoding.Latin1.GetString(File.ReadAllBytes(path));
            Assert.StartsWith("%PDF-", contents);
            Assert.EndsWith("%%EOF", contents.TrimEnd());
            Assert.Contains("/Count 1", contents);
            Assert.DoesNotContain("/Subtype /Image", contents);

            var expected = FileStamp.Read(path);
            File.WriteAllText(path, "New external content");
            Assert.Throws<FileChangedException>(() => PdfExporter.Save(path, drawing, [], default, expected));
            Assert.Equal("New external content", File.ReadAllText(path));
            expected = FileStamp.Read(path);
            Assert.Throws<ArgumentOutOfRangeException>(() => PdfExporter.Save(path, drawing,
                [new(0, 0, 0, 0)], default, expected));
            Assert.Equal("New external content", File.ReadAllText(path));
            PdfExporter.Save(path, drawing, [new(-40, -40, 0, 40), new(0, -40, 40, 40)], default, expected);
            contents = Encoding.Latin1.GetString(File.ReadAllBytes(path));
            Assert.Contains("/Count 2", contents);
            Assert.Single(directory.GetFiles());
            Assert.Throws<ArgumentException>(() => PdfExporter.Save(path + ".lemma", drawing, [], default, null));
        }
        finally
        {
            foreach (var file in directory.GetFiles())
                file.Delete();
            directory.Delete();
        }
    }
}
