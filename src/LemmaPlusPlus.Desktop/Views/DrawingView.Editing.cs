using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Resources;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class DrawingView
{
    internal event Action? FocusExitRequested;
    internal event Action? EditRequested;
    internal event Action? SelectionPdfRequested;
    internal event Action? ImportFailed;
    internal event Action<bool>? ModalChanged;

    private Stroke? _editingLabel;
    private Point? _drag;
    internal bool IsDialogOpen => ColorPicker.IsOpen || FloatPicker.IsOpen || LabelOverlay.IsVisible || FormulaOverlay.IsVisible || _importing;

    internal void FocusPad() => PenPad.Focus();
    internal void PickColor() => (FloatingBar.IsVisible ? FloatPicker : ColorPicker).OpenPicker();
    private void Edit_Click(object? sender, RoutedEventArgs e) => EditRequested?.Invoke();
    private void ExitFocus_Click(object? sender, RoutedEventArgs e) => FocusExitRequested?.Invoke();

    private void InitializeEditing()
    {
        Handle.PointerPressed += (_, e) =>
        {
            _drag = e.GetPosition(FloatingBar);
            e.Pointer.Capture(Handle);
            e.Handled = true;
        };
        Handle.PointerMoved += (_, e) =>
        {
            if (_drag is not { } offset)
                return;
            var point = e.GetPosition(CanvasRow);
            MoveBar(point.X - offset.X, point.Y - offset.Y);
        };
        Handle.PointerReleased += (_, e) => e.Pointer.Capture(null);
        Handle.PointerCaptureLost += (_, _) => _drag = null;
        SizeChanged += (_, _) => MoveBar(FloatingBar.Margin.Left, FloatingBar.Margin.Top);
        LabelOverlay.AddHandler(KeyDownEvent, OverlayKey, RoutingStrategies.Tunnel);
        LabelInput.TextChanged += (_, _) => ApplyLabel.IsEnabled = !string.IsNullOrWhiteSpace(LabelInput.Text);
    }

    private void MoveBar(double x, double y)
    {
        if (FloatingBar.IsVisible)
            FloatingBar.Margin = new Thickness(Math.Clamp(x, 0, Math.Max(0, Bounds.Width - FloatingBar.Bounds.Width)),
                Math.Clamp(y, 0, Math.Max(0, Bounds.Height - FloatingBar.Bounds.Height)), 0, 0);
    }

    internal void SetFocusMode(bool enabled)
    {
        FinishStroke();
        HeaderRow.IsVisible = ToolRow.IsVisible = !enabled;
        FloatingBar.IsVisible = enabled;
        RefreshPanel();
        MoveBar(FloatingBar.Margin.Left, FloatingBar.Margin.Top);
        FocusPad();
    }

    internal IEnumerable<WorkspaceCommand> EditActions(DrawingViewModel model)
    {
        if (SelectedLabel(model) is { } label)
            yield return new(Strings.ChangeLabel, "Enter", () => OpenLabel(model, label));
        if (model.HasSelection)
        {
            foreach (var choice in model.Guide.Choices)
                yield return new(ConstructionName(choice.Kind), "", () => Construct(model, choice));
            yield return new("Save selection as PNG", "", () => ExportSelection(false));
            yield return new("Save selection as JPEG", "", () => ExportSelection(true));
            yield return new("Save selection as PDF", "", () => SelectionPdfRequested?.Invoke());
            yield return new(Strings.RecolorObjects, "", () => PenPad.Edit(e => e.RecolorSelection(model.SelectedColor)));
            yield return new(Strings.GrowObjects, "+", () => PenPad.Edit(e => e.ScaleSelection(1.25)));
            yield return new(Strings.ShrinkObjects, "−", () => PenPad.Edit(e => e.ScaleSelection(0.8)));
            yield return new(Strings.RotateRight, "Ctrl+R", () => PenPad.Edit(e => e.RotateSelection(15)));
            yield return new(Strings.RotateLeft, "Ctrl+Shift+R", () => PenPad.Edit(e => e.RotateSelection(-15)));
            yield return new(Strings.CopyObjects, "Ctrl+C", () => Copy(model, false));
            yield return new(Strings.CutObjects, "Ctrl+X", () => Copy(model, true));
            yield return new(Strings.Duplicate, "", Duplicate);
            yield return new(Strings.Delete, "", () => PenPad.Edit(e => e.Delete()));
        }
        yield return new(Strings.InsertLabel, "Ctrl+T", () => OpenLabel(model));
        yield return new("Formula library", "Ctrl+M", () => OpenFormulas(model));
        yield return new("Notes", "Ctrl+Shift+N", () => NotesRequested?.Invoke());
        yield return new("Pages", "", OpenPages);
        yield return new(Strings.InsertImage, "Ctrl+I", () => Import(model, false));
        if (!_copied.IsEmpty)
            yield return new(Strings.PasteObjects, "Ctrl+V", () => Paste(model));
        yield return new(Strings.ClipboardInsert, "Ctrl+Shift+V", () => Import(model, true));
        yield return new(Strings.SelectAllObjects, "Ctrl+A", () =>
        {
            model.ToolIndex = (int)DrawingTool.Select;
            PenPad.Edit(e => e.SelectAll());
        });
        yield return new(Strings.PartialErase, model.Preferences.PartialErase ? "✓" : "",
            () => model.Preferences.PartialErase = !model.Preferences.PartialErase);
        yield return new(Strings.HeldLines, model.Preferences.StraightenOnHold ? "✓" : "",
            () => model.Preferences.StraightenOnHold = !model.Preferences.StraightenOnHold);
        yield return new(Strings.FitTip, "", () => PenPad.ResetView(true));
    }

    private static Stroke? SelectedLabel(DrawingViewModel model) =>
        model.Editor.Selection.Count == 1 && model.Editor.Selection.First() is { Stamp.Text: not null } label ? label : null;

    private void OpenLabel(DrawingViewModel model, Stroke? label = null)
    {
        FinishStroke();
        _editingLabel = label;
        LabelHeading.Text = label is null ? Strings.InsertLabel : Strings.ChangeLabel;
        LabelInput.Text = label?.Stamp?.Text ?? "";
        ApplyLabel.IsEnabled = label is not null;
        if (label?.Stamp?.Text is { } text)
        {
            var sample = StampFactory.CreateText(text, default, 1, model.SelectedColor);
            LabelSize.Value = label.Radius / sample.Radius;
        }
        SetOverlay(LabelOverlay);
        UpdateLayout();
        LabelInput.Focus();
        LabelInput.SelectAll();
    }

    private void ApplyLabel_Click(object? sender, RoutedEventArgs e) => CommitLabel();

    private void CommitLabel()
    {
        if (DataContext is not DrawingViewModel model || string.IsNullOrWhiteSpace(LabelInput.Text))
            return;
        var old = _editingLabel;
        try
        {
            var label = StampFactory.CreateText(LabelInput.Text, old?.Points[0] ?? default, LabelSize.Value,
                old?.Color ?? model.SelectedColor);
            SetOverlay(null);
            if (old is null)
                Insert(model, [label]);
            else
            {
                var a = old.Points[0];
                var b = old.Points[1];
                var scale = label.Radius / old.Radius;
                var right = a.Offset((b.X - a.X) * scale, (b.Y - a.Y) * scale);
                PenPad.Edit(e => e.ReplaceSelected(new(label.Color, [a, right], kind: StrokeKind.Stamp, stamp: label.Stamp)));
            }
        }
        catch (ArgumentException) { SetOverlay(null); ImportFailed?.Invoke(); }
    }

    private void SetOverlay(Border? overlay)
    {
        LabelOverlay.IsVisible = overlay == LabelOverlay;
        FormulaOverlay.IsVisible = overlay == FormulaOverlay;
        HeaderRow.IsEnabled = CanvasRow.IsEnabled = ToolRow.IsEnabled = FooterRow.IsEnabled =
            FloatingBar.IsEnabled = overlay is null;
        ModalChanged?.Invoke(overlay is not null);
        if (overlay is null)
        {
            _editingLabel = null;
            FocusPad();
        }
    }

    private void DismissOverlay_Click(object? sender, RoutedEventArgs e) => SetOverlay(null);

    private void OverlayKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            SetOverlay(null);
        else if (e.Key == Key.M && e.KeyModifiers == KeyModifiers.Control && DataContext is DrawingViewModel model)
            OpenFormulas(model, inline: true);
        else if (LabelOverlay.IsVisible && e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Control)
            CommitLabel();
        else
            return;
        e.Handled = true;
    }

    internal static string ToolName(ToolChoice tool) => tool.Name.Split([" (", " •"], StringSplitOptions.None)[0];
}
