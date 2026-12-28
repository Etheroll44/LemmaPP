using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class DrawingView
{
    internal bool IsEnteringDimensions => ShapeLength.IsFocused || ShapeAngle.IsFocused;
    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private void InitializeDimensions()
    {
        MultiPick.IsCheckedChanged += (_, _) => PenPad.AddToSelection = MultiPick.IsChecked == true;
        AngleLock.IsCheckedChanged += (_, _) => PenPad.LockAngles = AngleLock.IsChecked == true;
        PenPad.Measuring += shape =>
        {
            MeasureBadge.IsVisible = shape is not null;
            if (shape is null || DataContext is not DrawingViewModel model)
                return;
            var measure = GeometryMeasure.Between(shape.Points[0], shape.Points[^1]);
            double size = measure.Length / model.GridSpacing;
            MeasureText.Text = shape.Kind == StrokeKind.Circle
                ? $"Radius  {size:0.##}    ·    Diameter  {2 * size:0.##}    ·    grid units"
                : $"Length  {size:0.##} grid units    ·    {measure.Degrees:0.##}°";
        };
        DimensionCard.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (!IsEnteringDimensions)
                return;
            if (e.Key == Key.Enter)
                ApplyShape();
            else if (e.Key == Key.Escape)
            {
                LoadDimensions();
                FocusPad();
            }
            else
                return;
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }

    private static string ConstructionName(ConstructionKind kind) => kind switch
    {
        ConstructionKind.Midpoint => "Mark midpoint",
        ConstructionKind.PerpendicularBisector => "Perp. bisector",
        ConstructionKind.Join => "Connect points",
        ConstructionKind.Perpendicular => "Drop perpendicular",
        ConstructionKind.Parallel => "Draw parallel",
        ConstructionKind.Intersection => "Mark intersection",
        ConstructionKind.AngleBisector => "Bisect angle",
        ConstructionKind.Center => "Mark center",
        ConstructionKind.Radius => "Draw radius",
        ConstructionKind.Circumcircle => "Circumcircle",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private void LoadConstructions()
    {
        PenPad.PreviewConstruction(null);
        ConstructionButtons.Children.Clear();
        if (DataContext is not DrawingViewModel model || model.Guide == ConstructionGuide.Empty)
        {
            ConstructionPanel.IsVisible = false;
            return;
        }
        ConstructionPanel.IsVisible = true;
        ConstructionTitle.Text = model.Guide.Angle is double degrees
            ? $"Angle   {degrees:0.##}°" : "Construct";
        foreach (var choice in model.Guide.Choices)
        {
            var button = new Button
            {
                Content = ConstructionName(choice.Kind),
                Classes = { "toolbar" },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            // After a click the next tool may appear under the stationary pointer.
            button.PointerMoved += (_, _) =>
            {
                if (PenPad.ConstructionPreview is null)
                    PenPad.PreviewConstruction(choice);
            };
            button.PointerExited += (_, _) => PenPad.PreviewConstruction(null);
            button.Click += (_, _) => Construct(model, choice);
            ConstructionButtons.Children.Add(button);
        }
    }

    private void Construct(DrawingViewModel model, Construction choice)
    {
        if (DataContext != model || !model.Guide.Choices.Contains(choice))
            return;
        MultiPick.IsChecked = false;
        PenPad.Edit(editor => editor.Construct(choice, new(model.SelectedColor, (float)model.Preferences.Width)));
    }

    private void LoadDimensions()
    {
        DimensionError.IsVisible = false;
        if (DataContext is not DrawingViewModel { SelectedShape: { } shape } model)
        {
            DimensionCard.IsVisible = false;
            return;
        }
        var measure = GeometryMeasure.Between(shape.Points[0], shape.Points[^1]);
        bool segment = shape.Kind == StrokeKind.Segment;
        DimensionCard.IsVisible = true;
        ShapeTitle.Text = segment ? "Segment" : "Circle";
        LengthLabel.Text = segment ? "Length (grid units)" : "Radius (grid units)";
        ShapeLength.Text = Number(measure.Length / model.GridSpacing);
        ShapeAngle.Text = Number(measure.Degrees);
        AngleRow.IsVisible = segment;
        ShapeHelp.Text = $"1 unit = {Number(model.GridSpacing)} canvas px. " + (segment
            ? "0° points right, 90° up. Start stays fixed."
            : $"Diameter {Number(2 * measure.Length / model.GridSpacing)} units. Center stays fixed.");
    }

    private void Dimensions_Click(object? sender, RoutedEventArgs e) => ApplyShape();

    private void ApplyShape()
    {
        if (DataContext is not DrawingViewModel { SelectedShape: { } shape } model)
            return;
        static bool Read(string? text, out double value) =>
            double.TryParse(text?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);

        var before = GeometryMeasure.Between(shape.Points[0], shape.Points[^1]);
        double length = before.Length, degrees = before.Degrees;
        // Preserve the exact component that the user left alone, even for an irrational length.
        if (ShapeLength.Text != Number(length / model.GridSpacing))
        {
            if (!Read(ShapeLength.Text, out double size) || size <= 0)
            {
                ShowError("Enter a positive size.");
                return;
            }
            length = size * model.GridSpacing;
        }
        if (shape.Kind == StrokeKind.Segment && ShapeAngle.Text != Number(degrees) &&
            !Read(ShapeAngle.Text, out degrees))
        {
            ShowError("Enter an angle in degrees.");
            return;
        }
        var measure = new GeometryMeasure(length, degrees % 360);
        if (measure.Resize(shape) is not { } replacement)
        {
            ShowError("Size is outside the drawing range.");
            return;
        }
        if (measure == before || replacement.Points[^1] == shape.Points[^1])
        {
            LoadDimensions();
            FocusPad();
            return;
        }
        PenPad.Edit(editor => editor.ReplaceSelected(replacement));

        void ShowError(string message)
        {
            DimensionError.Text = message;
            DimensionError.IsVisible = true;
        }
    }
}
