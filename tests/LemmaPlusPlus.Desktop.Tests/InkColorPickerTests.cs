using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Desktop.Views;
using SkiaSharp;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [AvaloniaFact]
    public void InkColorPickerTests_PreviewValidatesRgbHexAndOnlyAppliesToCurrentSketch()
    {
        var preferences = new WorkspacePreferences { DefaultInk = 2 };
        var note = new DrawingViewModel(preferences, PaperKind.Canvas, "First");
        var another = new DrawingViewModel(preferences, PaperKind.Blank, "Second");
        var picker = new InkColorPicker { DataContext = note, VerticalAlignment = VerticalAlignment.Top };
        var window = new Window { Width = 780, Height = 530, Content = picker };
        try
        {
            window.Show();
            Click(window, picker.FindControl<Button>("Trigger")!);
            Assert.True(picker.IsOpen);
            var hex = picker.FindControl<TextBox>("HexBox")!;
            var red = picker.FindControl<TextBox>("RedBox")!;
            var green = picker.FindControl<Slider>("Green")!;
            var blue = picker.FindControl<TextBox>("BlueBox")!;
            var apply = picker.FindControl<Button>("Apply")!;
            hex.Text = "#abCDxy";
            Assert.False(apply.IsEnabled);
            KeyStroke(window, PhysicalKey.Enter);
            Assert.True(picker.IsOpen);
            hex.Text = "abCD00";
            Assert.Equal("171", red.Text);
            Assert.Equal(205, green.Value);
            Assert.Equal("0", blue.Text);
            green.Value = 40;
            Assert.Equal("#AB2800", hex.Text);
            red.Text = "256";
            Assert.False(apply.IsEnabled);
            red.Text = "0";
            blue.Text = "255";
            Assert.Equal("#0028FF", hex.Text);
            Assert.True(apply.IsEnabled);
            Assert.Null(note.CustomColor);
            Click(window, picker.FindControl<Button>("Cancel")!);
            Assert.False(picker.IsOpen);
            Assert.Null(note.CustomColor);
            Assert.Empty(preferences.RecentColors);

            picker.OpenPicker();
            hex.Text = "#fA307A";
            KeyStroke(window, PhysicalKey.Enter);
            Assert.False(picker.IsOpen);
            Assert.Equal(0xFFFA307Au, note.SelectedColor);
            Assert.Equal(-1, note.PaletteIndex);
            Assert.Equal(0xFFFA307Au, Assert.Single(preferences.RecentColors));
            Assert.Null(preferences.DefaultCustomColor);

            picker.OpenPicker();
            hex.Text = "#ffffff";
            picker.DataContext = another;
            Assert.False(picker.IsOpen);
            Assert.Null(another.CustomColor);
            Assert.Equal(0xFFFA307Au, note.SelectedColor);
            picker.OpenPicker();
            window.UpdateLayout();
            using var frame = window.CaptureRenderedFrame();
            Click(window, picker.FindControl<StackPanel>("Swatches")!.Children[0]);
            Assert.Equal("#FA307A", hex.Text);
            KeyStroke(window, PhysicalKey.Escape);
            Assert.False(picker.IsOpen);
            Assert.Null(another.CustomColor);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InkColorPickerTests_HueAndToneAllowKeyboardAndPointerInputAtMinimumWindowSize()
    {
        var preferences = new WorkspacePreferences();
        for (uint i = 0; i < 8; i++)
            preferences.RememberColor(0xFFC12896 + i * 0x126232);
        var note = new DrawingViewModel(preferences, PaperKind.Canvas, "Test");
        var picker = new InkColorPicker { DataContext = note, VerticalAlignment = VerticalAlignment.Top };
        var window = new Window { Width = 780, Height = 530, Content = picker };
        try
        {
            window.Show();
            picker.OpenPicker();
            window.UpdateLayout();
            var hex = picker.FindControl<TextBox>("HexBox")!;
            var tone = picker.FindControl<Grid>("Tone")!;
            var hue = picker.FindControl<Grid>("HueStrip")!;
            var apply = picker.FindControl<Button>("Apply")!;
            var popup = picker.FindControl<Border>("PickerRoot")!;
            using var frame = window.CaptureRenderedFrame();
            var origin = popup.TranslatePoint(default, window)!.Value;
            Assert.True(origin.Y >= 0 && origin.Y + popup.Bounds.Height <= window.Height);
            hex.Text = "#FF0000";
            Click(window, hue);
            Assert.Equal("#00FFFF", hex.Text);
            Click(window, tone);
            Assert.Equal("#408080", hex.Text);
            var old = hex.Text;
            KeyStroke(window, PhysicalKey.ArrowRight);
            Assert.NotEqual(old, hex.Text);
            Click(window, apply);
            Assert.False(picker.IsOpen);
            Assert.NotNull(note.CustomColor);
            picker.OpenPicker();
            window.UpdateLayout();
            Tap(window, new Point(5, 5));
            Assert.False(picker.IsOpen);
            Assert.Equal(8, preferences.RecentColors.Length);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InkColorPickerTests_PresetAndCustomColorsSurviveSwitchingSketches()
    {
        using var session = new Workspace();
        var store = new SettingsStore(Path.ChangeExtension(session.First, ".json"));
        var window = new MainWindow(store) { Width = 780, Height = 530 };
        try
        {
            window.Show();
            var (settings, test, _) = OpenPenTest(window);
            var picker = settings.FindControl<InkColorPicker>("ColorPicker")!;
            var palette = settings.FindControl<ListBox>("Palette")!;
            var back = settings.FindControl<Button>("BackButton")!;
            var hex = picker.FindControl<TextBox>("HexBox")!;
            Click(window, palette.ContainerFromIndex(2)!);
            Click(window, picker.FindControl<Button>("Trigger")!);
            hex.Text = "#AC1278";
            KeyStroke(window, PhysicalKey.Enter);
            Assert.Equal(0xFFAC1278u, test.Preferences.DefaultCustomColor);
            Assert.Equal(-1, palette.SelectedIndex);
            Click(window, back);
            var (view, note, pad) = OpenDrawing(window, "CanvasButton");
            picker = view.FindControl<InkColorPicker>("ColorPicker")!;
            palette = view.FindControl<ListBox>("Palette")!;
            hex = picker.FindControl<TextBox>("HexBox")!;
            Assert.Equal(0xFFAC1278u, note.SelectedColor);
            Assert.Equal(-1, palette.SelectedIndex);
            Click(window, palette.ContainerFromIndex(2)!);
            Assert.Null(note.CustomColor);
            Assert.Equal(2, palette.SelectedIndex);
            Click(window, picker.FindControl<Button>("Trigger")!);
            hex.Text = "#56D6F0";
            KeyStroke(window, PhysicalKey.Enter);
            var point = pad.TranslatePoint(new Point(100, 100), window)!.Value;
            Tap(window, point);
            Assert.Equal(new SKColor(0xFF56D6F0), PixelAt(window, point));
            Click(window, view.FindControl<Button>("BackButton")!);
            var stored = store.Load(out var failed);
            Assert.False(failed);
            Assert.Equal(0xFFAC1278u, stored.DefaultCustomColor);
            Assert.Equal(new[] { 0xFF56D6F0u, 0xFFAC1278u }, stored.RecentColors);
            OpenPenTest(window);
            Assert.Equal(0xFFAC1278u, test.SelectedColor);
            Click(window, back);
            OpenFirstSketch(window);
            Assert.Same(note, view.DataContext);
            Assert.Equal(0xFF56D6F0u, note.SelectedColor);
            Assert.Equal(-1, palette.SelectedIndex);
            var home = Assert.IsType<HomeViewModel>(window.DataContext);
            home.Create(PaperKind.GridPaper);
            Assert.Equal(0xFFAC1278u, home.Active!.SelectedColor);
            home.Active.PaletteIndex = 0;
            home.Open(note);
            Assert.Equal(-1, palette.SelectedIndex);
            Assert.Equal(0xFF56D6F0u, note.SelectedColor);
            Assert.Equal(0xFFAC1278u, home.Preferences.DefaultCustomColor);
            KeyStroke(window, PhysicalKey.C, RawInputModifiers.Control | RawInputModifiers.Shift);
            Assert.True(picker.IsOpen);
            hex.Text = "#972CC4";
            Capture(window, "LEMMA_COLOR_SCREENSHOT");
            KeyStroke(window, PhysicalKey.Escape);
            Assert.False(picker.IsOpen);
            Assert.True(view.IsEffectivelyVisible);
            Assert.Equal(0xFF56D6F0u, note.SelectedColor);
            KeyStroke(window, PhysicalKey.F11);
            KeyStroke(window, PhysicalKey.C, RawInputModifiers.Control | RawInputModifiers.Shift);
            var floating = view.FindControl<InkColorPicker>("FloatPicker")!;
            Assert.True(floating.IsOpen);
            Assert.Equal("#56D6F0", floating.FindControl<TextBox>("HexBox")!.Text);
            KeyStroke(window, PhysicalKey.Escape);
            Assert.False(floating.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InkColorPickerTests_SettingsRoundTripDefaultsAndFilterRecentColors()
    {
        using var session = new Workspace();
        var store = new SettingsStore(Path.ChangeExtension(session.First, ".json"));
        var preferences = new WorkspacePreferences { DefaultInk = 3 };
        var test = new DrawingViewModel(preferences, PaperKind.Canvas, "Settings", isTest: true)
        {
            CustomColor = 0xC0FFEE
        };
        Assert.Equal(0xFFC0FFEEu, preferences.DefaultCustomColor);
        for (uint i = 0; i < 10; i++)
            preferences.RememberColor(i);
        preferences.RememberColor(7);
        Assert.Equal(0xFF000007u, preferences.RecentColors[0]);
        Assert.Equal(8, preferences.RecentColors.Distinct().Count());
        Assert.True(store.TrySave(preferences));
        var loaded = store.Load(out var failed);
        Assert.False(failed);
        Assert.Equal(preferences.RecentColors, loaded.RecentColors);
        var next = new DrawingViewModel(loaded, PaperKind.Canvas, "New");
        Assert.Equal(0xFFC0FFEEu, next.SelectedColor);
        next.PaletteIndex = 3;
        Assert.False(next.HasCustomColor);
        Assert.Equal(0xFFC0FFEEu, loaded.DefaultCustomColor);
        test.PaletteIndex = 3;
        Assert.Null(preferences.DefaultCustomColor);

        preferences.RecentColors = [0x00FFFFFFu, 0xFF135790u, 0xFF135790u];
        preferences.DefaultCustomColor = 0x80123456;
        Assert.True(store.TrySave(preferences));
        loaded = store.Load(out failed);
        Assert.False(failed);
        Assert.Null(loaded.DefaultCustomColor);
        Assert.Equal(0xFF135790u, Assert.Single(loaded.RecentColors));
    }
}
