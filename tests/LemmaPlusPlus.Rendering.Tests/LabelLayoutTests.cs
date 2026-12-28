using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering.Tests;

public class LabelLayoutTests
{
    private static Stroke Label(string source) =>
        StampFactory.CreateText(source, new(250, 150), 32, 0xff4fe9b6);

    [Fact]
    public void MixedMathAndTextStayEditableAndSeeTheSameMetricsAfterReload()
    {
        const string example = @"Корни $x_{1,2}=\frac{-b\pm\sqrt{b^2-4ac}}{2a}$" + "\n" +
            @"$D=b^2-4ac$ and $\alpha\le\pi$";
        var formula = Label(example);
        Assert.Equal(example, formula.Stamp!.Text);
        Assert.True(formula.Bounds.Bottom - formula.Bounds.Top > 82);
        Assert.True(formula.Radius < Label(example.Replace('$', '|')).Radius);
        var loaded = new Stroke(formula.Color, formula.Points, kind: StrokeKind.Stamp,
            stamp: new StampData(formula.Stamp.Aspect, formula.Stamp.Text, null));
        using var bitmap = new SKBitmap(500, 300);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        InkRenderer.Draw(canvas, [formula]);
        var expected = bitmap.Bytes;
        Assert.Contains(expected, value => value > 0);
        canvas.Clear(SKColors.Transparent);
        InkRenderer.Draw(canvas, [loaded]);
        Assert.Equal(expected, bitmap.Bytes);
    }

    [Fact]
    public void FractionBarSpansTheNumeratorAndRotatesWithTheStamp()
    {
        var fraction = Label(@"$\frac{1234567}{2}$");
        var vertical = new Stroke(fraction.Color, [new(250, 150), new(250, 150 + fraction.Radius)],
            kind: StrokeKind.Stamp, stamp: fraction.Stamp);
        using var bitmap = new SKBitmap(500, 300);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        InkRenderer.Draw(canvas, [vertical]);
        Assert.Contains(Enumerable.Range(245, 11), x =>
            Enumerable.Range(105, 90).All(y => bitmap.GetPixel(x, y).Alpha > 0));
    }

    [Fact]
    public void InvalidFormulasAreDisplayedAsPlainText()
    {
        foreach (var text in new[] { @"$\frac{1}$", @"$\unknown{x}$", "$unfinished", "price $3",
            "$a^$", "$" + new string('{', 600) + "x" + new string('}', 600) + "$" })
        {
            var label = Label(text);
            Assert.Equal(text, label.Stamp!.Text);
            Assert.Equal(41, label.Bounds.Bottom - label.Bounds.Top, 4);
            using var font = new SKFont(SKTypeface.Default, 64);
            Assert.Equal(font.MeasureText(text) / 4, label.Radius, 4);
        }
    }
}
