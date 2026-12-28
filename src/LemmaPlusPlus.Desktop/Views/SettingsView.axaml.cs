using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using LemmaPlusPlus.Desktop.Resources;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class SettingsView : UserControl
{
    private int _keyIndex = -1;
    public event Action? CloseRequested;
    public bool IsPopupOpen => ColorPicker.IsOpen || KeysOverlay.IsVisible;

    public SettingsView()
    {
        InitializeComponent();
        BackButton.Click += (_, _) => CloseRequested?.Invoke();
        ResetPanel.Click += (_, _) =>
        {
            if (DataContext is DrawingViewModel model)
                model.Preferences.InspectorWidth = WorkspacePreferences.DefaultPanelWidth;
        };
        KeysOverlay.AddHandler(KeyDownEvent, OverlayKey, RoutingStrategies.Tunnel);
    }

    public void Begin()
    {
        SettingsTabs.SelectedIndex = 0;
        BackButton.Focus();
    }

    internal void StopTest() => PenPad.Finish();

    public void Finish()
    {
        StopTest();
        ColorPicker.ClosePicker();
        if (KeysOverlay.IsVisible)
            ShowKeys(false);
    }

    private void Clear_Click(object? sender, RoutedEventArgs e) => PenPad.Edit(editor => editor.Clear());

    private void ShowKeys(bool show)
    {
        KeysOverlay.IsVisible = show;
        Heading.IsEnabled = SettingsTabs.IsEnabled = !show;
        _keyIndex = -1;
        if (!show)
            EditKeysButton.Focus();
    }

    private void Width_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value } && DataContext is DrawingViewModel model)
            model.Preferences.Width = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private void Defaults_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DrawingViewModel { IsTest: true } test)
            return;
        var defaults = new WorkspacePreferences();
        var current = test.Preferences;
        current.PenOnly = defaults.PenOnly;
        current.UsePressure = defaults.UsePressure;
        current.Width = defaults.Width;
        current.Smoothing = defaults.Smoothing;
        current.PressureCurve = defaults.PressureCurve;
        current.BarrelEraser = defaults.BarrelEraser;
        current.GridSpacing = defaults.GridSpacing;
        current.ReverseZoom = defaults.ReverseZoom;
        current.Snap = defaults.Snap;
        current.SnapGrid = defaults.SnapGrid;
        current.SnapEndpoints = defaults.SnapEndpoints;
        test.ShowGrid = defaults.CanvasGrid;
        test.SelectedIndex = defaults.DefaultInk;
        test.CustomColor = null;
        current.DefaultCustomColor = null;
        current.RecentColors = [];
        current.PartialErase = defaults.PartialErase;
        current.StraightenOnHold = defaults.StraightenOnHold;
        current.ToolKeys = defaults.ToolKeys;
        current.ShowInspector = defaults.ShowInspector;
        current.ShowStatusBar = defaults.ShowStatusBar;
        current.ShowPageEdges = defaults.ShowPageEdges;
        current.RecoverySeconds = defaults.RecoverySeconds;
        current.NewTabPaper = defaults.NewTabPaper;
        current.InspectorWidth = WorkspacePreferences.DefaultPanelWidth;
        current.EraserDiameter = defaults.EraserDiameter;
    }

    private void DismissOverlay_Click(object? sender, RoutedEventArgs e) => ShowKeys(false);

    private void OverlayKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            ShowKeys(false);
        else if (KeysOverlay.IsVisible && _keyIndex >= 0 && e.Key is >= Key.A and <= Key.Z and not Key.F &&
            e.KeyModifiers == KeyModifiers.None && DataContext is DrawingViewModel model)
        {
            model.Preferences.Reassign(_keyIndex, (char)('A' + (e.Key - Key.A)));
            _keyIndex = -1;
            UpdateKeyButtons(model);
        }
        else
            return;
        e.Handled = true;
    }

    private void EditKeys_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DrawingViewModel model)
            return;
        ShowKeys(true);
        KeyRows.Children.Clear();
        for (int i = 0; i < model.Tools.Count; i++)
        {
            int index = i;
            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, Height = 32,
                Classes = { "toolbar" },
                VerticalContentAlignment = VerticalAlignment.Center
            };
            button.Click += (_, _) => { _keyIndex = index; UpdateKeyButtons(model); button.Focus(); };
            KeyRows.Children.Add(button);
        }
        UpdateKeyButtons(model);
        KeyRows.Children[0].Focus();
    }

    private void ResetKeys_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is DrawingViewModel model)
        {
            model.Preferences.ToolKeys = WorkspacePreferences.DefaultKeys;
            _keyIndex = -1;
            UpdateKeyButtons(model);
        }
    }

    private void UpdateKeyButtons(DrawingViewModel model)
    {
        for (int i = 0; i < model.Tools.Count; i++)
        {
            string key = _keyIndex == i ? Strings.PressKey : model.Preferences.ToolKeys[i].ToString();
            ((Button)KeyRows.Children[i]).Content = $"{DrawingView.ToolName(model.Tools[i])}     ·     {key}";
        }
    }
}
