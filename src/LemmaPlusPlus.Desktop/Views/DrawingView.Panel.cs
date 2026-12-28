using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Media;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class DrawingView
{
    private bool? _panelOverride;
    private double MaxInspectorWidth => Math.Max(224, Math.Min(600, Math.Floor(Bounds.Width * 0.5)));

    private void InitializeResizeHandle()
    {
        double startX = 0, startWidth = 0;
        void SetWidth(double width)
        {
            if (DataContext is DrawingViewModel model)
                model.Preferences.InspectorWidth = Math.Clamp(Math.Round(width), 224, MaxInspectorWidth);
        }

        PanelGrip.PointerEntered += (_, _) => GripMark.Background = Brushes.MediumPurple;
        PanelGrip.PointerExited += (_, _) => GripMark.Background = Brushes.Gray;
        PanelGrip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(PanelGrip).Properties.IsLeftButtonPressed)
                return;
            FinishStroke();
            PanelGrip.Focus();
            if (e.ClickCount == 2)
                SetWidth(WorkspacePreferences.DefaultPanelWidth);
            else
            {
                startX = e.GetPosition(CanvasRow).X;
                startWidth = Inspector.Bounds.Width;
                e.Pointer.Capture(PanelGrip);
            }
            e.Handled = true;
        };
        PanelGrip.PointerMoved += (_, e) =>
        {
            if (e.Pointer.Captured == PanelGrip)
                SetWidth(startWidth + startX - e.GetPosition(CanvasRow).X);
        };
        PanelGrip.PointerReleased += (_, e) =>
        {
            if (e.Pointer.Captured == PanelGrip)
                e.Pointer.Capture(null);
        };
        PanelGrip.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Left or Key.Right)
            {
                SetWidth(Inspector.Width + (e.Key == Key.Left ? 8 : -8));
                e.Handled = true;
            }
        };
    }

    private DrawingViewModel? _observed;
    private void InitializePanel()
    {
        var offset = new TranslateTransform();
        EraserOverlay.RenderTransform = offset;
        PenPad.EraserMoved += position =>
        {
            EraserOverlay.IsVisible = position.HasValue;
            if (position is { } p)
            {
                offset.X = p.X - EraserOverlay.Width / 2;
                offset.Y = p.Y - EraserOverlay.Height / 2;
            }
        };
        DataContextChanged += (_, _) =>
        {
            if (_observed != null)
            {
                _observed.PropertyChanged -= DrawingChanged;
                _observed.Preferences.PropertyChanged -= DrawingChanged;
            }
            _observed = DataContext as DrawingViewModel;
            if (_observed != null)
            {
                _observed.PropertyChanged += DrawingChanged;
                _observed.Preferences.PropertyChanged += DrawingChanged;
            }
            RefreshPanel();
            MultiPick.IsChecked = false;
            LoadConstructions();
            LoadDimensions();
            SyncSheetFormat();
        };
        SizeChanged += (_, _) => RefreshPanel();
        InitializeResizeHandle();
        LabelInput.TextChanged += (_, _) => RefreshPreview();
        LabelSize.ValueChanged += (_, _) => RefreshPreview();
    }

    private void DrawingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DrawingViewModel.Guide))
            LoadConstructions();
        if (e.PropertyName is nameof(DrawingViewModel.SelectedShape) or nameof(DrawingViewModel.GridSpacing))
            LoadDimensions();
        if (e.PropertyName == nameof(WorkspacePreferences.ShowInspector))
            _panelOverride = null;
        if (e.PropertyName == nameof(DrawingViewModel.ToolIndex))
        {
            MultiPick.IsChecked = false;
            PanelTabs.SelectedIndex = 0;
        }
        if (e.PropertyName is nameof(DrawingViewModel.ToolIndex) or nameof(DrawingViewModel.PrintFrames)
            or nameof(WorkspacePreferences.ShowInspector) or nameof(WorkspacePreferences.ShowStatusBar)
            or nameof(WorkspacePreferences.ShowPageEdges) or nameof(WorkspacePreferences.InspectorWidth))
            RefreshPanel();
    }

    internal void RefreshPanel()
    {
        if (DataContext is not DrawingViewModel m)
            return;
        var prefs = m.Preferences;
        Inspector.Width = Math.Clamp(prefs.InspectorWidth, 224, MaxInspectorWidth);
        FooterRow.IsVisible = !FloatingBar.IsVisible && (m.IsTest || prefs.ShowStatusBar);
        Inspector.IsVisible = !m.IsTest && !FloatingBar.IsVisible &&
            (_panelOverride ?? (prefs.ShowInspector && Bounds.Width >= 1200));
        PanelButton.IsChecked = Inspector.IsVisible;
        ToolNameText.Text = ToolName(m.Tools[(int)m.Tool]);
        ToolHintText.Text = m.Footer;
        PenOptions.IsVisible = m.Tool == DrawingTool.Pen;
        EraseOptions.IsVisible = m.Tool == DrawingTool.Eraser;
        GeometryOptions.IsVisible = m.Tool is DrawingTool.Point or DrawingTool.Segment or DrawingTool.Circle;
        AngleLock.IsVisible = m.Tool == DrawingTool.Segment;
        PanOptions.IsVisible = m.Tool == DrawingTool.Hand;
        SelectOptions.IsVisible = m.Tool == DrawingTool.Select;
        StrokeOptions.IsVisible = PenOptions.IsVisible || GeometryOptions.IsVisible || m.Tool == DrawingTool.Highlighter;
        var count = m.PrintFrames.Count;
        m.PageIndex = Math.Clamp(m.PageIndex, 0, Math.Max(count - 1, 0));
        PagePrevious.IsEnabled = m.PageIndex > 0;
        PageNext.IsEnabled = m.PageIndex + 1 < count;
        PagePosition.IsEnabled = count > 0;
        ResizePage.IsEnabled = count > 0;
        PagePosition.Content = count > 0 ? $"{m.PageIndex + 1} / {count}" : "No pages";
        AddPage.IsEnabled = count < PdfExporter.PageLimit;
        PenPad.InvalidateVisual();
    }

    private void Panel_Click(object? sender, RoutedEventArgs e)
    {
        _panelOverride = PanelButton.IsChecked == true;
        RefreshPanel();
        FocusPad();
    }

    internal event Action? NotesRequested;
    internal Control NotesAnchor => NotesButton;

    private void OpenPages()
    {
        if (FloatingBar.IsVisible)
            FocusExitRequested?.Invoke();
        _panelOverride = true;
        RefreshPanel();
        PanelTabs.SelectedIndex = 1;
    }

    private void Quick_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DrawingViewModel model || sender is not Button { Tag: string action })
            return;
        FinishStroke();
        switch (action)
        {
            case "text": OpenLabel(model); break;
            case "math": OpenFormulas(model); break;
            case "image": Import(model, false); break;
            case "notes": NotesRequested?.Invoke(); break;
            case "pdf": SelectionPdfRequested?.Invoke(); break;
            case "all": PenPad.Edit(ed => ed.SelectAll()); break;
            case "copy": Copy(model, false); break;
            case "paste": Paste(model); break;
            case "left": PenPad.Edit(ed => ed.RotateSelection(-15)); break;
            case "right": PenPad.Edit(ed => ed.RotateSelection(15)); break;
            case "grow": PenPad.Edit(ed => ed.ScaleSelection(1.25)); break;
            case "shrink": PenPad.Edit(ed => ed.ScaleSelection(0.8)); break;
            case "recolor": PenPad.Edit(ed => ed.RecolorSelection(model.SelectedColor)); break;
        }
    }

    private SheetFormat SelectedSheet => new((PrintSize)SheetSize.SelectedIndex, Landscape.IsChecked == true);

    private void AddPage_Click(object? sender, RoutedEventArgs e) => AddSheet(SelectedSheet);

    internal void AddSheet(SheetFormat format = default)
    {
        if (DataContext is not DrawingViewModel m || m.PrintFrames.Count >= PdfExporter.PageLimit)
            return;
        FinishStroke();
        var pages = m.PrintFrames;
        double top = pages.IsEmpty ? 0 : pages.Max(p => p.Bottom) + 60;
        double left = pages.IsEmpty ? 0 : pages[0].Left;
        m.PrintFrames = pages.Add(format.Frame(left, top));
        m.PageIndex = pages.Count;
        m.Preferences.ShowPageEdges = true;
        OpenPages();
        FitPage(m);
    }

    private void ResizePage_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DrawingViewModel m || m.PrintFrames.IsEmpty)
            return;
        FinishStroke();
        var frame = m.PrintFrames[m.PageIndex];
        m.PrintFrames = m.PrintFrames.SetItem(m.PageIndex, SelectedSheet.Frame(frame.Left, frame.Top));
        FitPage(m);
    }

    private void ChangePage_Click(object? sender, RoutedEventArgs e)
        => MoveToPage(sender == PageNext ? 1 : sender == PagePrevious ? -1 : 0);

    private void MoveToPage(int step)
    {
        if (DataContext is not DrawingViewModel m || m.PrintFrames.IsEmpty || PenPad.IsDrawing)
            return;
        m.PageIndex = Math.Clamp(m.PageIndex + step, 0, m.PrintFrames.Count - 1);
        FitPage(m);
    }

    internal void SyncSheetFormat()
    {
        if (DataContext is not DrawingViewModel m)
            return;
        var format = m.PrintFrames.IsEmpty ? default : SheetFormat.Detect(m.PrintFrames[m.PageIndex]).GetValueOrDefault();
        SheetSize.SelectedIndex = (int)format.Size;
        Landscape.IsChecked = format.Landscape;
    }

    private void FitPage(DrawingViewModel m)
    {
        RefreshPanel();
        SyncSheetFormat();
        UpdateLayout();
        var frame = m.PrintFrames[m.PageIndex];
        double w = PenPad.Bounds.Width, h = PenPad.Bounds.Height;
        double scale = Math.Clamp(Math.Min((w - 48) / (frame.Right - frame.Left),
            (h - 48) / (frame.Bottom - frame.Top)), 0.1, 8);
        m.View = new(scale, (w - (frame.Left + frame.Right) * scale) / 2,
            (h - (frame.Top + frame.Bottom) * scale) / 2);
        PenPad.InvalidateVisual();
        FocusPad();
    }
}
