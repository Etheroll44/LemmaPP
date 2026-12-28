using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Desktop.Controls;

/// <summary>Use the actual paper renderer for the four template previews.</summary>
public sealed class PaperPreview : Control
{
    public static readonly StyledProperty<PaperKind> KindProperty =
        AvaloniaProperty.Register<PaperPreview, PaperKind>(nameof(Kind));

    public PaperKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    static PaperPreview() => AffectsRender<PaperPreview>(KindProperty);

    public override void Render(DrawingContext context) =>
        context.Custom(new PadFrame(new Rect(Bounds.Size), Kind, Kind != PaperKind.Blank,
            Bounds.Width < 60 ? 8 : 18, new Viewport(1, 4, 4)));
}
