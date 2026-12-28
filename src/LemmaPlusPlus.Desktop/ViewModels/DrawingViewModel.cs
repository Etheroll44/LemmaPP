using Avalonia.Input;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Resources;

namespace LemmaPlusPlus.Desktop.ViewModels;

public sealed record InkChoice(string Name, SolidColorBrush Brush);
public sealed record ToolChoice(DrawingTool Tool, string Name, string Hint, StreamGeometry Icon);

public sealed partial class DrawingViewModel : ObservableObject
{
    public InkEditor Editor { get; } = new();
    public InkDocument Pad => Editor.Document;
    // Both toolbars must keep the same collection while the active document changes.
    // Replacing ListBox items can write a temporary selection back into the previous tab.
    public IReadOnlyList<ToolChoice> Tools => ToolCatalog;
    public static IReadOnlyList<ToolChoice> ToolCatalog { get; } =
    [
        new(DrawingTool.Pen, Strings.PenTool, Strings.PanHelp, StreamGeometry.Parse(
            "M3 21 L5 15 L17 3 Q19 1 21 3 Q23 5 21 7 L9 19 Z M14 6 L18 10 M5 15 L9 19")),
        new(DrawingTool.Eraser, Strings.EraseTool, Strings.EraserHint, StreamGeometry.Parse(
            "M3 14 L14 3 Q15 2 16 3 L22 9 L11 21 H8 L3 16 Z M8 9 L16 16 M10 21 H22")),
        new(DrawingTool.Select, Strings.SelectTool, Strings.SelectHint, StreamGeometry.Parse(
            "M7 16 C1 15 0 7 8 4 C16 1 24 6 21 12 C19 16 13 18 10 17 M11 17 A2.5 2.5 0 1 1 6 17 A2.5 2.5 0 1 1 11 17 M8 20 Q6 23 3 21")),
        new(DrawingTool.Hand, Strings.PanTool, Strings.HandHint, StreamGeometry.Parse(
            "M7 13 V5 A1.6 1.6 0 0 1 10.2 5 V11 V3 A1.6 1.6 0 0 1 13.4 3 V11 V4 A1.6 1.6 0 0 1 16.6 4 V11 V7 A1.6 1.6 0 0 1 20 7 V15 Q20 22 13 22 Q9 22 6 18 L2 12 Q2 9 5 11 Z")),
        new(DrawingTool.Point, Strings.PointTool, Strings.PointHint, StreamGeometry.Parse(
            "M12 2 V6 M12 18 V22 M2 12 H6 M18 12 H22 M15 12 A3 3 0 1 1 9 12 A3 3 0 1 1 15 12")),
        new(DrawingTool.Segment, Strings.SegmentTool, Strings.SegmentHint, StreamGeometry.Parse(
            "M6 18 L18 6 M7 19 A2.5 2.5 0 1 1 2 19 A2.5 2.5 0 1 1 7 19 M22 5 A2.5 2.5 0 1 1 17 5 A2.5 2.5 0 1 1 22 5")),
        new(DrawingTool.Circle, Strings.CircleTool, Strings.CircleHint, StreamGeometry.Parse(
            "M21.5 12 A9.5 9.5 0 1 1 2.5 12 A9.5 9.5 0 1 1 21.5 12 M12 12 L18.6 5.4 M12 12 v0.2")),
        new(DrawingTool.Highlighter, Strings.MarkerTool, Strings.MarkerHint, StreamGeometry.Parse(
            "M4 17 L7 14 L6 11 L15 2 L22 9 L13 18 L10 17 L8 19 H3 Z M7 11 L13 17 M3 22 H20"))
    ];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Tool)), NotifyPropertyChangedFor(nameof(Footer))]
    public partial int ToolIndex { get; set; }
    public DrawingTool Tool => Tools[Math.Clamp(ToolIndex, 0, Tools.Count - 1)].Tool;

    partial void OnToolIndexChanged(int value)
    {
        Editor.Deselect();
        UpdateState();
    }

    [ObservableProperty] public partial bool HasSelection { get; private set; }
    [ObservableProperty] public partial Stroke? SelectedShape { get; private set; }
    [ObservableProperty] public partial ConstructionGuide Guide { get; private set; } = ConstructionGuide.Empty;
    private IReadOnlyCollection<Stroke>? _previousSelection;
    [ObservableProperty] public partial bool CanUndo { get; private set; }
    [ObservableProperty] public partial bool CanRedo { get; private set; }

    public void UpdateState()
    {
        StrokeCount = Pad.Count;
        CanUndo = Pad.CanUndo;
        CanRedo = Pad.CanRedo;
        HasSelection = !Editor.Selection.IsEmpty;
        if (_previousSelection != Editor.Selection)
        {
            _previousSelection = Editor.Selection;
            Guide = ConstructionGuide.For(Editor.Selection);
        }
        SelectedShape = Editor.Selection.Count == 1 &&
            Editor.Selection.Single() is { Kind: StrokeKind.Segment or StrokeKind.Circle } shape ? shape : null;
        UpdateFileStatus();
    }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ZoomText))]
    public partial Viewport View { get; set; } = Viewport.Origin;
    public string ZoomText => View.Zoom.ToString("0%");
    public WorkspacePreferences Preferences { get; }
    public PaperKind Kind { get; }
    public bool IsTest { get; }
    public bool IsLight => Kind is PaperKind.Blank or PaperKind.GridPaper;
    public IReadOnlyList<InkChoice> Inks { get; }
    public string PaperName => Kind switch
    {
        PaperKind.Blank => Strings.Blank,
        PaperKind.GridPaper => Strings.GridPaper,
        PaperKind.DarkGrid => Strings.DarkGrid,
        _ => Strings.Canvas
    };

    public DrawingViewModel(WorkspacePreferences preferences, PaperKind kind, string title, bool isTest = false)
    {
        Preferences = preferences;
        Kind = kind;
        GridSpacing = preferences.GridSpacing;
        Title = title;
        IsTest = isTest;
        ShowGrid = kind == PaperKind.Canvas ? preferences.CanvasGrid : kind != PaperKind.Blank;
        // Darker equivalents keep the five inks legible on white paper.
        Inks =
        [
            new(Strings.Violet, new(Color.Parse(IsLight ? "#7349CD" : "#B398FF"))),
            new(IsLight ? Strings.Slate : Strings.White, new(Color.Parse(IsLight ? "#272632" : "#F2F1F7"))),
            new(Strings.Mint, new(Color.Parse(IsLight ? "#008575" : "#79DFCC"))),
            new(Strings.Amber, new(Color.Parse(IsLight ? "#AD6509" : "#F8CE76"))),
            new(Strings.Coral, new(Color.Parse(IsLight ? "#C03B50" : "#FF928F")))
        ];
        SelectedIndex = preferences.DefaultInk;
        CustomColor = preferences.DefaultCustomColor;
        _baseline = CaptureSketch();
        UpdateFileStatus();
    }

    partial void OnShowGridChanged(bool value)
    {
        if (IsTest)
            Preferences.CanvasGrid = value;
        UpdateFileStatus();
    }

    partial void OnSelectedIndexChanged(int value)
    {
        CustomColor = null;
        if (IsTest && value >= 0 && value < Inks.Count)
            Preferences.DefaultInk = value;
    }

    // Keep the last preset for file compatibility, but release its selection ring while RGB is active.
    public int PaletteIndex
    {
        get => CustomColor.HasValue ? -1 : SelectedIndex;
        set
        {
            if (value < 0 || value >= Inks.Count)
                return;
            SelectedIndex = value;
            CustomColor = null;
        }
    }

    private uint? _customColor;
    public uint? CustomColor
    {
        get => _customColor;
        set
        {
            if (!SetProperty(ref _customColor, value | 0xFF000000u))
                return;
            if (IsTest)
                Preferences.DefaultCustomColor = _customColor;
            OnPropertyChanged(nameof(PaletteIndex));
            OnPropertyChanged(nameof(SelectedColor));
            OnPropertyChanged(nameof(CustomBrush));
            OnPropertyChanged(nameof(HasCustomColor));
        }
    }

    public bool HasCustomColor => CustomColor.HasValue;
    public ISolidColorBrush CustomBrush => new SolidColorBrush(Color.FromUInt32(CustomColor ?? 0xFF25252B));

    [ObservableProperty] public partial string Title { get; set; }
    [ObservableProperty] public partial bool IsFavorite { get; set; }
    [ObservableProperty] public partial string LastOpened { get; set; } = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PaletteIndex)), NotifyPropertyChangedFor(nameof(SelectedColor))]
    public partial int SelectedIndex { get; set; }
    [ObservableProperty] public partial bool ShowGrid { get; set; } = true;
    [ObservableProperty] public partial string Device { get; set; } = Strings.Dash;
    [ObservableProperty] public partial string Contact { get; set; } = Strings.Idle;
    [ObservableProperty] public partial string Buttons { get; set; } = Strings.Dash;
    [ObservableProperty] public partial string X { get; set; } = Strings.Dash;
    [ObservableProperty] public partial string Y { get; set; } = Strings.Dash;
    [ObservableProperty] public partial string TiltX { get; set; } = Strings.Dash;
    [ObservableProperty] public partial string TiltY { get; set; } = Strings.Dash;
    [ObservableProperty] public partial double Pressure { get; set; }
    [ObservableProperty] public partial string PressureText { get; set; } = Strings.Dash;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasInk)), NotifyPropertyChangedFor(nameof(ShowHint))]
    public partial int StrokeCount { get; set; }
    public bool HasInk => StrokeCount > 0;
    public bool ShowHint => IsTest && !HasInk;
    public string Footer => IsTest ? Strings.Temporary : Tools[Math.Clamp(ToolIndex, 0, Tools.Count - 1)].Hint;

    public uint SelectedColor => CustomColor ?? Inks[Math.Clamp(SelectedIndex, 0, Inks.Count - 1)].Brush.Color.ToUInt32();

    public void Observe(PointerPoint point, bool inContact)
    {
        if (!IsTest)
            return;

        var type = point.Pointer.Type;
        var props = point.Properties;
        bool pen = type == PointerType.Pen;
        Device = type switch
        {
            PointerType.Pen => props.IsEraser ? Strings.Eraser : Strings.Pen,
            PointerType.Mouse => Strings.Mouse,
            PointerType.Touch => Strings.Touch,
            _ => Strings.Other
        };

        Contact = inContact ? Strings.Down : Strings.Up;
        Buttons = props.IsBarrelButtonPressed ? Strings.Barrel
            : props.IsRightButtonPressed ? Strings.Right
            : props.IsMiddleButtonPressed ? Strings.Middle
            : props.IsLeftButtonPressed ? (pen ? Strings.Tip : Strings.Left)
            : Strings.None;

        X = point.Position.X.ToString("0");
        Y = point.Position.Y.ToString("0");
        // A mouse can report a synthetic pressure of 0.5. Only show pen channels for a pen.
        Pressure = pen && inContact ? Math.Clamp(props.Pressure, 0, 1) * 100 : 0;
        PressureText = pen ? string.Format(Strings.PressureFormat, Pressure) : Strings.Dash;
        TiltX = pen ? string.Format(Strings.AngleFormat, props.XTilt) : Strings.Dash;
        TiltY = pen ? string.Format(Strings.AngleFormat, props.YTilt) : Strings.Dash;
    }

    public void Pause()
    {
        Contact = Strings.Idle;
        Buttons = PressureText = TiltX = TiltY = Strings.Dash;
        Pressure = 0;
    }
}
