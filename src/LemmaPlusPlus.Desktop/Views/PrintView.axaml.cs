using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Controls;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class PrintView : UserControl
{
    private DrawingViewModel? _drawing;
    private Sketch? _sketch;
    private ImmutableList<InkBounds>? _tileFrames;
    private PdfOptions _tileOptions;
    private bool _syncing;
    private bool _selectionOnly;
    internal Sketch? ExportSketch => _sketch;
    internal ImmutableList<InkBounds>? ExportFrames { get; private set; }

    public event Action? BackRequested;
    public bool IsExporting { get; private set; }

    public PrintView()
    {
        InitializeComponent();
        Stage.Changed += Refresh;
        Back.Click += (_, _) => Return();
        Export.Click += async (_, _) => await ExportAsync();
        PreviewMode.Click += (_, _) => Stage.SetPreview(true);
        FramesMode.Click += (_, _) => Stage.SetPreview(false);
        Previous.Click += (_, _) => Stage.Select(-1);
        Next.Click += (_, _) => Stage.Select(1);
        AddFrame.Click += (_, _) => Stage.ToggleAdd();
        Remove.Click += (_, _) => Stage.Remove();
        Earlier.Click += (_, _) => Stage.Reorder(-1);
        Later.Click += (_, _) => Stage.Reorder(1);
        Fit.Click += (_, _) => Stage.Fit();
        ZoomIn.Click += (_, _) => Stage.Zoom(1.25);
        ZoomOut.Click += (_, _) => Stage.Zoom(0.8);
        Undo.Click += (_, _) => Stage.Undo();
        Redo.Click += (_, _) => Stage.Undo(true);
        Format.SelectionChanged += (_, _) => Refresh();
        Orientation.SelectionChanged += (_, _) => Refresh();
        GridOption.IsCheckedChanged += (_, _) => Refresh();
        KeepPaper.IsCheckedChanged += (_, _) => Refresh();
        MatchSheets.IsCheckedChanged += (_, _) => Refresh();
        Scope.SelectionChanged += (_, _) => UpdateRange();
        RangeText.TextChanging += (_, _) => UpdateRange();
        Thumbnails.SelectionChanged += (_, _) =>
        {
            if (!_syncing && Thumbnails.SelectedIndex >= 0 && Thumbnails.SelectedIndex != Stage.Selected)
                Stage.Select(Thumbnails.SelectedIndex - Stage.Selected);
        };
    }

    public void Begin(DrawingViewModel drawing, bool selectionOnly = false)
    {
        Scope.SelectedIndex = 0;
        RangeText.Text = "";
        MatchSheets.IsChecked = true;
        _drawing = drawing;
        _selectionOnly = selectionOnly;
        _sketch = drawing.CaptureSketch();
        if (selectionOnly)
            _sketch = _sketch with
            {
                Title = _sketch.Title + " - selection",
                Strokes = drawing.Editor.CopySelection(),
                Notes = "",
                PrintFrames = []
            };
        DocumentTitle.Text = _sketch.Title;
        Stage.ReverseZoom = drawing.Preferences.ReverseZoom;
        Stage.Begin(_sketch, drawing.PageIndex);
        if (selectionOnly)
            Stage.SetPreview(true);
        Stage.Focus();
    }

    private void Return()
    {
        if (IsExporting)
            return;
        if (_drawing is not null && !_selectionOnly)
            _drawing.PageIndex = Math.Max(0, Stage.Selected);
        _drawing = null;
        _sketch = null;
        _tileFrames = ExportFrames = null;
        Thumbnails.ItemsSource = null;
        Stage.End();
        BackRequested?.Invoke();
    }

    public bool HandleKey(KeyEventArgs e)
    {
        if (IsExporting)
            return true;
        if (Format.IsDropDownOpen || Orientation.IsDropDownOpen || Scope.IsDropDownOpen)
            return false;
        if (RangeText.IsFocused && !(e.Key == Key.P && e.KeyModifiers.HasFlag(KeyModifiers.Control)))
        {
            if (e.Key is not (Key.Enter or Key.Escape))
                return false;
            Stage.Focus();
            return true;
        }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta))
        {
            switch (e.Key)
            {
                case Key.P: _ = ExportAsync(); break;
                case Key.Z: Stage.Undo(e.KeyModifiers.HasFlag(KeyModifiers.Shift)); break;
                case Key.Y: Stage.Undo(true); break;
                default: return false;
            }
        }
        else
        {
            switch (e.Key)
            {
                case Key.Escape:
                    if (!Stage.Cancel())
                        Return();
                    break;
                case Key.Delete: Stage.Remove(); break;
                case Key.F: Stage.Fit(); break;
                case Key.Left when Stage.IsFocused: Stage.Select(-1); break;
                case Key.Right when Stage.IsFocused: Stage.Select(1); break;
                default: return false;
            }
        }
        return true;
    }

    private void Refresh()
    {
        if (_drawing is null)
            return;
        if (!_selectionOnly)
            _drawing.PrintFrames = Stage.Frames;
        int n = Stage.Frames.Count;
        bool whole = n == 0;
        bool preview = Stage.Preview;
        int sheets = Stage.Frames.Count(frame => SheetFormat.Detect(frame).HasValue);
        MatchSheets.IsVisible = sheets > 0;
        bool match = sheets > 0 && MatchSheets.IsChecked == true;
        FallbackHint.IsVisible = match && sheets < n;
        Format.IsVisible = Orientation.IsVisible = !match || sheets < n;
        var options = new PdfOptions((PrintSize)Format.SelectedIndex, Orientation.SelectedIndex == 1,
            KeepPaper.IsChecked == true, GridOption.IsChecked == true, match);
        Stage.Options = options;
        Stage.InvalidateVisual();
        FramesMode.IsChecked = !preview;
        PreviewMode.IsChecked = preview;
        AddFrame.IsChecked = Stage.Adding;
        AddFrame.IsEnabled = n < PdfExporter.PageLimit;
        Count.Text = n <= 1 ? "1 page" : $"{n} pages";
        Current.Text = whole ? (_selectionOnly ? "Selection" : "Whole drawing") : $"Page {Stage.Selected + 1} of {n}";
        Remove.IsEnabled = !whole;
        Order.IsVisible = n > 1;
        Earlier.IsEnabled = Previous.IsEnabled = Stage.Selected > 0;
        Later.IsEnabled = Next.IsEnabled = !whole && Stage.Selected < n - 1;
        ZoomTools.IsVisible = !preview;
        Undo.IsEnabled = Stage.CanUndo;
        Redo.IsEnabled = Stage.CanRedo;
        History.IsVisible = !preview && (Stage.CanUndo || Stage.CanRedo);
        Instructions.Text = _selectionOnly ? "Only selected objects will be exported. Frames here are temporary."
            : whole
            ? "Export the entire drawing or drag a frame to choose a region."
            : "Each frame becomes one page. Remove all frames to export the entire drawing.";
        Hint.Text = preview ? "PDF preview   ·   Each page fits inside a 10 mm margin."
            : Stage.Adding ? "Drag anywhere to add a page. Esc cancels."
            : whole ? "Drag to frame a page   ·   Right-drag to pan"
            : "Drag frames to move or corners to resize   ·   Right-drag to pan";
        var size = whole ? options.PageSize : options.ForFrame(Stage.Frames[Stage.Selected]).PageSize;
        Dimensions.Text = $"{size.Width * 25.4 / 72:0} × {size.Height * 25.4 / 72:0} mm   ·   10 mm margin";
        ColorNote.Text = options.KeepPaper ? "Use the drawing’s original paper and ink colors."
            : "White paper with light ink darkened for readability.";
        UpdateThumbnails(options);
        UpdateRange();
        Message.IsVisible = false;
    }

    private void UpdateThumbnails(PdfOptions options)
    {
        Thumbnails.IsVisible = Stage.Preview && Stage.Frames.Count > 1;
        if (!Thumbnails.IsVisible || _sketch is not { } sketch)
            return;
        _syncing = true;
        try
        {
            if (_tileFrames != Stage.Frames || options != _tileOptions)
            {
                _tileFrames = Stage.Frames;
                _tileOptions = options;
                Thumbnails.ItemsSource = Stage.Frames.Select((frame, i) =>
                    new PrintTile(i + 1, sketch, frame, options)).ToArray();
            }
            Thumbnails.SelectedIndex = Stage.Selected;
            Thumbnails.ScrollIntoView(Stage.Selected);
        }
        finally { _syncing = false; }
    }

    private void UpdateRange()
    {
        if (_drawing is null)
            return;
        var frames = Stage.Frames;
        PageSelection.IsVisible = frames.Count > 1 || Scope.SelectedIndex != 0;
        RangeText.IsVisible = Scope.SelectedIndex == 2;
        ExportFrames = Scope.SelectedIndex switch
        {
            1 => frames.IsEmpty ? null : [frames[Stage.Selected]],
            2 => PageRange.Resolve(frames, RangeText.Text ?? ""),
            _ => frames
        };
        // An empty frame list means the entire drawing. Never pass an invalid range as an empty list.
        Export.IsEnabled = ExportFrames is not null;
        RangeStatus.IsVisible = Scope.SelectedIndex != 0;
        RangeStatus.Foreground = ExportFrames is null ? Brushes.LightSalmon : Brushes.LightGray;
        RangeStatus.Text = ExportFrames switch
        {
            null when frames.IsEmpty => "Choose All pages to export the drawing.",
            null => $"Use numbers from 1 to {frames.Count}, up to {PdfExporter.PageLimit} pages.",
            _ when Scope.SelectedIndex == 1 => $"Only page {Stage.Selected + 1} will be exported.",
            { Count: 1 } => "1 page in the PDF.",
            { Count: var count } => $"{count} pages in the order entered."
        };
    }

    private void Notice(string text, bool error = false)
    {
        Feedback.Text = text;
        Feedback.Foreground = error ? Brushes.LightSalmon : Brushes.White;
        Message.IsVisible = true;
    }

    private async Task ExportAsync()
    {
        if (IsExporting || _sketch is not { } sketch || ExportFrames is not { } frames ||
            TopLevel.GetTopLevel(this) is not { } top)
            return;

        IsExporting = true;
        PrintContent.IsEnabled = false;
        try
        {
            var name = string.Concat(sketch.Title.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
            using var file = await top.StorageProvider.SaveFilePickerAsync(new()
            {
                Title = "Export PDF",
                FileTypeChoices = [new FilePickerFileType("PDF document") { Patterns = ["*.pdf"] }],
                SuggestedFileName = (name.Length == 0 ? "Drawing" : name) + ".pdf",
                DefaultExtension = "pdf",
                ShowOverwritePrompt = true
            });
            if (file is null)
                return;
            if (file.TryGetLocalPath() is not { } path || !path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                Notice("Choose a local file ending in .pdf.", true);
                return;
            }
            var expected = FileStamp.Read(path);
            var options = Stage.Options;
            Notice("Exporting PDF…");
            await Task.Run(() => PdfExporter.Save(path, sketch, frames, options, expected));
            Notice($"PDF saved to {path}");
        }
        catch (OperationCanceledException) { }
        catch (FileChangedException)
        {
            Notice("The file changed during export. Choose a different name or try again.", true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
            or ArgumentException or InvalidOperationException or InvalidDataException)
        {
            Notice($"Could not export PDF. {ex.Message}", true);
        }
        finally
        {
            PrintContent.IsEnabled = true;
            IsExporting = false;
        }
    }
}
