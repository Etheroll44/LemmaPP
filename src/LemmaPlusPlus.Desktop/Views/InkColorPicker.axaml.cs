using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

public partial class InkColorPicker : UserControl
{
    private Color _draft;
    private double _hue, _saturation, _brightness;
    private bool _syncing;

    public InkColorPicker()
    {
        InitializeComponent();
        Trigger.Click += (_, _) => OpenPicker();
        Cancel.Click += (_, _) => Dismiss();
        Apply.Click += (_, _) => ApplyDraft();
        DataContextChanged += (_, _) =>
        {
            ClosePicker();
            ToolTip.SetTip(Trigger, DataContext is DrawingViewModel { IsTest: false }
                ? "Custom ink · RGB / HEX (Ctrl+Shift+C)" : "Custom ink · RGB / HEX");
        };
        DetachedFromVisualTree += (_, _) => ClosePicker();
        PickerRoot.AddHandler(KeyDownEvent, PickerKeyDown, RoutingStrategies.Tunnel);
        PickerPopup.Opened += (_, _) =>
        {
            HexBox.Focus();
            HexBox.SelectAll();
        };

        // TextChanged is deferred. Observe Text itself so Apply never commits a stale value.
        foreach (var box in new[] { HexBox, RedBox, GreenBox, BlueBox })
            box.PropertyChanged += (_, e) =>
            {
                if (!_syncing && e.Property == TextBox.TextProperty)
                    EditText(box);
            };
        foreach (var slider in new[] { Red, Green, Blue })
            slider.ValueChanged += (_, _) =>
            {
                if (!_syncing)
                    ShowColor(Color.FromRgb((byte)Red.Value, (byte)Green.Value, (byte)Blue.Value));
            };
        foreach (var area in new[] { Tone, HueStrip })
        {
            area.SizeChanged += (_, _) => PositionThumbs();
            area.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(area).Properties.IsLeftButtonPressed)
                    return;
                area.Focus();
                e.Pointer.Capture(area);
                PickAt(area, e.GetPosition(area));
                e.Handled = true;
            };
            area.PointerMoved += (_, e) =>
            {
                if (e.Pointer.Captured == area)
                    PickAt(area, e.GetPosition(area));
            };
            area.PointerReleased += (_, e) =>
            {
                if (e.Pointer.Captured == area)
                    e.Pointer.Capture(null);
            };
        }
    }

    public bool IsOpen => PickerPopup.IsOpen;

    public void OpenPicker()
    {
        if (IsOpen || DataContext is not DrawingViewModel model)
            return;
        var current = Color.FromUInt32(model.SelectedColor);
        OldInk.Background = new SolidColorBrush(current);
        _hue = 0;
        ShowColor(current);
        Swatches.Children.Clear();
        foreach (var argb in model.Preferences.RecentColors)
        {
            var color = Color.FromUInt32(argb);
            var swatch = new Button
            {
                Width = 30, Height = 30, CornerRadius = new(15), Padding = new(0),
                Background = new SolidColorBrush(color), BorderBrush = Brushes.Gray, BorderThickness = new(1)
            };
            ToolTip.SetTip(swatch, Hex(color));
            AutomationProperties.SetName(swatch, Hex(color));
            swatch.Click += (_, _) => ShowColor(color);
            Swatches.Children.Add(swatch);
        }
        Recents.IsVisible = Swatches.Children.Count > 0;
        PickerPopup.IsOpen = true;
    }

    public void ClosePicker() => PickerPopup.IsOpen = false;

    private void Dismiss()
    {
        ClosePicker();
        Trigger.Focus();
    }

    private void ApplyDraft()
    {
        if (!IsOpen || !Apply.IsEnabled || DataContext is not DrawingViewModel model)
            return;
        model.CustomColor = _draft.ToUInt32();
        model.Preferences.RememberColor(_draft.ToUInt32());
        Dismiss();
    }

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private void EditText(TextBox box)
    {
        if (box == HexBox)
        {
            var text = box.Text.AsSpan();
            if (text.StartsWith("#"))
                text = text[1..];
            if (text.Length == 6 && uint.TryParse(text, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out var rgb))
            {
                ShowColor(Color.FromUInt32(rgb | 0xFF000000), box);
                return;
            }
            Validation.Text = "Use #RRGGBB";
        }
        else
        {
            if (byte.TryParse(RedBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var r)
                && byte.TryParse(GreenBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var g)
                && byte.TryParse(BlueBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var b))
            {
                ShowColor(Color.FromRgb(r, g, b), box);
                return;
            }
            Validation.Text = "Use 0–255";
        }
        Apply.IsEnabled = false;
    }

    private void ShowColor(Color color, TextBox? editing = null, bool fromSpectrum = false)
    {
        _draft = color;
        if (!fromSpectrum)
        {
            var hsv = color.ToHsv();
            if (hsv.S > 0)
                _hue = hsv.H;
            _saturation = hsv.S;
            _brightness = hsv.V;
        }
        _syncing = true;
        try
        {
            if (editing != HexBox) HexBox.Text = Hex(color);
            if (editing != RedBox) RedBox.Text = color.R.ToString(CultureInfo.InvariantCulture);
            if (editing != GreenBox) GreenBox.Text = color.G.ToString(CultureInfo.InvariantCulture);
            if (editing != BlueBox) BlueBox.Text = color.B.ToString(CultureInfo.InvariantCulture);
            Red.Value = color.R;
            Green.Value = color.G;
            Blue.Value = color.B;
        }
        finally
        {
            _syncing = false;
        }
        Apply.IsEnabled = true;
        Validation.Text = "";
        NewInk.Background = new SolidColorBrush(color);
        ToneBase.Background = new SolidColorBrush(HsvColor.FromHsv(_hue, 1, 1).ToRgb());
        PositionThumbs();
    }

    private void PositionThumbs()
    {
        Canvas.SetLeft(ToneThumb, Tone.Bounds.Width * _saturation - ToneThumb.Width / 2);
        Canvas.SetTop(ToneThumb, Tone.Bounds.Height * (1 - _brightness) - ToneThumb.Height / 2);
        Canvas.SetTop(HueThumb, HueStrip.Bounds.Height * _hue / 360 - HueThumb.Height / 2);
    }

    private void PickAt(Grid area, Point point)
    {
        if (area == Tone)
        {
            _saturation = Math.Clamp(point.X / area.Bounds.Width, 0, 1);
            _brightness = Math.Clamp(1 - point.Y / area.Bounds.Height, 0, 1);
        }
        else
            _hue = 360 * Math.Clamp(point.Y / area.Bounds.Height, 0, 1);
        PreviewSpectrum();
    }

    // Keep HSV independent of RGB rounding, especially at pure black and white.
    private void PreviewSpectrum() =>
        ShowColor(HsvColor.FromHsv(_hue, _saturation, _brightness).ToRgb(), fromSpectrum: true);

    private void PickerKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            Dismiss();
        else if (e.Key == Key.Enter && e.Source is not Button)
            ApplyDraft();
        else if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right && (Tone.IsFocused || HueStrip.IsFocused))
        {
            var step = e.Key is Key.Left or Key.Up ? -1 : 1;
            if (HueStrip.IsFocused)
                _hue = Math.Clamp(_hue + step, 0, 360);
            else if (e.Key is Key.Left or Key.Right)
                _saturation = Math.Clamp(_saturation + step * 0.01, 0, 1);
            else
                _brightness = Math.Clamp(_brightness - step * 0.01, 0, 1);
            PreviewSpectrum();
        }
        else
            return;
        e.Handled = true;
    }
}
