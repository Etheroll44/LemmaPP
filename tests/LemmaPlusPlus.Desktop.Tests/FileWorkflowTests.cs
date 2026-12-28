using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Controls;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Desktop.Views;
using SkiaSharp;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    private sealed class Workspace : IFilePicker, IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("lemma-session-");
        public string First => Path.Combine(_root.FullName, "first.lemma");
        public string Second => Path.Combine(_root.FullName, "second.lemma");
        public FileInfo[] Backups => _root.GetFiles("*.recovery", SearchOption.AllDirectories);
        public string? NextPath { get; set; }
        public Task<string?> OpenAsync() => Task.FromResult(NextPath);
        public Task<string?> SaveAsync(string title) => Task.FromResult(NextPath);
        public SketchLibrary Library => new(_root.FullName);
        public MainWindow CreateWindow(string? path = null) => new(null, Library, this, path);

        public void Dispose()
        {
            foreach (var file in _root.GetFiles())
                file.Delete();
            foreach (var folder in _root.GetDirectories())
            {
                foreach (var file in folder.GetFiles())
                    file.Delete();
                folder.Delete();
            }
            _root.Delete();
        }
    }

    private static async Task Ready(MainWindow window)
    {
        for (int i = 0; i < 500 && window.FindControl<Border>("BusyShade")!.IsVisible; i++)
            await Task.Delay(10, TestContext.Current.CancellationToken);
        window.UpdateLayout();
        Assert.False(window.FindControl<Border>("BusyShade")!.IsVisible);
    }

    [AvaloniaFact]
    public async Task ReopenTheExampleMoveJustTheDiagramSaveAndStartANewWindow()
    {
        using var disk = new Workspace();
        File.Copy(Path.Combine(AppContext.BaseDirectory, "right-triangle.lemma"), disk.First);
        var window = disk.CreateWindow(disk.First);
        window.Show();
        await Ready(window);
        var view = window.FindControl<DrawingView>("Drawing")!;
        var sketch = Assert.IsType<DrawingViewModel>(view.DataContext);
        Assert.Equal(26, sketch.StrokeCount);
        var pad = view.FindControl<InkPad>("PenPad")!;
        Point At(int x, int y) => pad.TranslatePoint(new Point(x, y), window)!.Value;
        KeyStroke(window, PhysicalKey.V);
        Drag(window, At(70, 10), At(620, 10), At(620, 525), At(70, 525), At(70, 10));
        Assert.Equal(14, sketch.Editor.Selection.Count);
        Drag(window, At(360, 264), At(410, 274));
        Assert.Equal(new InkPoint(410, 274), sketch.Pad.Completed[0].Points[0]);
        Assert.Equal(new InkPoint(681, 298), sketch.Pad.Completed[^1].Points[0]);
        window.Close();
        window.UpdateLayout();
        Click(window, window.FindControl<Button>("SaveAllButton")!);
        await Ready(window);
        Assert.False(window.IsVisible);

        window = disk.CreateWindow(disk.First);
        window.Show();
        await Ready(window);
        var reopened = Assert.IsType<DrawingViewModel>(window.FindControl<DrawingView>("Drawing")!.DataContext);
        Assert.Equal(240, reopened.Pad.Completed[0].Radius);
        Assert.Equal(new InkPoint(410, 274), reopened.Pad.Completed[0].Points[0]);
        Assert.Equal(new InkPoint(681, 298), reopened.Pad.Completed[^1].Points[0]);
        Assert.False(reopened.IsDirty);
        window.Close();
    }

    [AvaloniaFact]
    public async Task SaveAsReopenFavoriteAndEditSavedObjects()
    {
        using var disk = new Workspace();
        var window = disk.CreateWindow();
        window.Show();
        var (view, sketch, pad) = OpenDrawing(window, "GridPaperButton");
        view.FindControl<TextBox>("SketchTitle")!.Text = "Exercise 12";
        Click(window, view.FindControl<ToggleButton>("FavoriteToggle")!);
        var at = pad.TranslatePoint(new Point(130, 120), window)!.Value;
        Drag(window, at, at + new Vector(130, 0));
        window.MouseWheel(at, new Vector(0, 1), RawInputModifiers.None);
        Assert.True(sketch.IsDirty);
        disk.NextPath = disk.First;
        Click(window, view.FindControl<Button>("SaveButton")!);
        await Ready(window);
        Assert.False(sketch.IsDirty);
        Assert.Equal("Exercise 12", LemmaFile.Read(disk.First).Title);
        disk.NextPath = disk.Second;
        Click(window, view.FindControl<Button>("SaveAsButton")!);
        await Ready(window);
        Assert.Equal(disk.Second, sketch.FilePath);
        KeyStroke(window, PhysicalKey.M);
        Tap(window, at + new Vector(20, 100));
        KeyStroke(window, PhysicalKey.S, RawInputModifiers.Control);
        await Ready(window);
        Assert.Single(LemmaFile.Read(disk.First).Strokes);
        Assert.Equal(2, LemmaFile.Read(disk.Second).Strokes.Count);
        window.Close();

        window = disk.CreateWindow();
        window.Show();
        Capture(window, "LEMMA_FILES_SCREENSHOT");
        Click(window, window.FindControl<Button>("FavoritesButton")!);
        ClickFirstSketch(window);
        await Ready(window);
        var drawing = window.FindControl<DrawingView>("Drawing")!;
        var restored = Assert.IsType<DrawingViewModel>(drawing.DataContext);
        Assert.Equal(2, restored.StrokeCount);
        Assert.Equal(StrokeKind.Highlighter, restored.Pad.Completed[1].Kind);
        Assert.Equal(sketch.View, restored.View);
        Assert.Equal(sketch.Title, restored.Title);
        Assert.True(restored.IsFavorite);
        Assert.False(restored.CanUndo);
        Assert.Equal(new SKColor(sketch.SelectedColor), PixelAt(window, at + new Vector(32, 0)));
        KeyStroke(window, PhysicalKey.A, RawInputModifiers.Control);
        KeyStroke(window, PhysicalKey.Delete);
        Assert.True(restored.IsDirty);
        KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
        Assert.False(restored.IsDirty);
        disk.NextPath = disk.First;
        KeyStroke(window, PhysicalKey.O, RawInputModifiers.Control);
        await Ready(window);
        Assert.Equal(1, Assert.IsType<DrawingViewModel>(drawing.DataContext).StrokeCount);
        window.Close();
    }

    [AvaloniaFact]
    public async Task RecoveryOpensAsACopyAndNeverOverwritesTheOriginal()
    {
        using var disk = new Workspace();
        var item = new DrawingViewModel(new(), PaperKind.Canvas, "Interrupted");
        item.Pad.Begin(new(3, 5), 0xFF112233);
        item.Pad.End();
        var stamp = LemmaFile.Save(disk.First, item.CaptureSketch(), null);
        item.Pad.Begin(new(10, 11), 0xFF112233);
        item.Pad.End();
        await disk.Library.CheckpointAsync(item);
        var backup = Assert.Single(disk.Backups).FullName;
        Assert.True(File.Exists(backup));

        var window = disk.CreateWindow();
        window.Show();
        ClickFirstSketch(window);
        await Ready(window);
        var drawing = window.FindControl<DrawingView>("Drawing")!;
        var recovered = Assert.IsType<DrawingViewModel>(drawing.DataContext);
        Assert.True(recovered.IsDirty);
        Assert.Null(recovered.FilePath);
        Assert.Equal(2, recovered.StrokeCount);
        disk.NextPath = disk.Second;
        KeyStroke(window, PhysicalKey.S, RawInputModifiers.Control);
        await Ready(window);
        Assert.False(File.Exists(backup));
        Assert.Equal(stamp, FileStamp.Read(disk.First));
        Assert.Equal(2, LemmaFile.Read(disk.Second).Strokes.Count);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ClosingChecksAllDrawingsAndCancellingAPickerKeepsThemOpen()
    {
        using var disk = new Workspace();
        var window = disk.CreateWindow();
        window.Show();
        var (view, first, pad) = OpenDrawing(window, "CanvasButton");
        Tap(window, pad.TranslatePoint(new Point(80, 80), window)!.Value);
        Click(window, view.FindControl<Button>("BackButton")!);
        var (_, second, _) = OpenDrawing(window, "BlankButton");
        Tap(window, pad.TranslatePoint(new Point(40, 100), window)!.Value);
        window.Close();
        window.UpdateLayout();
        Capture(window, "LEMMA_CLOSE_SCREENSHOT");
        Assert.True(window.FindControl<Border>("MessageShade")!.IsVisible);
        Click(window, window.FindControl<Button>("CancelButton")!);
        Assert.True(window.IsVisible);
        window.Close();
        Click(window, window.FindControl<Button>("SaveAllButton")!);
        await Ready(window);
        Assert.True(window.IsVisible);
        Assert.True(first.IsDirty && second.IsDirty);
        window.Close();
        Click(window, window.FindControl<Button>("DiscardButton")!);
        await Ready(window);
        Assert.False(window.IsVisible);
        Assert.Empty(disk.Backups);
    }

    [AvaloniaFact]
    public async Task UndoBackToTheSavedStateCleansAnOlderRecoveryCopyOnExit()
    {
        using var disk = new Workspace();
        var library = disk.Library;
        var window = new MainWindow(null, library, disk);
        window.Show();
        var (_, item, pad) = OpenDrawing(window, "CanvasButton");
        var at = pad.TranslatePoint(new Point(120, 100), window)!.Value;
        Tap(window, at);
        disk.NextPath = disk.First;
        KeyStroke(window, PhysicalKey.S, RawInputModifiers.Control);
        await Ready(window);
        Tap(window, at + new Vector(30, 0));
        await library.CheckpointAsync(item);
        Assert.Single(disk.Backups);
        KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
        Assert.False(item.IsDirty);
        window.Close();
        await Ready(window);
        Assert.False(window.IsVisible);
        Assert.Empty(disk.Backups);
        Assert.Single(LemmaFile.Read(disk.First).Strokes);
    }

    [AvaloniaFact]
    public async Task BrokenFileOrExternalChangeLeavesCurrentDrawingIntact()
    {
        using var disk = new Workspace();
        var window = disk.CreateWindow();
        window.Show();
        var (view, item, pad) = OpenDrawing(window, "CanvasButton");
        Tap(window, pad.TranslatePoint(new Point(80, 80), window)!.Value);
        disk.NextPath = disk.First;
        KeyStroke(window, PhysicalKey.S, RawInputModifiers.Control);
        await Ready(window);
        File.WriteAllText(disk.First, "changed externally");
        KeyStroke(window, PhysicalKey.S, RawInputModifiers.Control);
        await Ready(window);
        Assert.True(window.FindControl<Border>("MessageShade")!.IsVisible);
        Click(window, window.FindControl<Button>("CancelButton")!);
        Assert.Equal("changed externally", File.ReadAllText(disk.First));

        File.WriteAllText(disk.Second, "not a drawing");
        disk.NextPath = disk.Second;
        KeyStroke(window, PhysicalKey.O, RawInputModifiers.Control);
        await Ready(window);
        Assert.True(window.FindControl<Border>("MessageShade")!.IsVisible);
        Click(window, window.FindControl<Button>("CancelButton")!);
        Assert.Same(item, view.DataContext);
        Assert.Equal(1, item.StrokeCount);
        window.Close();
    }
}
