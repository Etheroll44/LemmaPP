using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Controls;
using LemmaPlusPlus.Desktop.ViewModels;
using SkiaSharp;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [AvaloniaFact]
    public void InkPadPartialEraserPreviewsOnlyTheRemovedPartThenCommitsOnce()
    {
        var model = new DrawingViewModel(new(), PaperKind.Canvas, "Erase");
        var pad = new InkPad { DataContext = model };
        var window = new Window { Content = pad, Width = 260, Height = 180 };
        try
        {
            window.Show();
            Assert.False(pad.PartialErase);
            Assert.False(pad.StraightenOnHold);
            var middle = new Point(120, 80);
            var background = PixelAt(window, middle);
            window.MouseDown(new(20, 80), MouseButton.Left);
            window.MouseMove(new(220, 80), RawInputModifiers.LeftMouseButton);
            window.MouseUp(new(220, 80), MouseButton.Left);
            var color = new SKColor(model.SelectedColor);
            Assert.Equal(color, PixelAt(window, middle));

            pad.PartialErase = true;
            pad.Tool = DrawingTool.Eraser;
            window.MouseDown(new(120, 40), MouseButton.Left);
            window.MouseMove(new(120, 120), RawInputModifiers.LeftMouseButton);
            Assert.Equal(background, PixelAt(window, middle));
            Assert.Equal(color, PixelAt(window, new(80, 80)));
            Assert.Single(model.Pad.Completed);
            window.MouseUp(new(120, 120), MouseButton.Left);
            Assert.Equal(2, model.StrokeCount);
            Assert.Equal(background, PixelAt(window, middle));
            model.Editor.Undo();
            pad.InvalidateVisual();
            Assert.Equal(color, PixelAt(window, middle));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task InkPadHoldConvertsOneLineAndStopsWhenReleased()
    {
        var model = new DrawingViewModel(new(), PaperKind.Canvas, "Hold");
        var pad = new InkPad { DataContext = model, StraightenOnHold = true };
        var window = new Window { Content = pad, Width = 260, Height = 180 };
        try
        {
            window.Show();
            window.MouseDown(new(20, 80), MouseButton.Left);
            window.MouseMove(new(100, 84), RawInputModifiers.LeftMouseButton);
            window.MouseMove(new(200, 80), RawInputModifiers.LeftMouseButton);
            Assert.Null(model.Editor.CaptureOverlay().Shape);
            for (int i = 0; i < 40 && model.Editor.CaptureOverlay().Shape is null; i++)
                await Task.Delay(50);
            Assert.Equal(StrokeKind.Segment, model.Editor.CaptureOverlay().Shape?.Kind);
            window.MouseUp(new(200, 80), MouseButton.Left);
            Assert.Equal(StrokeKind.Segment, Assert.Single(model.Pad.Completed).Kind);
            var color = new SKColor(model.SelectedColor);
            Assert.Equal(color, PixelAt(window, new(100, 80)));
            Assert.NotEqual(color, PixelAt(window, new(100, 84)));

            window.MouseDown(new(20, 110), MouseButton.Left);
            window.MouseMove(new(200, 110), RawInputModifiers.LeftMouseButton);
            window.MouseUp(new(200, 110), MouseButton.Left);
            Assert.Equal(StrokeKind.Ink, model.Pad.Completed[1].Kind);
        }
        finally
        {
            window.Close();
        }
    }
}
