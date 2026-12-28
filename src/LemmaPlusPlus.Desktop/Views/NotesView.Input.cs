using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class NotesView
{
    private void TaskPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_trash || !e.GetCurrentPoint(NotesInput).Properties.IsLeftButtonPressed ||
            NotesInput.Text is not { Length: > 0 } text ||
            NotesInput.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault() is not { } presenter)
            return;

        var point = e.GetPosition(presenter);
        var layout = presenter.TextLayout;
        int at = layout.HitTestPoint(point).CharacterHit.FirstCharacterIndex;
        if (at < 0 || at + 1 >= text.Length || text[at] is not ('☐' or '☑') || text[at + 1] != ' ' ||
            (at > 0 && text[at - 1] is not ('\r' or '\n')) || !layout.HitTestTextPosition(at).Contains(point))
            return;
        Replace(at, 1, text[at] == '☐' ? "☑" : "☐", at + 2);
        e.Handled = true;
    }

    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.Control)
        {
            switch (e.Key)
            {
                case Key.N: New(); break;
                case Key.F: ShowList(_trash); break;
                case Key.S:
                    if (_sketch)
                        SaveDrawingRequested?.Invoke();
                    else
                        Flush();
                    break;
                case Key.Enter when NotesInput.IsFocused && !_trash: ToggleLine(true); break;
                default: return;
            }
        }
        else if (e.KeyModifiers == KeyModifiers.None)
        {
            if (e.Key == Key.Escape)
                CloseRequested?.Invoke();
            else if (e.Key == Key.Enter && NoteTitle.IsFocused)
                NotesInput.Focus();
            else if (e.Key == Key.Enter && Search.IsFocused &&
                     Cards.ItemsSource is NoteCard[] { Length: > 0 } results)
                Edit(results[0].Item);
            else if (e.Key != Key.Enter || !NotesInput.IsFocused || _trash || !ContinueList())
                return;
        }
        else
            return;
        e.Handled = true;
    }

    private static string Prefix(string line) =>
        line.StartsWith("☐ ", StringComparison.Ordinal) ? "☐ " :
        line.StartsWith("☑ ", StringComparison.Ordinal) ? "☑ " :
        line.StartsWith("• ", StringComparison.Ordinal) ? "• " : "";

    private (int Start, string Line) CurrentLine()
    {
        string text = NotesInput.Text ?? "";
        int at = Math.Clamp(NotesInput.CaretIndex, 0, text.Length);
        int start = text.AsSpan(0, at).LastIndexOfAny('\r', '\n') + 1;
        int length = text.AsSpan(start).IndexOfAny('\r', '\n');
        return (start, length < 0 ? text[start..] : text.Substring(start, length));
    }

    private void ToggleLine(bool task)
    {
        var (start, line) = CurrentLine();
        var prefix = Prefix(line);
        string replacement = task ? (prefix == "☐ " ? "☑ " : "☐ ") : (prefix == "• " ? "" : "• ");
        int caret = Math.Max(start + replacement.Length, NotesInput.CaretIndex + replacement.Length - prefix.Length);
        Replace(start, prefix.Length, replacement, caret);
    }

    private bool ContinueList()
    {
        if (NotesInput.SelectionStart != NotesInput.SelectionEnd)
            return false;
        var (start, line) = CurrentLine();
        var prefix = Prefix(line);
        if (prefix.Length == 0 || NotesInput.CaretIndex < start + prefix.Length)
            return false;
        if (line.Length == prefix.Length)
            Replace(start, prefix.Length, "", start);
        else
        {
            var next = Environment.NewLine + (prefix == "• " ? prefix : "☐ ");
            Replace(NotesInput.CaretIndex, 0, next, NotesInput.CaretIndex + next.Length);
        }
        return true;
    }

    private void Replace(int start, int count, string text, int caret)
    {
        if ((NotesInput.Text?.Length ?? 0) - count + text.Length > NotesInput.MaxLength)
            return;
        NotesInput.Focus();
        NotesInput.SelectionStart = start;
        NotesInput.SelectionEnd = start + count;
        NotesInput.SelectedText = text;
        NotesInput.SelectionStart = NotesInput.SelectionEnd = NotesInput.CaretIndex = caret;
    }
}
