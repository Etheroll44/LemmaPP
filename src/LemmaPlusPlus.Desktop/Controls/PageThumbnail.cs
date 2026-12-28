using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Controls;

internal sealed record PrintTile(int Number, Sketch Drawing, InkBounds Frame, PdfOptions Options);

public sealed class PageThumbnail : Control
{
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (DataContext is PrintTile tile)
            context.Custom(new PrintStage.PreviewPage(new Rect(Bounds.Size), tile.Drawing, tile.Frame,
                tile.Options.ForFrame(tile.Frame), padding: 3));
    }
}
