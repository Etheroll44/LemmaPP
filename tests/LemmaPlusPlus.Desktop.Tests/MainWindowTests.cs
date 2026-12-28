using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Controls;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Desktop.Views;
using SkiaSharp;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [AvaloniaFact]
    public void WindowStartsAtHomeAndSettingsOpensThePenTest()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var home = Assert.IsType<HomeViewModel>(window.DataContext);
            Assert.Equal(home.Version, window.Title);
            Assert.StartsWith("Lemma ", home.Version);
            Assert.DoesNotContain("+", home.Version);
            Assert.DoesNotContain("-beta", home.Version);
            Assert.NotNull(window.Icon);
            Assert.False(window.FindControl<DrawingView>("Drawing")!.IsEffectivelyVisible);
            Assert.True(window.FindControl<Button>("CanvasButton")!.IsEffectivelyVisible);
            Capture(window, "LEMMA_SCREENSHOT");

            var (view, model, pad) = OpenPenTest(window);
            Assert.True(model.IsTest);
            Assert.True(pad.ShowGrid);
            Assert.True(view.FindControl<StackPanel>("Hint")!.IsEffectivelyVisible);
            Assert.False(view.FindControl<Button>("ClearButton")!.IsEnabled);
            Capture(window, "LEMMA_PEN_SCREENSHOT");

            Click(window, view.FindControl<Button>("BackButton")!);
            Assert.False(view.IsEffectivelyVisible);
            Assert.Empty(window.FindControl<ItemsControl>("RecentList")!.Items);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MouseDrawsWithoutPenChannelsAndClearRestoresAnEmptyPad()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, model, pad) = OpenPenTest(window);
            var start = pad.TranslatePoint(new Point(80, 80), window)!.Value;
            var end = start + new Vector(40, 0);
            window.MouseMove(start);
            Assert.Equal("Mouse", model.Device);
            Assert.Equal(0, model.StrokeCount);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            Assert.Equal("Down", model.Contact);
            Assert.Equal("—", model.PressureText);
            Assert.Equal("—", model.TiltX);
            window.MouseUp(end, MouseButton.Left);

            Assert.Equal(1, model.StrokeCount);
            Assert.Equal("Up", model.Contact);
            Assert.False(view.FindControl<StackPanel>("Hint")!.IsVisible);
            Assert.Equal(new SKColor(model.SelectedColor), PixelAt(window, start + new Vector(20, 0)));

            Click(window, view.FindControl<Button>("ClearButton")!);
            Assert.False(model.HasInk);
            Assert.True(view.FindControl<StackPanel>("Hint")!.IsVisible);
            Assert.NotEqual(new SKColor(model.SelectedColor), PixelAt(window, start + new Vector(20, 0)));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SwitchingGridAndColorKeepsEarlierInkIntact()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, model, pad) = OpenPenTest(window);
            var first = pad.TranslatePoint(new Point(80, 80), window)!.Value;
            var second = first + new Vector(25, 0);
            var initialColor = model.SelectedColor;
            Tap(window, first);

            Click(window, view.FindControl<ToggleButton>("GridToggle")!);
            Assert.False(pad.ShowGrid);
            var palette = view.FindControl<ListBox>("Palette")!;
            Click(window, palette.ContainerFromIndex(2)!);
            Assert.Equal(2, model.SelectedIndex);
            Tap(window, second);

            Assert.Equal(2, model.StrokeCount);
            Assert.NotEqual(initialColor, model.SelectedColor);
            Assert.Equal(new SKColor(initialColor), PixelAt(window, first));
            Assert.Equal(new SKColor(model.SelectedColor), PixelAt(window, second));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SyntheticPenReportsPressureAndTiltAndLosesCaptureSafely()
    {
        var window = new MainWindow();
        using var pen = new Pointer(42, PointerType.Pen, true);
        try
        {
            window.Show();
            var (_, model, pad) = OpenPenTest(window);
            var start = pad.TranslatePoint(new Point(120, 100), window)!.Value;
            var tip = new PointerPointProperties(RawInputModifiers.LeftMouseButton,
                PointerUpdateKind.LeftButtonPressed, twist: 0, pressure: 0.75f, xTilt: 12, yTilt: 5);
            pad.RaiseEvent(new PointerPressedEventArgs(pad, pen, window, start, 1, tip, KeyModifiers.None, 1));

            Assert.Same(pad, pen.Captured);
            Assert.Equal("Pen", model.Device);
            Assert.Equal("75%", model.PressureText);
            Assert.Equal("12°", model.TiltX);
            Assert.Equal("5°", model.TiltY);
            Assert.Equal(new SKColor(model.SelectedColor), PixelAt(window, start));

            pen.Capture(null);
            Assert.Equal("Idle", model.Contact);
            Assert.Equal(0, model.Pressure);
            Tap(window, start + new Vector(50, 0));
            Assert.Equal(2, model.StrokeCount);
            Assert.NotEqual(new SKColor(model.SelectedColor), PixelAt(window, start + new Vector(25, 0)));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TouchAndSecondaryMouseButtonLeaveThePadBlank()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (_, model, pad) = OpenPenTest(window);
            var start = pad.TranslatePoint(new Point(80, 80), window)!.Value;
            using var touch = window.TouchBegin(start);
            window.TouchEnd(touch, start);
            window.MouseDown(start, MouseButton.Right);
            window.MouseUp(start, MouseButton.Right);
            Assert.False(model.HasInk);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("CanvasButton", false, true)]
    [InlineData("BlankButton", true, false)]
    [InlineData("GridPaperButton", true, true)]
    [InlineData("DarkGridButton", false, true)]
    public void PaperTemplatesOpenWithTheChosenBackground(string button, bool light, bool grid)
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (_, model, pad) = OpenDrawing(window, button);
            Assert.False(model.IsTest);
            Assert.Equal(light, model.IsLight);
            Assert.Equal(grid, pad.ShowGrid);
            var point = pad.TranslatePoint(new Point(80, 80), window)!.Value;
            Assert.Equal(light, PixelAt(window, point).Red > 128);

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.True(window.FindControl<Button>("CanvasButton")!.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void PenOnlyPreventsMouseInkInTheTestAndInNewSketches()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (settings, test, testPad) = OpenPenTest(window);
            Click(window, settings.FindControl<ToggleSwitch>("PenOnlyToggle")!);
            Click(window, settings.FindControl<ToggleSwitch>("PressureToggle")!);
            Assert.True(test.Preferences.PenOnly);
            Assert.False(test.Preferences.UsePressure);
            Tap(window, testPad.TranslatePoint(new Point(120, 100), window)!.Value);
            Assert.False(test.HasInk);
            Click(window, settings.FindControl<Button>("BackButton")!);

            var (_, sketch, pad) = OpenDrawing(window, "CanvasButton");
            Assert.False(sketch.Preferences.UsePressure);
            Tap(window, pad.TranslatePoint(new Point(120, 100), window)!.Value);
            Assert.False(sketch.HasInk);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ReopeningASketchRestoresItsInkAndKeepsPenTestsSeparate()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, sketch, pad) = OpenDrawing(window, "CanvasButton");
            var start = pad.TranslatePoint(new Point(80, 80), window)!.Value;
            var end = start + new Vector(48, 0);
            var ink = new SKColor(sketch.SelectedColor);
            window.MouseMove(start);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left);
            Click(window, view.FindControl<Button>("BackButton")!);

            var (settings, test, testPad) = OpenPenTest(window);
            Assert.False(test.HasInk);
            Tap(window, testPad.TranslatePoint(new Point(80, 130), window)!.Value);
            Click(window, settings.FindControl<Button>("BackButton")!);
            Assert.Single(window.FindControl<ItemsControl>("RecentList")!.Items);

            OpenFirstSketch(window);
            Assert.Equal(ink, PixelAt(window, start + new Vector(24, 0)));
            Assert.NotEqual(ink, PixelAt(window, start + new Vector(0, 50)));
            Click(window, view.FindControl<Button>("BackButton")!);
            var (_, reopenedTest, _) = OpenPenTest(window);
            Assert.Equal(1, reopenedTest.StrokeCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SketchRemembersItsNamePaletteAndGridAcrossNavigation()
    {
        var window = new MainWindow { Width = 780, Height = 530 };
        try
        {
            window.Show();
            Capture(window, "LEMMA_COMPACT_SCREENSHOT");
            var (view, sketch, _) = OpenDrawing(window, "GridPaperButton");
            var title = view.FindControl<TextBox>("SketchTitle")!;
            var palette = view.FindControl<ListBox>("Palette")!;
            title.Text = "  Exercise 4  ";
            Click(window, palette.ContainerFromIndex(2)!);
            Click(window, view.FindControl<ToggleButton>("GridToggle")!);
            Assert.Equal(2, sketch.SelectedIndex);
            Assert.False(sketch.ShowGrid);
            Click(window, view.FindControl<Button>("BackButton")!);
            Assert.Equal("Exercise 4", sketch.Title);
            OpenFirstSketch(window);
            Assert.Same(sketch, view.DataContext);
            Assert.Equal("Exercise 4", title.Text);
            Assert.Equal(2, palette.SelectedIndex);
            Assert.False(view.FindControl<InkPad>("PenPad")!.ShowGrid);
            Capture(window, "LEMMA_SKETCH_SCREENSHOT");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void KeyboardCanOpenSettingsAndCreateACanvas()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var drawing = window.FindControl<DrawingView>("Drawing")!;
            window.KeyPressQwerty(PhysicalKey.Comma, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.Comma, RawInputModifiers.Control);
            window.UpdateLayout();
            var pane = window.FindControl<SettingsView>("SettingsPane")!;
            Assert.True(pane.IsEffectivelyVisible);
            Assert.True(Assert.IsType<DrawingViewModel>(pane.DataContext).IsTest);
            Assert.True(window.FindControl<Grid>("HomeScreen")!.IsEffectivelyVisible);
            Click(window, pane.FindControl<Button>("BackButton")!);
            window.KeyPressQwerty(PhysicalKey.N, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.N, RawInputModifiers.Control);
            window.UpdateLayout();
            var sketch = Assert.IsType<DrawingViewModel>(drawing.DataContext);
            Assert.False(sketch.IsTest);
            Assert.Equal(PaperKind.Canvas, sketch.Kind);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void FavoritesFilterDoesNotDeleteSketches()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, sketch, _) = OpenDrawing(window, "DarkGridButton");
            Click(window, view.FindControl<ToggleButton>("FavoriteToggle")!);
            Assert.True(sketch.IsFavorite);
            Click(window, view.FindControl<Button>("BackButton")!);
            OpenDrawing(window, "BlankButton");
            Click(window, view.FindControl<Button>("BackButton")!);
            var list = window.FindControl<ItemsControl>("RecentList")!;
            Assert.Equal(2, list.ItemCount);
            Capture(window, "LEMMA_RECENT_SCREENSHOT");

            Click(window, window.FindControl<Button>("FavoritesButton")!);
            Assert.Single(list.Items);
            OpenFirstSketch(window);
            Assert.True(Assert.IsType<DrawingViewModel>(view.DataContext).IsFavorite);
            Click(window, view.FindControl<ToggleButton>("FavoriteToggle")!);
            Click(window, view.FindControl<Button>("BackButton")!);
            Assert.Empty(list.Items);
            Click(window, window.FindControl<Button>("HomeButton")!);
            Assert.Equal(2, list.ItemCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void WheelPanAndResetKeepInkInDocumentSpace()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, model, pad) = OpenDrawing(window, "CanvasButton");
            view.FindControl<Slider>("WidthSlider")!.Value = 7;
            var at = pad.TranslatePoint(new Point(120, 80), window)!.Value;
            Tap(window, at);
            Assert.Equal(7, model.Pad.Completed[0].Width);
            window.MouseWheel(at, new Vector(0, 2), RawInputModifiers.None);
            Assert.True(model.View.Zoom > 1);
            Assert.Equal(new SKColor(model.SelectedColor), PixelAt(window, at));
            var moved = at + new Vector(60, 50);
            window.MouseDown(at, MouseButton.Middle);
            window.MouseMove(moved, RawInputModifiers.MiddleMouseButton);
            window.MouseUp(moved, MouseButton.Middle);
            Assert.Equal(1, model.StrokeCount);
            Assert.Equal(new SKColor(model.SelectedColor), PixelAt(window, moved));
            Assert.NotEqual(new SKColor(model.SelectedColor), PixelAt(window, at));

            window.KeyPressQwerty(PhysicalKey.Digit0, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.Digit0, RawInputModifiers.Control);
            Assert.Equal(1, model.View.Zoom);
            Assert.Equal(new SKColor(model.SelectedColor), PixelAt(window, at));
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(moved, MouseButton.Left);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            Assert.Single(model.Pad.Completed);
            Assert.Equal(new SKColor(model.SelectedColor), PixelAt(window, moved));
            Click(window, view.FindControl<Button>("FitButton")!);
            var center = pad.TranslatePoint(new Rect(pad.Bounds.Size).Center, window)!.Value;
            Assert.Equal(new SKColor(model.SelectedColor), PixelAt(window, center));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void EditGeometryWithToolbarAndKeyboardAtMinimumWindowSize()
    {
        var window = new MainWindow { Width = 780, Height = 530 };
        try
        {
            window.Show();
            var (view, sketch, pad) = OpenDrawing(window, "DarkGridButton");
            Point At(int x, int y) => pad.TranslatePoint(new Point(x, y), window)!.Value;
            var tools = view.FindControl<ListBox>("Tools")!;
            Click(window, view.FindControl<ToggleButton>("SnapToggle")!);
            Click(window, tools.ContainerFromIndex((int)DrawingTool.Segment)!);
            Assert.Equal(DrawingTool.Segment, sketch.Tool);
            Drag(window, At(70, 92), At(170, 95));
            Assert.Equal(new InkPoint(72, 96), sketch.Pad.Completed[0].Points[0]);
            Assert.Equal(new InkPoint(168, 96), sketch.Pad.Completed[0].Points[1]);
            var ink = new SKColor(sketch.SelectedColor);
            Assert.Equal(ink, PixelAt(window, At(100, 96)));
            Click(window, tools.ContainerFromIndex((int)DrawingTool.Circle)!);
            Drag(window, At(240, 168), At(288, 168));
            Assert.Equal(ink, PixelAt(window, At(240, 120)));
            Assert.NotEqual(ink, PixelAt(window, At(240, 168)));
            Click(window, tools.ContainerFromIndex((int)DrawingTool.Select)!);
            Drag(window, At(100, 96), At(100, 196));
            Assert.True(sketch.HasSelection);
            Assert.Equal(ink, PixelAt(window, At(100, 196)));
            Assert.NotEqual(ink, PixelAt(window, At(100, 96)));
            Capture(window, "LEMMA_SMALL_SCREENSHOT");
            Click(window, view.FindControl<Button>("DuplicateButton")!);
            Assert.Equal(3, sketch.StrokeCount);
            Click(window, view.FindControl<Button>("DeleteButton")!);
            Assert.Equal(2, sketch.StrokeCount);
            Click(window, view.FindControl<Button>("UndoButton")!);
            Assert.Equal(3, sketch.StrokeCount);
            Click(window, view.FindControl<Button>("RedoButton")!);
            Assert.Equal(2, sketch.StrokeCount);
            Click(window, tools.ContainerFromIndex((int)DrawingTool.Eraser)!);
            Drag(window, At(104, 60), At(104, 300));
            Assert.Single(sketch.Pad.Completed);
            Assert.NotEqual(ink, PixelAt(window, At(100, 196)));

            KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Equal(ink, PixelAt(window, At(100, 196)));
            KeyStroke(window, PhysicalKey.A, RawInputModifiers.Control);
            Assert.Equal(2, sketch.Editor.Selection.Count);
            KeyStroke(window, PhysicalKey.Delete);
            Assert.Empty(sketch.Pad.Completed);
            KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Equal(2, sketch.StrokeCount);
            Click(window, view.FindControl<Button>("ClearButton")!);
            Assert.Empty(sketch.Pad.Completed);
            Click(window, view.FindControl<Button>("UndoButton")!);
            Assert.Equal(2, sketch.StrokeCount);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Drag(Window window, Point start, params Point[] points)
    {
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left);
        foreach (var point in points)
            window.MouseMove(point, RawInputModifiers.LeftMouseButton);
        window.MouseUp(points[^1], MouseButton.Left);
    }

    private static void KeyStroke(Window window, PhysicalKey key, RawInputModifiers mods = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, mods);
        window.KeyReleaseQwerty(key, mods);
        window.UpdateLayout();
    }

    [AvaloniaFact]
    public void ConstructARightTriangleAndItsCircumcircleThenWriteWithoutSnapping()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, sketch, pad) = OpenDrawing(window, "CanvasButton");
            view.FindControl<TextBox>("SketchTitle")!.Text = "Right triangle";
            var palette = view.FindControl<ListBox>("Palette")!;
            void Color(int index) => Click(window, palette.ContainerFromIndex(index)!);
            Point At(int x, int y) => pad.TranslatePoint(new Point(x, y), window)!.Value;
            void Line(int ax, int ay, int bx, int by) => Drag(window, At(ax, ay), At(bx, by));
            Click(window, view.FindControl<ToggleButton>("SnapToggle")!);
            KeyStroke(window, PhysicalKey.C);
            Line(360, 264, 168, 120);
            KeyStroke(window, PhysicalKey.L);
            Color(1);
            Line(168, 120, 168, 408);
            Line(168, 408, 552, 408);
            Line(552, 408, 168, 120);
            Color(2);
            Line(168, 384, 192, 384);
            Line(192, 384, 192, 408);
            KeyStroke(window, PhysicalKey.D);
            foreach (var vertex in new[] { At(360, 264), At(168, 120), At(168, 408), At(552, 408) })
                Tap(window, vertex);
            Assert.Equal(10, sketch.StrokeCount);
            Assert.Equal(240, sketch.Pad.Completed[0].Radius);
            Assert.Equal(StrokeKind.Point, sketch.Pad.Completed[9].Kind);

            KeyStroke(window, PhysicalKey.P);
            void Write(int x, int y, double scale, params int[] coords)
            {
                var points = Enumerable.Range(0, coords.Length / 2)
                    .Select(i => At(x + (int)(coords[2 * i] * scale), y + (int)(coords[2 * i + 1] * scale))).ToArray();
                Drag(window, points[0], points[1..]);
            }
            void Three(int x, int y, double s) => Write(x, y, s, 0,4, 5,1, 13,0, 17,3, 16,7, 7,14, 15,13, 19,16, 18,23, 12,29, 5,30, 0,27);
            void Four(int x, int y, double s)
            {
                Write(x, y, s, 9,0, 0,18, 19,17);
                Write(x, y, s, 16,4, 12,31);
            }
            void Five(int x, int y, double s) => Write(x, y, s, 20,0, 5,1, 2,14, 9,11, 16,12, 19,17, 16,25, 10,30, 4,30, 0,27);
            void Square(int x) => Write(x, 201, 0.6, 1,6, 7,1, 14,0, 18,4, 16,10, 0,28, 19,26);

            Three(134, 246, 1);
            Four(344, 428, 1);
            Five(375, 221, 1);
            Color(1);
            Three(684, 213, 1.6);
            Square(723);
            Line(759, 236, 788, 235);
            Line(775, 221, 772, 250);
            Four(819, 213, 1.6);
            Square(860);
            Line(899, 230, 930, 229);
            Line(898, 244, 929, 242);
            Color(2);
            Five(957, 213, 1.6);
            Square(997);
            Write(681, 291, 1, 0,7, 92,2, 231,0, 336,3);
            Assert.Equal(new InkPoint(681, 298), sketch.Pad.Completed[^1].Points[0]);
            Capture(window, "LEMMA_EDITOR_SCREENSHOT");
            if (Environment.GetEnvironmentVariable("LEMMA_SAMPLE_DIRECTORY") is { Length: > 0 } directory)
            {
                string path = Path.Combine(directory, "right-triangle.lemma");
                LemmaFile.Save(path, sketch.CaptureSketch(), FileStamp.Read(path));
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SettingsSurviveRestartButInkAndNamesDoNot()
    {
        var root = Directory.CreateTempSubdirectory("lemma-settings-");
        string path = Path.Combine(root.FullName, "settings.json");
        var store = new SettingsStore(path);
        var window = new MainWindow(store);
        try
        {
            window.Show();
            var (settings, _, pad) = OpenPenTest(window);
            Click(window, settings.FindControl<TabItem>("InkTab")!);
            settings.FindControl<Slider>("SmoothingSlider")!.Value = 0.4;
            settings.FindControl<Slider>("CurveSlider")!.Value = 1.5;
            Click(window, settings.FindControl<ToggleSwitch>("BarrelToggle")!);
            Capture(window, "LEMMA_INK_SCREENSHOT");
            Click(window, settings.FindControl<TabItem>("PenTab")!);
            window.UpdateLayout();
            Click(window, settings.FindControl<ToggleSwitch>("PressureToggle")!);
            settings.FindControl<Slider>("WidthSlider")!.Value = 6;
            Click(window, settings.FindControl<ListBox>("Palette")!.ContainerFromIndex(2)!);
            Click(window, settings.FindControl<ToggleButton>("GridToggle")!);
            Tap(window, pad.TranslatePoint(new Point(230, 160), window)!.Value);
            Assert.True(pad.IsEffectivelyVisible);
            Click(window, settings.FindControl<TabItem>("WorkspaceTab")!);
            settings.FindControl<Slider>("SpacingSlider")!.Value = 32;
            Click(window, settings.FindControl<ToggleSwitch>("ReverseZoomToggle")!);
            Click(window, settings.FindControl<ToggleSwitch>("SnapEnabledToggle")!);
            Click(window, settings.FindControl<ToggleSwitch>("SnapGridToggle")!);
            Capture(window, "LEMMA_OPTIONS_SCREENSHOT");
            Click(window, settings.FindControl<Button>("BackButton")!);
            Assert.True(File.Exists(path));
            var (view, sketch, _) = OpenDrawing(window, "CanvasButton");
            Assert.Equal(2, sketch.SelectedIndex);
            Assert.False(sketch.ShowGrid);
            view.FindControl<TextBox>("SketchTitle")!.Text = "Private lesson";
            view.FindControl<Slider>("WidthSlider")!.Value = 8;
            window.Close();
            var saved = File.ReadAllText(path);
            Assert.DoesNotContain("Private lesson", saved);
            Assert.DoesNotContain("Points", saved);
            Assert.DoesNotContain("HintText", saved);

            window = new MainWindow(store);
            window.Show();
            Assert.Empty(window.FindControl<ItemsControl>("RecentList")!.Items);
            var (restored, test, _) = OpenPenTest(window);
            Assert.False(test.HasInk);
            Assert.False(test.ShowGrid);
            Assert.Equal(2, test.SelectedIndex);
            Assert.Equal(8, test.Preferences.Width);
            Assert.Equal(32, test.Preferences.GridSpacing);
            Assert.False(test.Preferences.UsePressure);
            Assert.True(test.Preferences.Snap);
            Assert.False(test.Preferences.SnapGrid);
            Assert.True(test.Preferences.ReverseZoom);
            Assert.Equal(0.4, test.Preferences.Smoothing, 5);
            Assert.Equal(1.5, test.Preferences.PressureCurve, 5);
            Assert.True(test.Preferences.BarrelEraser);
            Click(window, restored.FindControl<TabItem>("WorkspaceTab")!);
            Click(window, restored.FindControl<Button>("DefaultsButton")!);
            Assert.True(test.ShowGrid);
            Assert.Equal(0, test.SelectedIndex);
            Assert.Equal(3.5, test.Preferences.Width);
            Assert.False(test.Preferences.ReverseZoom);
            Assert.Equal(0, test.Preferences.Smoothing);
            Assert.Equal(1, test.Preferences.PressureCurve);
            Assert.False(test.Preferences.BarrelEraser);
            Assert.True(test.Preferences.UsePressure);
        }
        finally
        {
            window.Close();
            File.Delete(path);
            root.Delete();
        }
    }

    [Fact]
    public void CorruptOrOutOfRangePreferencesAreSafe()
    {
        var root = Directory.CreateTempSubdirectory("lemma-settings-");
        string path = Path.Combine(root.FullName, "settings.json");
        var store = new SettingsStore(path);
        try
        {
            File.WriteAllText(path, "{");
            Assert.Equal(24, store.Load(out bool failed).GridSpacing);
            Assert.True(failed);
            File.WriteAllText(path, """{"DefaultInk":200,"GridSpacing":0,"Width":-9,"PenOnly":true}""");
            var prefs = store.Load(out failed);
            Assert.False(failed);
            Assert.Equal(0, prefs.DefaultInk);
            Assert.Equal(24, prefs.GridSpacing);
            Assert.Equal(3.5, prefs.Width);
            Assert.True(prefs.PenOnly);
            Assert.False(new SettingsStore(root.FullName).TrySave(prefs));
        }
        finally
        {
            File.Delete(path);
            root.Delete();
        }
    }

    [AvaloniaFact]
    public void PressureCurveAndBarrelEraserOnlyAffectNewPenGestures()
    {
        var window = new MainWindow();
        using var pen = new Pointer(42, PointerType.Pen, true);
        try
        {
            window.Show();
            var (_, sketch, pad) = OpenDrawing(window, "CanvasButton");
            sketch.Preferences.BarrelEraser = true;
            sketch.Preferences.PressureCurve = 2;
            var at = pad.TranslatePoint(new Point(100, 100), window)!.Value;
            void Stroke(RawInputModifiers buttons)
            {
                var down = new PointerPointProperties(buttons | RawInputModifiers.LeftMouseButton,
                    PointerUpdateKind.LeftButtonPressed, 0, 0.5f, 0, 0);
                pad.RaiseEvent(new PointerPressedEventArgs(pad, pen, window, at, 1, down, KeyModifiers.None, 1));
                pad.RaiseEvent(new PointerReleasedEventArgs(pad, pen, window, at, 2,
                    new PointerPointProperties(buttons, PointerUpdateKind.LeftButtonReleased),
                    KeyModifiers.None, MouseButton.Left));
            }
            Stroke(RawInputModifiers.None);
            Assert.Equal(0.25f, Assert.Single(sketch.Pad.Completed).Points[0].Pressure);
            Stroke(RawInputModifiers.PenBarrelButton);
            Assert.Empty(sketch.Pad.Completed);
            Assert.Equal(DrawingTool.Pen, sketch.Tool);
            Stroke(RawInputModifiers.None);
            Assert.Single(sketch.Pad.Completed);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SyntheticPenKeepsItsSamplesAndWidthOnADenseCanvas()
    {
        var window = new MainWindow();
        using var pen = new Pointer(71, PointerType.Pen, true);
        try
        {
            window.Show();
            var (_, sketch, pad) = OpenDrawing(window, "CanvasButton");
            for (int i = 0; i < 2000; i++)
            {
                int x = i % 40 * 24;
                int y = i / 40 * 8 + 130;
                sketch.Pad.Begin(new(x, y, 0), 0xFFB398FF);
                for (int j = 1; j < 24; j++)
                    sketch.Pad.Move(new(x + j, y + j % 3, j / 24f));
                sketch.Pad.End();
            }

            var start = pad.TranslatePoint(new Point(120, 80), window)!.Value;
            var tip = new PointerPointProperties(RawInputModifiers.LeftMouseButton,
                PointerUpdateKind.LeftButtonPressed, 0, 0.1f, 0, 0);
            pad.RaiseEvent(new PointerPressedEventArgs(pad, pen, window, start, 1, tip, KeyModifiers.None, 1));
            Assert.Equal(2001, sketch.StrokeCount);
            // A 2.2-pixel tap covers the central pixel only partially with antialiasing.
            Assert.True(PixelAt(window, start).Blue > 180);
            for (int i = 1; i <= 256; i++)
            {
                var props = new PointerPointProperties(RawInputModifiers.LeftMouseButton,
                    PointerUpdateKind.Other, 0, i / 256f, 0, 0);
                pad.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, pad, pen, window,
                    start + new Vector(i, 0), (ulong)i + 1, props, KeyModifiers.None));
            }
            var end = start + new Vector(256, 0);
            Assert.Equal(new SKColor(sketch.SelectedColor), PixelAt(window, end + new Vector(-10, 2)));
            Assert.NotEqual(new SKColor(sketch.SelectedColor), PixelAt(window, start + new Vector(10, 3)));
            pad.RaiseEvent(new PointerReleasedEventArgs(pad, pen, window, end, 259,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
                KeyModifiers.None, MouseButton.Left));
            Assert.Null(pen.Captured);
            Assert.False(sketch.Pad.IsDrawing);
            Assert.Equal(2001, sketch.Pad.Completed.Count);
            var last = sketch.Pad.Completed[^1];
            Assert.Equal(0.1f, last.Points[0].Pressure);
            Assert.Equal(1f, last.Points[256].Pressure);
            Assert.Equal(376, last.Points[256].X);
        }
        finally
        {
            window.Close();
        }
    }

    private static (SettingsView, DrawingViewModel, InkPad) OpenPenTest(MainWindow window)
    {
        Click(window, window.FindControl<Button>("SettingsButton")!);
        var pane = window.FindControl<SettingsView>("SettingsPane")!;
        Assert.True(pane.IsEffectivelyVisible);
        Click(window, pane.FindControl<TabItem>("PenTab")!);
        return (pane, Assert.IsType<DrawingViewModel>(pane.DataContext), pane.FindControl<InkPad>("PenPad")!);
    }

    private static (DrawingView, DrawingViewModel, InkPad) OpenDrawing(MainWindow window, string buttonName)
    {
        Click(window, window.FindControl<Button>(buttonName)!);
        var view = window.FindControl<DrawingView>("Drawing")!;
        Assert.True(view.IsEffectivelyVisible);
        return (view, Assert.IsType<DrawingViewModel>(view.DataContext), view.FindControl<InkPad>("PenPad")!);
    }

    private static void OpenFirstSketch(MainWindow window)
    {
        ClickFirstSketch(window);
        Assert.True(window.FindControl<DrawingView>("Drawing")!.IsEffectivelyVisible);
    }

    private static void ClickFirstSketch(MainWindow window)
    {
        var list = window.FindControl<ItemsControl>("RecentList")!;
        var row = list.ContainerFromIndex(0)!;
        var open = row.GetVisualDescendants().OfType<Button>().First(button => button is not ToggleButton);
        Click(window, open);
    }

    private static void Capture(Window window, string variable)
    {
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable(variable) is { Length: > 0 } path)
            frame.Save(path, PngBitmapEncoderOptions.Default);
    }

    private static void Click(Window window, Control control)
    {
        window.UpdateLayout();
        Tap(window, control.TranslatePoint(new Rect(control.Bounds.Size).Center, window)!.Value);
        window.UpdateLayout();
    }

    private static void Tap(Window window, Point position)
    {
        window.MouseMove(position);
        window.MouseDown(position, MouseButton.Left);
        window.MouseUp(position, MouseButton.Left);
    }

    private static SKColor PixelAt(Window window, Point point)
    {
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SKBitmap.Decode(stream);
        return bitmap.GetPixel((int)point.X, (int)point.Y);
    }
}
