using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Controls;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Desktop.Views;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [AvaloniaFact]
    public async Task SwitchCopyAndCloseOneTabWithCancelSaveAndDiscard()
    {
        using var disk = new Workspace();
        var window = disk.CreateWindow();
        window.Show();
        var (view, first, pad) = OpenDrawing(window, "CanvasButton");
        var home = Assert.IsType<HomeViewModel>(window.DataContext);
        first.Title = "Exercise 11";
        first.CustomColor = 0xff27cade;
        var viewport = first.View = new Viewport(1.5, 23, 12);
        Tap(window, pad.TranslatePoint(new Point(230, 160), window)!.Value);
        void Ctrl(PhysicalKey key) => KeyStroke(window, key, RawInputModifiers.Control);
        Ctrl(PhysicalKey.A);
        Assert.True(first.HasSelection);
        Ctrl(PhysicalKey.C);
        Ctrl(PhysicalKey.N);
        var second = Assert.IsType<DrawingViewModel>(view.DataContext);
        Assert.NotSame(first, second);
        Ctrl(PhysicalKey.V);
        Assert.Equal(0xff27cadeu, Assert.Single(second.Pad.Completed).Color);
        Assert.True(second.HasSelection);
        Assert.Equal(2, home.Tabs.Count);
        Assert.True(first.HasSelection);
        Capture(window, "LEMMA_TABS_SCREENSHOT");
        Ctrl(PhysicalKey.Tab);
        Assert.Same(first, view.DataContext);
        Assert.True(first.HasSelection);
        Assert.Equal(viewport, first.View);
        Assert.Equal(0xff27cadeu, first.SelectedColor);
        KeyStroke(window, PhysicalKey.F11);
        Assert.True(view.FindControl<Border>("FloatingBar")!.IsEffectivelyVisible);
        Capture(window, "LEMMA_FOCUS_SCREENSHOT");
        KeyStroke(window, PhysicalKey.F11);
        Ctrl(PhysicalKey.W);
        Assert.True(window.FindControl<Border>("MessageShade")!.IsVisible);
        Click(window, window.FindControl<Button>("CancelButton")!);
        Assert.Equal(2, home.Tabs.Count);
        Ctrl(PhysicalKey.W);
        disk.NextPath = disk.First;
        Click(window, window.FindControl<Button>("SaveAllButton")!);
        await Ready(window);
        Assert.Same(second, view.DataContext);
        Assert.Single(home.Tabs);
        Assert.Equal(first.CustomColor, LemmaFile.Read(disk.First).CustomColor);
        Ctrl(PhysicalKey.W);
        Click(window, window.FindControl<Button>("DiscardButton")!);
        await Ready(window);
        Assert.Empty(home.Tabs);
        Assert.Single(home.Sketches);
        Assert.False(home.IsEditing);
        OpenFirstSketch(window);
        await Ready(window);
        Assert.Equal(0xff27cadeu, Assert.IsType<DrawingViewModel>(view.DataContext).SelectedColor);
        window.Close();
    }

    [AvaloniaFact]
    public void TextLabelsSurviveEditingRotationAndThePrintScreen()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, drawing, _) = OpenDrawing(window, "CanvasButton");
            drawing.CustomColor = 0xff22c8ad;
            KeyStroke(window, PhysicalKey.T, RawInputModifiers.Control);
            var input = view.FindControl<TextBox>("LabelInput")!;
            Assert.True(input.IsEffectivelyVisible);
            input.Text = "Задача 12\nS = ½ ab";
            Capture(window, "LEMMA_INSERT_SCREENSHOT");
            KeyStroke(window, PhysicalKey.Enter, RawInputModifiers.Control);
            Assert.Equal("Задача 12\nS = ½ ab", Assert.Single(drawing.Pad.Completed).Stamp?.Text);
            KeyStroke(window, PhysicalKey.R, RawInputModifiers.Control);
            var old = Assert.Single(drawing.Editor.Selection);
            Assert.True(old.Points[1].Y > old.Points[0].Y);
            KeyStroke(window, PhysicalKey.Enter);
            input.Text = "S = 6";
            Click(window, view.FindControl<Button>("ApplyLabel")!);
            var updated = Assert.Single(drawing.Editor.Selection);
            Assert.Equal("S = 6", updated.Stamp?.Text);
            Assert.True(updated.Points[1].Y > updated.Points[0].Y);
            KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Same(old, drawing.Pad.Completed[0]);
            KeyStroke(window, PhysicalKey.P, RawInputModifiers.Control);
            var print = window.FindControl<PrintView>("Print")!;
            Assert.True(print.IsEffectivelyVisible);
            Assert.False(view.IsEffectivelyVisible);
            var stage = print.FindControl<PrintStage>("Stage")!;
            Drag(window, stage.TranslatePoint(new Point(120, 115), window)!.Value,
                stage.TranslatePoint(new Point(610, 375), window)!.Value);
            Assert.Single(drawing.PrintFrames);
            KeyStroke(window, PhysicalKey.Escape);
            Assert.True(view.IsEffectivelyVisible);
            Assert.False(print.IsVisible);
            Click(window, view.FindControl<Button>("BackButton")!);
            Assert.False(view.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task SearchRunsCommandsAndKeyboardNavigationDoesNotDraw()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, drawing, _) = OpenDrawing(window, "CanvasButton");
            Click(window, window.FindControl<Button>("CommandButton")!);
            var search = window.FindControl<TextBox>("CommandSearch")!;
            Assert.True(search.IsFocused);
            search.Text = "insert text";
            await Task.Yield();
            KeyStroke(window, PhysicalKey.Enter);
            Assert.True(view.FindControl<TextBox>("LabelInput")!.IsEffectivelyVisible);
            KeyStroke(window, PhysicalKey.Escape);
            Assert.False(view.FindControl<TextBox>("LabelInput")!.IsEffectivelyVisible);
            Assert.Empty(drawing.Pad.Completed);
            KeyStroke(window, PhysicalKey.K, RawInputModifiers.Control);
            Assert.True(search.IsFocused);
            Capture(window, "LEMMA_COMMANDS_SCREENSHOT");
            KeyStroke(window, PhysicalKey.Escape);
            await window.Clipboard!.SetTextAsync("From clipboard");
            KeyStroke(window, PhysicalKey.V, RawInputModifiers.Control | RawInputModifiers.Shift);
            for (int i = 0; i < 50 && drawing.Pad.Count == 0; i++)
                await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.Equal("From clipboard", Assert.Single(drawing.Pad.Completed).Stamp!.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReassignAndResetShortcutsInSettings()
    {
        var window = new MainWindow { Width = 780, Height = 530 };
        try
        {
            window.Show();
            var (view, model, _) = OpenPenTest(window);
            Click(window, view.FindControl<Button>("EditKeysButton")!);
            var rows = view.FindControl<StackPanel>("KeyRows")!;
            Click(window, rows.Children[1]);
            Capture(window, "LEMMA_SHORTCUTS_SCREENSHOT");
            KeyStroke(window, PhysicalKey.P);
            Assert.Equal("EPVHDLCM", model.Preferences.ToolKeys);
            KeyStroke(window, PhysicalKey.Escape);
            Click(window, view.FindControl<Button>("BackButton")!);
            var (_, sketch, _) = OpenDrawing(window, "CanvasButton");
            KeyStroke(window, PhysicalKey.P);
            Assert.Equal(DrawingTool.Eraser, sketch.Tool);
            KeyStroke(window, PhysicalKey.E);
            Assert.Equal(DrawingTool.Pen, sketch.Tool);
        }
        finally { window.Close(); }
    }
}
