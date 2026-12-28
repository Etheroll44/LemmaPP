using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Desktop.Controls;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Desktop.Views;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Tests;

public class PrintViewTests
{
    private static Sketch Example() => LemmaFile.Read(Path.Combine(AppContext.BaseDirectory, "right-triangle.lemma"));

    [AvaloniaFact]
    public void FramesCanBeAddedMovedResizedReorderedPreviewedAndRemoved()
    {
        var sketch = Example();
        var drawing = new DrawingViewModel(new WorkspacePreferences(), sketch.Paper, sketch.Title);
        drawing.Pad.Load(sketch.Strokes);
        var window = new MainWindow();
        var view = window.FindControl<PrintView>("Print")!;
        try
        {
            window.Show();
            view.IsVisible = true;
            view.Begin(drawing);
            window.UpdateLayout();
            var stage = view.FindControl<PrintStage>("Stage")!;
            var origin = stage.TranslatePoint(new Point(), window)!.Value;
            Capture(window, "LEMMA_PRINT_SCREENSHOT");
            Assert.True(stage.Bounds.Width > 800 && stage.IsEffectivelyVisible, $"Stage {stage.Bounds}, {origin}, {stage.IsVisible}, {view.Bounds}, {window.Bounds}");
            var hit = window.InputHitTest(origin + new Vector(50, 80));
            Assert.True(hit == stage, $"Hit {hit} at {origin}, window {window.Bounds} visible {window.IsVisible} active {window.IsActive}, view {view.Bounds}, stage {stage.Bounds}");
            void Drag(double x0, double y0, double x1, double y1)
            {
                var a = origin + new Vector(x0, y0);
                var b = origin + new Vector(x1, y1);
                window.MouseMove(a);
                window.MouseDown(a, MouseButton.Left);
                window.MouseMove(b, RawInputModifiers.LeftMouseButton);
                window.MouseUp(b, MouseButton.Left);
                window.UpdateLayout();
            }
            void Click(string name)
            {
                var control = view.FindControl<Button>(name)!;
                var point = control.TranslatePoint(new Rect(control.Bounds.Size).Center, window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                window.UpdateLayout();
            }

            Assert.Equal("Whole drawing", view.FindControl<TextBlock>("Current")!.Text);
            Drag(42, 48, 42, 48);
            Assert.Empty(drawing.PrintFrames);
            Drag(24, 58, 482, 531);
            var original = Assert.Single(drawing.PrintFrames);
            Drag(100, 100, 107, 104);
            var moved = Assert.Single(drawing.PrintFrames);
            Assert.True(moved.Left > original.Left);
            Assert.True(moved.Top > original.Top);
            Drag(489, 535, 491, 552);
            var resized = Assert.Single(drawing.PrintFrames);
            Assert.True(resized.Bottom > moved.Bottom);
            Click("AddFrame");
            Drag(502, 185, 836, 400);
            Assert.Equal(2, drawing.PrintFrames.Count);
            var second = drawing.PrintFrames[1];
            Assert.Equal("Page 2 of 2", view.FindControl<TextBlock>("Current")!.Text);
            Click("Earlier");
            Assert.Equal(second, drawing.PrintFrames[0]);
            Click("Undo");
            Assert.Equal(second, drawing.PrintFrames[1]);
            Click("Previous");
            Capture(window, "LEMMA_PRINT_SCREENSHOT");

            Click("PreviewMode");
            Assert.False(view.FindControl<StackPanel>("ZoomTools")!.IsVisible);
            Capture(window, "LEMMA_PREVIEW_SCREENSHOT");
            view.FindControl<ComboBox>("Format")!.SelectedIndex = 2;
            view.FindControl<ComboBox>("Orientation")!.SelectedIndex = 1;
            Click("GridOption");
            Click("KeepPaper");
            Capture(window, "LEMMA_PRINT_COLOR_SCREENSHOT");
            Click("FramesMode");
            Click("Remove");
            Assert.Equal(second, Assert.Single(drawing.PrintFrames));
            Click("Remove");
            Assert.Empty(drawing.PrintFrames);
            Assert.Same(sketch.Strokes, drawing.Pad.Completed);
            bool back = false;
            view.BackRequested += () => back = true;
            Click("Back");
            Assert.True(back);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ExportTheTwoRegionsOfTheBundledDrawing()
    {
        var sketch = Example() with { PrintFrames = [new(75, -12, 650, 540), new(635, 130, 1060, 380)] };
        var drawing = new DrawingViewModel(new WorkspacePreferences(), sketch.Paper, sketch.Title);
        drawing.Pad.Load(sketch.Strokes);
        drawing.PrintFrames = sketch.PrintFrames;
        var window = new MainWindow { Width = 780, Height = 530 };
        var view = window.FindControl<PrintView>("Print")!;
        try
        {
            window.Show();
            view.IsVisible = true;
            view.Begin(drawing);
            window.UpdateLayout();
            Assert.Equal("Page 1 of 2", view.FindControl<TextBlock>("Current")!.Text);
            Capture(window, "LEMMA_PRINT_COMPACT_SCREENSHOT");
            var directory = Directory.CreateTempSubdirectory("lemma-print-");
            var output = Environment.GetEnvironmentVariable("LEMMA_PDF_SAMPLE");
            var path = string.IsNullOrWhiteSpace(output) ? Path.Combine(directory.FullName, "sample.pdf") : output;
            try
            {
                PdfExporter.Save(path, drawing.CaptureSketch(), drawing.PrintFrames,
                    new(PrintSize.A4, true, false, false), FileStamp.Read(path));
                Assert.True(new FileInfo(path).Length > 1000);
            }
            finally
            {
                foreach (var file in directory.GetFiles())
                    file.Delete();
                directory.Delete();
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static void Capture(Window window, string name)
    {
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } path)
            frame.Save(path, PngBitmapEncoderOptions.Default);
    }
}
