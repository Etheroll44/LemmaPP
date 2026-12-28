using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Views;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [AvaloniaTheory]
    [InlineData(780, 530)]
    [InlineData(1300, 700)]
    public void SettingsCoverOnlyTheRightSideAndKeepHomeInPlace(int width, int height)
    {
        var window = new MainWindow { Width = width, Height = height };
        try
        {
            window.Show();
            var home = window.FindControl<Grid>("HomeScreen")!;
            var pane = window.FindControl<SettingsView>("SettingsPane")!;
            var drawer = window.FindControl<Border>("SettingsDrawer")!;
            var before = home.Bounds;
            Click(window, window.FindControl<Button>("SettingsButton")!);
            Assert.True(home.IsEffectivelyVisible);
            Assert.Equal(before, home.Bounds);
            Assert.Equal(width * 0.4, drawer.Bounds.Width, 2);
            Assert.Equal(width * 0.6, drawer.TranslatePoint(default, window)!.Value.X, 2);
            Capture(window, width == 780 ? "LEMMA_NARROW_SCREENSHOT" : "LEMMA_DRAWER_SCREENSHOT");
            KeyStroke(window, PhysicalKey.N, RawInputModifiers.Control);
            Assert.False(window.FindControl<DrawingView>("Drawing")!.IsEffectivelyVisible);
            Tap(window, new Point(85, 180));
            Assert.False(pane.IsEffectivelyVisible);
            Assert.True(home.IsEffectivelyVisible);
            Click(window, window.FindControl<Button>("SettingsButton")!);
            KeyStroke(window, PhysicalKey.Escape);
            Assert.False(pane.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DraggingTheGripPersistsWidthAndResizingDoesNotOverwriteIt()
    {
        using var disk = new Workspace();
        var store = new SettingsStore(Path.ChangeExtension(disk.First, ".json"));
        var window = new MainWindow(store) { Width = 1300 };
        try
        {
            window.Show();
            var (view, item, _) = OpenDrawing(window, "CanvasButton");
            var grip = view.FindControl<Border>("PanelGrip")!;
            var panel = view.FindControl<Border>("Inspector")!;
            var start = grip.TranslatePoint(new Point(4, 140), window)!.Value;
            Drag(window, start, start + new Vector(-160, 0));
            window.UpdateLayout();
            Assert.Equal(416, panel.Bounds.Width);
            Assert.Equal(416, item.Preferences.InspectorWidth);
            Assert.Empty(item.Pad.Completed);
            Capture(window, "LEMMA_TOOLS_SCREENSHOT");
            window.Width = 780;
            window.UpdateLayout();
            Assert.Equal(416, item.Preferences.InspectorWidth);
            window.Close();
            Assert.Equal(416, store.Load(out _).InspectorWidth);
        }
        finally { if (window.IsVisible) window.Close(); }
    }

    [AvaloniaFact]
    public void BracketsResizeTheActiveToolAndHoverShowsOnlyTheEraser()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, sketch, pad) = OpenDrawing(window, "CanvasButton");
            var overlay = view.FindControl<Grid>("EraserOverlay")!;
            var ring = view.FindControl<Border>("EraserRing")!;
            KeyStroke(window, PhysicalKey.BracketRight);
            Assert.Equal(4, sketch.Preferences.Width);
            KeyStroke(window, PhysicalKey.E);
            var point = pad.TranslatePoint(new Point(310, 170), window)!.Value;
            window.MouseMove(point);
            KeyStroke(window, PhysicalKey.BracketLeft);
            Assert.True(overlay.IsEffectivelyVisible);
            Assert.Equal(12, ring.Bounds.Width);
            Assert.Equal(point, ring.TranslatePoint(new Point(6, 6), window));
            Assert.Equal(4, sketch.Preferences.Width);
            Assert.Same(pad, window.InputHitTest(point));
            KeyStroke(window, PhysicalKey.P);
            Assert.False(overlay.IsEffectivelyVisible);
            Assert.Empty(sketch.Pad.Completed);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MixedSheetsKeepTheirOrientationInPrintPreview()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, sketch, _) = OpenDrawing(window, "NewPageButton");
            var size = view.FindControl<ComboBox>("SheetSize")!;
            var landscape = view.FindControl<CheckBox>("Landscape")!;
            var ink = sketch.Pad.Completed;
            size.SelectedIndex = 1;
            landscape.IsChecked = true;
            Click(window, view.FindControl<Button>("ResizePage")!);
            Assert.Equal(new InkBounds(0, 0, 840, 592), Assert.Single(sketch.PrintFrames));
            Assert.Same(ink, sketch.Pad.Completed);
            size.SelectedIndex = 2;
            landscape.IsChecked = false;
            Click(window, view.FindControl<Button>("AddPage")!);
            Assert.Equal(2, sketch.PrintFrames.Count);
            Click(window, view.FindControl<Button>("PagePrevious")!);
            Assert.Equal(1, size.SelectedIndex);
            Assert.True(landscape.IsChecked);
            Click(window, window.FindControl<Button>("PrintButton")!);
            var print = window.FindControl<PrintView>("Print")!;
            var dims = print.FindControl<TextBlock>("Dimensions")!;
            Assert.StartsWith("210 × 148 mm", dims.Text);
            Click(window, print.FindControl<Button>("Next")!);
            Assert.StartsWith("216 × 279 mm", dims.Text);
            var match = print.FindControl<CheckBox>("MatchSheets")!;
            Assert.True(match.IsChecked);
            match.IsChecked = false;
            Assert.StartsWith("210 × 297 mm", dims.Text);
            Click(window, print.FindControl<Button>("Back")!);
            Assert.Equal(1, sketch.PageIndex);
            Assert.Equal(2, size.SelectedIndex);
            Assert.False(landscape.IsChecked);
            Click(window, window.FindControl<Button>("PrintButton")!);
            Assert.StartsWith("216 × 279 mm", dims.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task PageNotesAndInlineFormulaSurviveTheFileWorkflow()
    {
        using var disk = new Workspace();
        var window = disk.CreateWindow();
        window.Show();
        var (view, sketch, pad) = OpenDrawing(window, "NewPageButton");
        Assert.Equal(PaperKind.GridPaper, sketch.Kind);
        var page = Assert.Single(sketch.PrintFrames);
        Assert.True(InsidePad(pad.Bounds, sketch.View.ToScreen(new(page.Right, page.Bottom))));
        Click(window, view.FindControl<Button>("AddPage")!);
        Assert.Equal(2, sketch.PrintFrames.Count);
        Assert.True(sketch.PrintFrames[1].Top > page.Bottom);
        Click(window, view.FindControl<Button>("PagePrevious")!);
        Assert.Equal(0, sketch.PageIndex);
        Capture(window, "LEMMA_PAGE_SCREENSHOT");
        Click(window, view.FindControl<Button>("FormulaButton")!);
        var catalog = view.FindControl<FormulaLibrary>("Catalog")!;
        Assert.True(catalog.IsEffectivelyVisible);
        Capture(window, "LEMMA_CATALOG_SCREENSHOT");
        Click(window, catalog.FindControl<Button>("EditFirst")!);
        var input = view.FindControl<TextBox>("LabelInput")!;
        Assert.Contains(@"\frac", input.Text);
        await Task.Yield();
        Capture(window, "LEMMA_MATH_SCREENSHOT");
        KeyStroke(window, PhysicalKey.Enter, RawInputModifiers.Control);
        Assert.Contains(@"\sqrt", Assert.Single(sketch.Pad.Completed).Stamp!.Text);
        Click(window, view.FindControl<Button>("NotesButton")!);
        var popup = window.FindControl<NotesView>("NotesPopup")!;
        Click(window, popup.FindControl<Button>("SketchNote")!);
        var notes = popup.FindControl<TextBox>("NotesInput")!;
        Assert.True(notes.IsEffectivelyVisible);
        window.KeyTextInput("Review the sign of the discriminant.");
        Assert.Equal("Review the sign of the discriminant.", notes.Text);
        Assert.Equal(notes.Text, sketch.Notes);
        Capture(window, "LEMMA_NOTE_SCREENSHOT");
        disk.NextPath = disk.First;
        KeyStroke(window, PhysicalKey.S, RawInputModifiers.Control);
        await Ready(window);
        var restored = LemmaFile.Read(disk.First);
        Assert.Equal(2, restored.PrintFrames.Count);
        Assert.Equal(sketch.Notes, restored.Notes);
        Assert.False(sketch.IsDirty);
        Click(window, view.FindControl<Button>("NotesButton")!);
        Click(window, popup.FindControl<Button>("SketchNote")!);
        window.KeyTextInput("Revised.");
        Assert.True(sketch.IsDirty);
        notes.Text = restored.Notes;
        window.Close();

        static bool InsidePad(Rect size, InkPoint at) =>
            at.X > 0 && at.X <= size.Width && at.Y > 0 && at.Y <= size.Height;
    }

    [AvaloniaFact]
    public async Task ToolPanelTracksSelectionAndSettingsReturnsToSameSketch()
    {
        using var disk = new Workspace();
        File.Copy(Path.Combine(AppContext.BaseDirectory, "right-triangle.lemma"), disk.First);
        var window = disk.CreateWindow(disk.First);
        window.Width = 1380;
        window.Show();
        await Ready(window);
        var view = window.FindControl<DrawingView>("Drawing")!;
        var sketch = Assert.IsType<DrawingViewModel>(view.DataContext);
        Assert.True(view.FindControl<Border>("Inspector")!.IsEffectivelyVisible);
        KeyStroke(window, PhysicalKey.A, RawInputModifiers.Control);
        Assert.True(view.FindControl<Button>("PngButton")!.IsEffectivelyEnabled);
        Capture(window, "LEMMA_PANEL_SCREENSHOT");
        KeyStroke(window, PhysicalKey.E);
        var diameter = view.FindControl<Slider>("EraserSize")!;
        Assert.True(diameter.IsEffectivelyVisible);
        diameter.Value = 42;
        Assert.Equal(42, sketch.Preferences.EraserDiameter);
        Click(window, window.FindControl<Button>("EditorSettings")!);
        var settings = window.FindControl<SettingsView>("SettingsPane")!;
        Assert.True(settings.FindControl<TabItem>("AppTab")!.IsSelected);
        Assert.Equal(552, window.FindControl<Border>("SettingsDrawer")!.Bounds.Width);
        Assert.True(view.IsEffectivelyVisible);
        Assert.Same(sketch, view.DataContext);
        Capture(window, "LEMMA_APP_SCREENSHOT");
        Click(window, settings.FindControl<Button>("BackButton")!);
        Assert.Same(sketch, view.DataContext);
        Assert.Equal(DrawingTool.Eraser, sketch.Tool);
        window.Close();
    }
}
