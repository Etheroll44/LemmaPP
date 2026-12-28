using System.Collections.Immutable;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Views;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1-")]
    [InlineData("1,,2")]
    [InlineData("1-2-3")]
    [InlineData("1,4")]
    [InlineData("1-9999999999999")]
    [InlineData("1,2b")]
    public void InvalidPageRangesCannotAccidentallyExportTheWholeCanvas(string text)
    {
        ImmutableList<InkBounds> pages = [new(0, 0, 10, 10), new(10, 0, 20, 10), new(20, 0, 30, 10)];
        Assert.Null(PageRange.Resolve(pages, text));
    }

    [Fact]
    public void PageRangesSupportReverseOrderAndCopiesWithinThePdfLimit()
    {
        var pages = Enumerable.Range(1, 100).Select(i => new InkBounds(i, 0, i + 1, 1)).ToImmutableList();
        var selected = PageRange.Resolve(pages, " 3–1, 7 , 7, 9-10 ");
        Assert.NotNull(selected);
        Assert.Equal(new double[] { 3, 2, 1, 7, 7, 9, 10 }, selected.Select(f => f.Left));
        Assert.Null(PageRange.Resolve(pages, "1-100,1"));
        Assert.Null(PageRange.Resolve([], "1"));
    }

    [AvaloniaFact]
    public void SelectionPdfOmitsUnselectedInkAndLeavesOriginalFramesIntact()
    {
        var window = new MainWindow { Height = 820 };
        try
        {
            window.Show();
            var (view, sketch, _) = OpenDrawing(window, "NewPageButton");
            Click(window, view.FindControl<Button>("AddPage")!);
            KeyStroke(window, PhysicalKey.PageUp);
            Assert.Equal(0, sketch.PageIndex);
            KeyStroke(window, PhysicalKey.PageDown);
            Assert.Equal(1, sketch.PageIndex);
            var frames = sketch.PrintFrames;
            sketch.Pad.Add(new Stroke(0xff00ff00, [new(1, 1), new(15, 15)]));
            sketch.ToolIndex = (int)DrawingTool.Select;
            sketch.Editor.Paste([new Stroke(0xffff0000, [new(1, 15), new(15, 1)])], new(8, 8));
            sketch.UpdateState();
            window.UpdateLayout();
            var selected = Assert.Single(sketch.Editor.Selection);
            Click(window, view.FindControl<Button>("SelectionPdf")!);
            var print = window.FindControl<PrintView>("Print")!;
            Assert.True(print.IsEffectivelyVisible);
            Assert.Same(selected, Assert.Single(print.ExportSketch!.Strokes));
            Assert.Empty(print.ExportFrames!);
            var stage = print.FindControl<Controls.PrintStage>("Stage")!;
            Assert.True(stage.Preview);
            Click(window, print.FindControl<Avalonia.Controls.Primitives.ToggleButton>("AddFrame")!);
            Drag(window, stage.TranslatePoint(new Point(120, 115), window)!.Value,
                stage.TranslatePoint(new Point(610, 375), window)!.Value);
            Assert.Single(print.ExportFrames!);
            Click(window, print.FindControl<Button>("Back")!);
            Assert.Same(frames, sketch.PrintFrames);
            Assert.Equal(1, sketch.PageIndex);
            Assert.Equal(2, sketch.Pad.Completed.Count);
            Assert.Same(selected, Assert.Single(sketch.Editor.Selection));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PageRangeAndThumbnailsChooseOutputWithoutMutatingTheDrawing()
    {
        var window = new MainWindow();
        var path = Path.Combine(Path.GetTempPath(), $"lemma-range-{Guid.NewGuid():N}.pdf");
        try
        {
            window.Show();
            var (_, sketch, _) = OpenDrawing(window, "CanvasButton");
            var sample = Core.Files.LemmaFile.Read(Path.Combine(AppContext.BaseDirectory, "right-triangle.lemma"));
            sketch.Pad.Load(sample.Strokes);
            sketch.PrintFrames =
            [
                new(75, -12, 650, 540),
                new(635, 130, 1060, 380),
                new SheetFormat(PrintSize.Letter, true).Frame(80, 5)
            ];
            var original = sketch.PrintFrames;
            KeyStroke(window, PhysicalKey.P, RawInputModifiers.Control);
            var view = window.FindControl<PrintView>("Print")!;
            var scope = view.FindControl<ComboBox>("Scope")!;
            var range = view.FindControl<TextBox>("RangeText")!;
            var export = view.FindControl<Button>("Export")!;
            var thumbs = view.FindControl<ListBox>("Thumbnails")!;
            Assert.Same(original, view.ExportFrames);
            Click(window, view.FindControl<Avalonia.Controls.Primitives.ToggleButton>("PreviewMode")!);
            Assert.True(thumbs.IsEffectivelyVisible);
            Assert.Equal(3, thumbs.ItemCount);
            scope.SelectedIndex = 1;
            window.UpdateLayout();
            Click(window, thumbs.ContainerFromIndex(1)!);
            Assert.Equal(original[1], Assert.Single(view.ExportFrames!));
            scope.SelectedIndex = 2;
            window.UpdateLayout();
            Click(window, range);
            window.KeyTextInput("3,1-2");
            window.UpdateLayout();
            Assert.True(export.IsEnabled);
            Assert.Equal(new[] { original[2], original[0], original[1] }, view.ExportFrames!.ToArray());
            Capture(window, "LEMMA_RANGE_SCREENSHOT");
            PdfExporter.Save(path, sketch.CaptureSketch(), view.ExportFrames!, new(PrintSize.A4, false, false, false, true), null);
            var output = Encoding.Latin1.GetString(File.ReadAllBytes(path));
            Assert.Contains("/Count 3", output);
            Assert.Contains("/MediaBox [0 0 792 612]", output);
            range.Text = "4";
            window.UpdateLayout();
            Assert.Null(view.ExportFrames);
            Assert.False(export.IsEnabled);
            KeyStroke(window, PhysicalKey.Delete);
            Assert.Same(original, sketch.PrintFrames);
            Click(window, view.FindControl<Button>("Back")!);
            KeyStroke(window, PhysicalKey.P, RawInputModifiers.Control);
            Assert.Equal(0, scope.SelectedIndex);
            Assert.Same(original, view.ExportFrames);
        }
        finally
        {
            window.Close();
            File.Delete(path);
        }
    }
}
