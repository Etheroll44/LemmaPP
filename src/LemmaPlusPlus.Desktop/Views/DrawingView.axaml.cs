using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class DrawingView : UserControl
{
    public event EventHandler? BackRequested;
    public event Action<bool>? SaveRequested;

    private void Save_Click(object? sender, RoutedEventArgs e) => SaveRequested?.Invoke(false);
    private void SaveAs_Click(object? sender, RoutedEventArgs e) => SaveRequested?.Invoke(true);

    public DrawingView()
    {
        InitializeComponent();
        InitializeEditing();
        InitializeFormulas();
        InitializeImages();
        InitializePanel();
        InitializeDimensions();
    }

    public void FinishStroke()
    {
        PenPad.SpaceHeld = false;
        PenPad.Finish();
    }

    internal bool HandleKey(KeyEventArgs e)
    {
        if (SketchTitle.IsFocused || DataContext is not DrawingViewModel model)
            return false;

        if (e.KeyModifiers == KeyModifiers.Control)
        {
            switch (e.Key)
            {
                case Key.C: Copy(model, false); break;
                case Key.X: Copy(model, true); break;
                case Key.V: Paste(model); break;
                case Key.T: OpenLabel(model); break;
                case Key.M: OpenFormulas(model); break;
                case Key.I: Import(model, false); break;
                case Key.R: PenPad.Edit(editor => editor.RotateSelection(15)); break;
                case Key.D0: PenPad.ResetView(false); break;
                case Key.Z: PenPad.Edit(editor => editor.Undo()); break;
                case Key.Y: PenPad.Edit(editor => editor.Redo()); break;
                case Key.D: Duplicate(); break;
                case Key.A:
                    model.ToolIndex = (int)DrawingTool.Select;
                    PenPad.Edit(editor => editor.SelectAll());
                    break;
                default: return false;
            }
        }
        else if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift) && e.Key == Key.Z)
            PenPad.Edit(editor => editor.Redo());
        else if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift) && e.Key == Key.C)
            PickColor();
        else if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift) && e.Key == Key.V)
            Import(model, true);
        else if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift) && e.Key == Key.R)
            PenPad.Edit(editor => editor.RotateSelection(-15));
        else if (e.KeyModifiers == KeyModifiers.None)
        {
            if (e.PhysicalKey is PhysicalKey.BracketLeft or PhysicalKey.BracketRight && !PenPad.IsDrawing)
            {
                var prefs = model.Preferences;
                int step = e.PhysicalKey == PhysicalKey.BracketRight ? 1 : -1;
                if (model.Tool == DrawingTool.Eraser)
                    prefs.EraserDiameter = Math.Clamp(prefs.EraserDiameter + step * 2, 2, 96);
                else if (model.Tool is not (DrawingTool.Select or DrawingTool.Hand))
                    prefs.Width = Math.Clamp(prefs.Width + step * 0.5, 0.5, 12);
                else
                    return false;
                return true;
            }
            switch (e.Key)
            {
                case Key.Space: PenPad.SpaceHeld = true; break;
                case Key.PageUp when !model.PrintFrames.IsEmpty: MoveToPage(-1); break;
                case Key.PageDown when !model.PrintFrames.IsEmpty: MoveToPage(1); break;
                case Key.Escape when model.HasSelection: PenPad.Edit(editor => editor.Deselect()); break;
                case Key.Delete: PenPad.Edit(editor => editor.Delete()); break;
                case Key.F: PenPad.ResetView(true); break;
                case Key.Enter when SelectedLabel(model) is { } label: OpenLabel(model, label); break;
                case Key.OemPlus or Key.Add when model.HasSelection: PenPad.Edit(editor => editor.ScaleSelection(1.25)); break;
                case Key.OemMinus or Key.Subtract when model.HasSelection: PenPad.Edit(editor => editor.ScaleSelection(0.8)); break;
                case >= Key.A and <= Key.Z:
                    int index = model.Preferences.ToolKeys.IndexOf((char)('A' + (e.Key - Key.A)));
                    if (index < 0)
                        return false;
                    FinishStroke();
                    model.ToolIndex = index;
                    break;
                default: return false;
            }
        }
        else
            return false;
        return true;
    }

    internal void ReleaseSpace() => PenPad.SpaceHeld = false;

    private void Width_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value } && DataContext is DrawingViewModel model)
            model.Preferences.Width = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private void Back_Click(object? sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
    private void Clear_Click(object? sender, RoutedEventArgs e) => PenPad.Edit(editor => editor.Clear());
    private void Undo_Click(object? sender, RoutedEventArgs e) => PenPad.Edit(editor => editor.Undo());
    private void Redo_Click(object? sender, RoutedEventArgs e) => PenPad.Edit(editor => editor.Redo());
    private void Duplicate_Click(object? sender, RoutedEventArgs e) => Duplicate();
    private void Delete_Click(object? sender, RoutedEventArgs e) => PenPad.Edit(editor => editor.Delete());
    private void Duplicate()
    {
        if (DataContext is DrawingViewModel model)
            PenPad.Edit(editor => editor.Duplicate(20 / model.View.Zoom));
    }
    private void Fit_Click(object? sender, RoutedEventArgs e) => PenPad.ResetView(true);
    private void Reset_Click(object? sender, RoutedEventArgs e) => PenPad.ResetView(false);
    private void ZoomOut_Click(object? sender, RoutedEventArgs e) => PenPad.Zoom(1 / 1.25);
    private void ZoomIn_Click(object? sender, RoutedEventArgs e) => PenPad.Zoom(1.25);
}
