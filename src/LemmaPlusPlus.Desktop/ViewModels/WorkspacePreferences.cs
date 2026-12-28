using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using LemmaPlusPlus.Desktop.Resources;

namespace LemmaPlusPlus.Desktop.ViewModels;

/// <summary>Only these choices are stored between sessions. No input samples or document data.</summary>
public sealed partial class WorkspacePreferences : ObservableObject
{
    private const int RecentColorLimit = 8;
    public const double DefaultPanelWidth = 256;
    [ObservableProperty] public partial double InspectorWidth { get; set; } = DefaultPanelWidth;
    [ObservableProperty] public partial double EraserDiameter { get; set; } = 14;
    [ObservableProperty] public partial string[] FavoriteFormulas { get; set; } = [];
    [ObservableProperty] public partial string[] RecentFormulas { get; set; } = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HintText))] public partial bool PenOnly { get; set; }
    [ObservableProperty] public partial bool UsePressure { get; set; } = true;
    [ObservableProperty] public partial double Smoothing { get; set; }
    [ObservableProperty] public partial double PressureCurve { get; set; } = 1;
    [ObservableProperty] public partial bool BarrelEraser { get; set; }
    [ObservableProperty] public partial double Width { get; set; } = 3.5;
    [ObservableProperty] public partial int DefaultInk { get; set; }
    [ObservableProperty] public partial uint? DefaultCustomColor { get; set; }
    [ObservableProperty] public partial uint[] RecentColors { get; set; } = [];
    [ObservableProperty] public partial bool CanvasGrid { get; set; } = true;
    [ObservableProperty] public partial double GridSpacing { get; set; } = 24;
    [ObservableProperty] public partial bool Snap { get; set; }
    [ObservableProperty] public partial bool SnapGrid { get; set; } = true;
    [ObservableProperty] public partial bool SnapEndpoints { get; set; } = true;
    [ObservableProperty] public partial bool ReverseZoom { get; set; }
    [ObservableProperty] public partial bool ShowInspector { get; set; } = true;
    [ObservableProperty] public partial bool ShowStatusBar { get; set; } = true;
    [ObservableProperty] public partial bool ShowPageEdges { get; set; } = true;
    [ObservableProperty] public partial double RecoverySeconds { get; set; } = 15;
    [ObservableProperty] public partial int NewTabPaper { get; set; }
    [JsonIgnore] public string HintText => PenOnly ? Strings.AlwaysPen : Strings.TryDesc;

    internal void Validate()
    {
        var known = Formulas.FormulaCatalog.All.Select(f => f.Id).ToHashSet();
        FavoriteFormulas = (FavoriteFormulas ?? []).Where(known.Contains).Distinct().ToArray();
        RecentFormulas = (RecentFormulas ?? []).Where(known.Contains).Distinct().Take(12).ToArray();
        if (!double.IsFinite(InspectorWidth) || InspectorWidth is < 224 or > 600)
            InspectorWidth = DefaultPanelWidth;
        if (!double.IsFinite(EraserDiameter) || EraserDiameter is < 2 or > 96)
            EraserDiameter = 14;
        if (!double.IsFinite(RecoverySeconds) || RecoverySeconds is < 5 or > 60)
            RecoverySeconds = 15;
        if (NewTabPaper is < 0 or > 3)
            NewTabPaper = 0;
        if (!double.IsFinite(Smoothing) || Smoothing is < 0 or > 0.85)
            Smoothing = 0;
        if (!double.IsFinite(PressureCurve) || PressureCurve is < 0.5 or > 2)
            PressureCurve = 1;
        if (!double.IsFinite(Width) || Width is < 0.5 or > 12)
            Width = 3.5;
        if (!double.IsFinite(GridSpacing) || GridSpacing is < 12 or > 60)
            GridSpacing = 24;
        if (DefaultInk is < 0 or > 4)
            DefaultInk = 0;
        if (DefaultCustomColor is < 0xFF000000)
            DefaultCustomColor = null;
        RecentColors = (RecentColors ?? []).Where(c => c >= 0xFF000000).Distinct().Take(RecentColorLimit).ToArray();
    }

    public void RememberColor(uint color) =>
        RecentColors = RecentColors.Prepend(color | 0xFF000000).Distinct().Take(RecentColorLimit).ToArray();
}
