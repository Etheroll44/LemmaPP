using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

internal sealed record NoteCard(Note Item, IBrush Tint)
{
    public string Heading => (Item.Pinned ? "Pinned   ·   " : "") +
        (string.IsNullOrWhiteSpace(Item.Title) ? FirstLine : Item.Title.Trim());
    private string FirstLine => Item.Body.Trim().Split(['\r', '\n'], 2)[0] is { Length: > 0 } line ? line : "Untitled";
    public string Preview
    {
        get
        {
            string body = Item.Body.Trim();
            if (string.IsNullOrWhiteSpace(Item.Title) && body.Length >= FirstLine.Length)
                body = body[FirstLine.Length..].Trim();
            return body.Length > 0 ? body[..Math.Min(body.Length, 120)].ReplaceLineEndings(" ") : "No additional text";
        }
    }
    public string When => Item.Updated.LocalDateTime.ToString(
        Item.Updated.LocalDateTime.Date == DateTime.Today ? "HH:mm" : "dd MMM");
}

public sealed partial class NotesView : UserControl
{
    private static readonly IBrush[] Tints = new[] { "#B69AFF", "#82DCC5", "#FFCA7D", "#FF928F", "#8BBEFF" }
        .Select(Brush.Parse).ToArray();
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private DrawingViewModel? _drawing;
    private Note? _current;
    private bool _updating, _dirty, _sketch, _trash, _confirmDelete, _confirmDiscard;
    internal NoteStore Store { get; set; } = new(null);
    internal event Action? CloseRequested;
    internal event Action? SaveDrawingRequested;

    public NotesView()
    {
        InitializeComponent();
        _save.Tick += (_, _) => Flush();
        NewNote.Click += (_, _) => New();
        Personal.Click += (_, _) => ShowList();
        SketchNote.Click += (_, _) => OpenSketch();
        Trash.Click += (_, _) => ShowList(true);
        ToList.Click += (_, _) => ShowList(_current?.Trashed == true);
        CloseNotes.Click += (_, _) => CloseRequested?.Invoke();
        Search.TextChanging += (_, _) => { if (Library.IsVisible) RefreshList(); };
        NoteTitle.TextChanging += (_, _) => TextEdited();
        NotesInput.TextChanging += (_, _) => TextEdited();
        NotesInput.AddHandler(PointerPressedEvent, TaskPressed, RoutingStrategies.Tunnel);
        Pin.Click += (_, _) => { if (_current is { } n) Change(n with { Pinned = !n.Pinned }); };
        Color.Click += (_, _) => { if (_current is { } n) Change(n with { Color = (n.Color + 1) % Tints.Length }); };
        Remove.Click += (_, _) => TrashCurrent(true);
        Restore.Click += (_, _) => TrashCurrent(false);
        Purge.Click += (_, _) => DeleteCurrent();
        SaveCopy.Click += (_, _) => SaveAsCopy();
        Discard.Click += (_, _) =>
        {
            if (!_confirmDiscard)
            {
                _confirmDiscard = true;
                Discard.Content = "Confirm";
                Warning.Text = "Discard unsaved changes?";
                return;
            }
            _dirty = false;
            _save.Stop();
            Store.Load();
            ShowList();
        };
        Checklist.Click += (_, _) => ToggleLine(true);
        Bullet.Click += (_, _) => ToggleLine(false);
        AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);
    }

    internal void Begin(DrawingViewModel? drawing)
    {
        _drawing = drawing;
        Store.Load();
        Scopes.IsVisible = drawing is not null;
        SketchNote.Content = string.IsNullOrWhiteSpace(drawing?.Notes) ? "This drawing" : "This drawing  •";
        if (Store.Find(false).Any() || Store.Find(true).Any() || Store.ReadWarning)
            ShowList();
        else
            New();
    }

    internal bool Finish()
    {
        if (!Flush())
            return false;
        _drawing = null;
        _current = null;
        _sketch = false;
        Cards.ItemsSource = null;
        ResetInput(NoteTitle, "");
        ResetInput(NotesInput, "");
        return true;
    }

    private void ShowList(bool trash = false)
    {
        if (!Flush())
            return;
        _current = null;
        _sketch = false;
        _trash = trash;
        SetMode(false);
        Search.Text = "";
        RefreshList();
        UpdateLayout();
        Search.Focus();
    }

    private void RefreshList()
    {
        var items = Store.Find(_trash, Search.Text ?? "").Select(n => new NoteCard(n, Tints[n.Color])).ToArray();
        Cards.ItemsSource = items;
        CardsScroll.Offset = default;
        Empty.IsVisible = items.Length == 0;
        Empty.Text = !string.IsNullOrWhiteSpace(Search.Text) ? "No matching notes" :
            _trash ? "Trash is empty" : "No notes yet. Choose + New to start.";
        Status.Text = Store.ReadWarning ? "Some notes could not be read." :
            _trash ? "Open a note to restore or delete it." : Store.IsTemporary ? "Session only" : "On this device";
        Count.Text = items.Length == 1 ? "1 note" : $"{items.Length} notes";
    }

    private void Card_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: NoteCard card })
            Edit(card.Item);
    }

    private void New()
    {
        if (Flush())
            Edit(Note.Blank());
    }

    private void OpenSketch()
    {
        if (_drawing is not null && !_sketch && Flush())
            Edit(null);
    }

    private void Edit(Note? note)
    {
        _current = note;
        _sketch = note is null;
        _trash = note?.Trashed == true;
        SetMode(true);
        _confirmDelete = false;
        Purge.Content = "Delete forever";
        NoteTitle.IsVisible = !_sketch;
        NoteTitle.IsReadOnly = NotesInput.IsReadOnly = _trash;
        Tools.IsVisible = !_trash;
        TrashTools.IsVisible = _trash;
        Pin.IsVisible = Remove.IsVisible = Color.IsVisible = !_sketch;
        ResetInput(NoteTitle, note?.Title ?? "");
        ResetInput(NotesInput, note?.Body ?? _drawing?.Notes ?? "");
        UpdateActions();
        SavedStatus();
        UpdateLayout();
        NotesInput.Focus();
    }

    private void SetMode(bool editing)
    {
        Library.IsVisible = !editing;
        Editor.IsVisible = editing;
        ToList.IsVisible = editing || _trash;
        Trash.IsVisible = !editing && !_trash;
        Failure.IsVisible = false;
        Personal.Classes.Set("active", !_sketch);
        SketchNote.Classes.Set("active", _sketch);
        Heading.Text = _sketch ? _drawing!.Title : _trash ? "Trash" :
            !editing ? "Notes" : Store.Contains(_current!.Id) ? "Edit note" : "New note";
    }

    private void ResetInput(TextBox input, string text)
    {
        // Never allow Ctrl+Z to bring a previous note into a different editor.
        _updating = true;
        input.IsUndoEnabled = false;
        input.Text = text;
        input.SelectionStart = input.SelectionEnd = input.CaretIndex = text.Length;
        input.IsUndoEnabled = true;
        _updating = false;
    }

    private void TextEdited()
    {
        if (_updating || _trash || !Editor.IsVisible)
            return;
        var body = NotesInput.Text ?? "";
        if (_sketch && _drawing is not null)
        {
            _drawing.Notes = body;
            SavedStatus();
        }
        else if (_current is { } note)
            Change(note with { Title = NoteTitle.Text ?? "", Body = body });
    }

    private void Change(Note note)
    {
        _confirmDiscard = false;
        Discard.Content = "Discard";
        _current = note with { Updated = DateTimeOffset.UtcNow };
        _dirty = Store.Contains(note.Id) || !note.IsEmpty;
        UpdateActions();
        _save.Stop();
        if (_dirty)
        {
            Status.Text = "Saving…";
            _save.Start();
        }
        else
            SavedStatus();
    }

    private void UpdateActions()
    {
        if (_current is not { } note)
            return;
        Dot.Fill = Tints[note.Color];
        PinMark.Fill = note.Pinned ? Tints[note.Color] : null;
        ToolTip.SetTip(Pin, note.Pinned ? "Unpin note" : "Pin note");
        Remove.IsEnabled = !note.IsEmpty || Store.Contains(note.Id);
        Count.Text = $"{note.Body.Length:N0} / 65,536";
    }

    private void SavedStatus()
    {
        if (_sketch)
        {
            Status.Text = "Part of this drawing · Ctrl+S to save";
            Count.Text = $"{_drawing!.Notes.Length:N0} / 65,536";
            SketchNote.Content = _drawing.Notes.Length == 0 ? "This drawing" : "This drawing  •";
            return;
        }
        if (_current is not { } note)
            return;
        Status.Text = _trash ? "In trash" : Store.IsTemporary ? "Session only · No storage folder" :
            !Store.Contains(note.Id) ? "Autosaves on this device" :
            $"Saved on this device · {note.Updated.LocalDateTime:HH:mm}";
    }

    private bool Flush()
    {
        _save.Stop();
        if (!_dirty || _current is not { } note)
            return true;
        try
        {
            Store.Save(note);
            _dirty = false;
            Failure.IsVisible = false;
            Heading.Text = "Note";
            SavedStatus();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Status.Text = "Unsaved changes";
            Failure.IsVisible = SaveCopy.IsVisible = Discard.IsVisible = true;
            Warning.Text = _confirmDiscard ? "Discard unsaved changes?" : "Couldn’t save. Try Ctrl+S or save a copy.";
            return false;
        }
    }

    private void SaveAsCopy()
    {
        if (_current is not { } note)
            return;
        _current = note with { Id = Guid.NewGuid(), Updated = DateTimeOffset.UtcNow, Trashed = false };
        if (Flush())
        {
            Store.Load();
            Edit(_current);
        }
        else
            _current = note;
    }

    private void TrashCurrent(bool trash)
    {
        if (_current is not { } note)
            return;
        _current = note with { Trashed = trash, Updated = DateTimeOffset.UtcNow };
        _dirty = true;
        if (Flush())
            ShowList();
        else
            _current = note;
    }

    private void DeleteCurrent()
    {
        if (_current is not { Trashed: true } note)
            return;
        if (!_confirmDelete)
        {
            _confirmDelete = true;
            Purge.Content = "Confirm deletion";
            return;
        }
        try
        {
            Store.Delete(note);
            ShowList(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Failure.IsVisible = true;
            SaveCopy.IsVisible = Discard.IsVisible = false;
            Warning.Text = "Couldn’t delete this note. Reopen Notes to refresh.";
        }
    }
}
