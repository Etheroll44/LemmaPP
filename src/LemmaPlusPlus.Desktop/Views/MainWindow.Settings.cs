using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Threading;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class MainWindow
{
    private static readonly TimeSpan SlideTime = TimeSpan.FromMilliseconds(180);
    private readonly TranslateTransform _slide = new();
    private bool _closingSettings;
    private static bool AnimateDrawer => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;

    private void InitializeSettings()
    {
        SettingsDrawer.RenderTransform = _slide;
        Deactivated += (_, _) =>
        {
            if (SettingsLayer.IsVisible)
                SettingsPane.StopTest();
        };
        SettingsPane.CloseRequested += () => CloseSettings();
        SettingsShade.PointerPressed += (_, e) =>
        {
            e.Handled = true;
            if (!SettingsPane.IsPopupOpen)
                CloseSettings();
        };
    }

    private void OpenSettings()
    {
        if (SettingsLayer.IsVisible)
            return;
        Drawing.FinishStroke();
        // Keep the original screen and its data context mounted underneath the drawer.
        SettingsLayer.IsVisible = true;
        SettingsPane.Begin();
        if (!AnimateDrawer)
            return;

        _slide.Transitions = null;
        _slide.X = Bounds.Width * 0.4;
        _slide.Transitions = [new DoubleTransition
        {
            Property = TranslateTransform.XProperty,
            Duration = SlideTime,
            Easing = new CubicEaseOut()
        }];
        Dispatcher.UIThread.Post(() =>
        {
            if (!_closingSettings)
                _slide.X = 0;
        }, DispatcherPriority.Loaded);
    }

    private async void CloseSettings(bool immediate = false)
    {
        if (!SettingsLayer.IsVisible || (_closingSettings && !immediate))
            return;
        SettingsPane.Finish();
        SavePreferences();
        if (AnimateDrawer && !immediate)
        {
            _closingSettings = true;
            SettingsPane.IsHitTestVisible = false;
            _slide.X = SettingsDrawer.Bounds.Width + 24;
            await Task.Delay(SlideTime);
            if (!_closingSettings)
                return;
        }
        _closingSettings = false;
        SettingsLayer.IsVisible = false;
        SettingsPane.IsHitTestVisible = true;
        if (_home.IsEditing)
            Drawing.FocusPad();
        else
            SettingsButton.Focus();
    }
}
