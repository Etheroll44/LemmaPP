using Avalonia;
using Avalonia.Input;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class MainWindow
{
    private static bool NotesShortcut(KeyEventArgs e) =>
        e.Key == Key.N && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift);

    private void InitializeNotes(string? folder)
    {
        NotesPopup.Store = new NoteStore(folder);
        Drawing.NotesRequested += OpenNotes;
        HomeNotes.Click += (_, _) => OpenNotes();
        NotesOutside.PointerPressed += (_, e) =>
        {
            e.Handled = true;
            CloseNotes();
        };
        NotesPopup.CloseRequested += () => CloseNotes();
        NotesPopup.SaveDrawingRequested += () =>
        {
            if (CloseNotes())
                RequestSave(false);
        };
        SizeChanged += (_, _) => PositionNotes();
        Closing += (_, e) =>
        {
            if (!CloseNotes())
                e.Cancel = true;
        };
    }

    private void OpenNotes()
    {
        Drawing.FinishStroke();
        NotesLayer.IsVisible = true;
        PositionNotes();
        NotesPopup.Begin(_home.Active);
    }

    private void PositionNotes()
    {
        if (!NotesLayer.IsVisible)
            return;
        var anchor = _home.IsEditing ? Drawing.NotesAnchor : HomeNotes;
        var button = anchor.TranslatePoint(new Point(anchor.Bounds.Width, anchor.Bounds.Height), this);
        double x = Bounds.Width - NotesPopup.Width - 14;
        double y = 16;
        if (button is { } end && anchor.IsEffectivelyVisible)
        {
            if (_home.IsEditing)
            {
                x = end.X - NotesPopup.Width;
                y = end.Y + 8;
            }
            else
            {
                x = end.X + 16;
                y = Math.Min(end.Y - anchor.Bounds.Height, Math.Max(12, Bounds.Height - 502));
            }
        }
        x = Math.Clamp(x, 12, Math.Max(12, Bounds.Width - NotesPopup.Width - 12));
        y = Math.Clamp(y, 12, Math.Max(12, Bounds.Height - 350));
        NotesPopup.Margin = new Thickness(x, y, 0, 0);
        NotesPopup.Height = Math.Clamp(Bounds.Height - y - 12, 320, 490);
    }

    private bool CloseNotes()
    {
        if (!NotesLayer.IsVisible)
            return true;
        if (!NotesPopup.Finish())
            return false;
        NotesLayer.IsVisible = false;
        if (_home.IsEditing)
            Drawing.FocusPad();
        else
            HomeNotes.Focus();
        return true;
    }
}
