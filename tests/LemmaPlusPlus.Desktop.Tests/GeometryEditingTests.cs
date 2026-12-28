using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Views;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [AvaloniaFact]
    public void CombineSelectedObjectsWithShiftOrPenAndConstructAnAltitude()
    {
        var window = new MainWindow { Width = 1350, Height = 840 };
        try
        {
            window.Show();
            var (view, sketch, pad) = OpenDrawing(window, "CanvasButton");
            sketch.Preferences.Snap = false;
            sketch.Preferences.ShowInspector = true;
            Point At(int x, int y) => pad.TranslatePoint(new Point(x, y), window)!.Value;
            sketch.ToolIndex = (int)DrawingTool.Segment;
            Drag(window, At(168, 480), At(432, 144));
            Drag(window, At(432, 144), At(792, 480));
            Drag(window, At(168, 480), At(792, 480));
            sketch.ToolIndex = (int)DrawingTool.Point;
            Tap(window, At(432, 144));
            sketch.ToolIndex = (int)DrawingTool.Select;
            window.UpdateLayout();
            Tap(window, At(336, 480));
            void ShiftTap(Point point)
            {
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left, RawInputModifiers.Shift);
                window.MouseUp(point, MouseButton.Left, RawInputModifiers.Shift);
                window.UpdateLayout();
            }
            ShiftTap(At(432, 144));
            Assert.Equal(2, sketch.Editor.Selection.Count);
            ShiftTap(At(432, 144));
            Assert.Single(sketch.Editor.Selection);
            var multi = view.FindControl<CheckBox>("MultiPick")!;
            Click(window, multi);
            Tap(window, At(432, 144));
            window.UpdateLayout();
            Assert.Equal(2, sketch.Editor.Selection.Count);
            Assert.Contains(view.EditActions(sketch), c => c.Label == "Drop perpendicular");
            var buttons = view.FindControl<StackPanel>("ConstructionButtons")!;
            var drop = buttons.Children.OfType<Button>().Single(b => b.Content?.ToString() == "Drop perpendicular");
            window.MouseMove(drop.TranslatePoint(new Point(18, 12), window)!.Value);
            Assert.NotNull(pad.ConstructionPreview);
            Assert.Equal(4, sketch.CaptureSketch().Strokes.Count);
            Capture(window, "LEMMA_CONSTRUCT_SCREENSHOT");
            Click(window, drop);
            Assert.Null(pad.ConstructionPreview);
            Assert.False(multi.IsChecked);
            var height = Assert.Single(sketch.Editor.Selection);
            Assert.Equal(StrokeKind.Segment, height.Kind);
            Assert.Equal(new InkPoint(432, 144), height.Points[0]);
            Assert.Equal(new InkPoint(432, 480), height.Points[1]);
            Assert.Equal(5, sketch.Pad.Count);
            KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Equal(4, sketch.Pad.Count);
            KeyStroke(window, PhysicalKey.Y, RawInputModifiers.Control);
            Assert.Same(height, sketch.Pad.Completed[^1]);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PrecisionSegmentShowsAngleAndAcceptsACommaWithoutShortcutConflicts()
    {
        var window = new MainWindow { Width = 1350, Height = 840 };
        try
        {
            window.Show();
            var (view, sketch, pad) = OpenDrawing(window, "CanvasButton");
            sketch.Preferences.Snap = false;
            sketch.Preferences.ShowInspector = true;
            sketch.Preferences.InspectorWidth = 270;
            Point At(int x, int y) => pad.TranslatePoint(new Point(x, y), window)!.Value;
            sketch.ToolIndex = (int)DrawingTool.Circle;
            Drag(window, At(410, 335), At(590, 335));
            sketch.ToolIndex = (int)DrawingTool.Segment;
            Drag(window, At(230, 335), At(590, 335));
            Drag(window, At(410, 335), At(410, 155));
            window.MouseMove(At(410, 335));
            window.MouseDown(At(410, 335), MouseButton.Left);
            window.MouseMove(At(563, 239), RawInputModifiers.LeftMouseButton | RawInputModifiers.Shift);
            window.UpdateLayout();
            Assert.Contains("30°", view.FindControl<TextBlock>("MeasureText")!.Text);
            Assert.True(view.FindControl<Border>("MeasureBadge")!.IsEffectivelyVisible);
            window.MouseUp(At(563, 239), MouseButton.Left, RawInputModifiers.Shift);
            Assert.False(view.FindControl<Border>("MeasureBadge")!.IsVisible);
            var original = sketch.Pad.Completed[^1];
            Assert.Equal(30, GeometryMeasure.Between(original.Points[0], original.Points[^1]).Degrees, 8);
            sketch.ToolIndex = (int)DrawingTool.Select;
            window.UpdateLayout();
            Tap(window, At(511, 277));
            var length = view.FindControl<TextBox>("ShapeLength")!;
            var angle = view.FindControl<TextBox>("ShapeAngle")!;
            Assert.True(angle.IsEffectivelyVisible);
            length.Focus();
            KeyStroke(window, PhysicalKey.P);
            Assert.Equal(DrawingTool.Select, sketch.Tool);
            length.Text = "-2";
            KeyStroke(window, PhysicalKey.Enter);
            Assert.True(view.FindControl<TextBlock>("DimensionError")!.IsVisible);
            Assert.Same(original, sketch.Pad.Completed[^1]);
            length.Text = "7,5";
            angle.Text = "45";
            KeyStroke(window, PhysicalKey.Enter);
            var edited = sketch.Pad.Completed[^1];
            Assert.Equal(original.Points[0], edited.Points[0]);
            Assert.Equal(7.5 * sketch.GridSpacing, edited.Radius, 8);
            Assert.Equal(45, GeometryMeasure.Between(edited.Points[0], edited.Points[^1]).Degrees, 8);
            Capture(window, "LEMMA_GEOMETRY_SCREENSHOT");
            KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Same(original, sketch.Pad.Completed[^1]);
            Tap(window, At(410, 515));
            Assert.True(length.IsEffectivelyVisible);
            Assert.False(angle.IsEffectivelyVisible);
            var circle = sketch.Pad.Completed[0];
            length.Text = "4.25";
            Click(window, view.FindControl<Button>("ApplyDimensions")!);
            Assert.Equal(4.25 * sketch.GridSpacing, sketch.Pad.Completed[0].Radius, 8);
            Assert.Equal(circle.Points[0], sketch.Pad.Completed[0].Points[0]);
        }
        finally { window.Close(); }
    }
}
