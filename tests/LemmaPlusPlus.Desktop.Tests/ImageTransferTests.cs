using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [AvaloniaFact]
    public async Task ImageTransferUsesNewClipboardBitmapInsteadOfStaleSelection()
    {
        var window = new Views.MainWindow();
        try
        {
            window.Show();
            var (_, model, pad) = OpenDrawing(window, "CanvasButton");
            Tap(window, pad.TranslatePoint(new Point(120, 130), window)!.Value);
            KeyStroke(window, PhysicalKey.A, RawInputModifiers.Control);
            KeyStroke(window, PhysicalKey.C, RawInputModifiers.Control);
            using var source = new SKBitmap(80, 40);
            source.Erase(SKColors.Turquoise);
            using var png = source.Encode(SKEncodedImageFormat.Png, 100);
            using var stream = png.AsStream();
            using var bitmap = new Bitmap(stream);
            await window.Clipboard!.SetBitmapAsync(bitmap);
            KeyStroke(window, PhysicalKey.V, RawInputModifiers.Control);
            for (int i = 0; i < 120 && model.Pad.Count == 1; i++)
                await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Equal(2, model.Pad.Count);
            var picture = Assert.Single(model.Editor.Selection);
            Assert.Equal(StrokeKind.Stamp, picture.Kind);
            Assert.Equal(2, picture.Stamp!.Aspect);
            Assert.NotNull(picture.Stamp.Image);
        }
        finally { window.Close(); }
    }
}
