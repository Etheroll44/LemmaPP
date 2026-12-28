using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Views;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [AvaloniaFact]
    public async Task PersonalNotesAutosaveSearchAndReopenFromHomeWithoutChangingTheSketch()
    {
        using var disk = new Workspace();
        File.Copy(Path.Combine(AppContext.BaseDirectory, "right-triangle.lemma"), disk.First);
        var window = disk.CreateWindow(disk.First);
        window.Show();
        await Ready(window);
        var view = window.FindControl<DrawingView>("Drawing")!;
        var sketch = Assert.IsType<DrawingViewModel>(view.DataContext);
        var tool = sketch.Tool;
        var viewport = sketch.View;
        var popup = window.FindControl<NotesView>("NotesPopup")!;
        var button = view.FindControl<Button>("NotesButton")!;
        var title = popup.FindControl<TextBox>("NoteTitle")!;
        var input = popup.FindControl<TextBox>("NotesInput")!;
        void Press(string name) => Click(window, popup.FindControl<Button>(name)!);
        Click(window, button);
        Assert.True(input.IsFocused, $"Focused {window.FocusManager?.GetFocusedElement()}, visible {input.IsEffectivelyVisible}, size {input.Bounds}");
        Assert.True(popup.TranslatePoint(default, window)!.Value.Y >= button.TranslatePoint(new Point(0, button.Bounds.Height), window)!.Value.Y);
        Click(window, title);
        window.KeyTextInput("Geometry review");
        KeyStroke(window, PhysicalKey.Enter);
        Assert.True(input.IsFocused);
        window.KeyTextInput("Practice for Friday");
        KeyStroke(window, PhysicalKey.Enter);
        KeyStroke(window, PhysicalKey.Enter, RawInputModifiers.Control);
        window.KeyTextInput("Draw a right triangle");
        KeyStroke(window, PhysicalKey.Enter, RawInputModifiers.Control);
        KeyStroke(window, PhysicalKey.Enter);
        window.KeyTextInput("Check the circumradius");
        Assert.Contains("☑ Draw a right triangle", input.Text);
        Assert.Contains("☐ Check the circumradius", input.Text);
        window.UpdateLayout();
        var presenter = input.GetVisualDescendants().OfType<TextPresenter>().First();
        var check = presenter.TextLayout.HitTestTextPosition(input.Text!.IndexOf('☐')).Center;
        Tap(window, presenter.TranslatePoint(check, window)!.Value);
        Assert.Contains("☑ Check the circumradius", input.Text);
        Tap(window, presenter.TranslatePoint(check, window)!.Value);
        Assert.Contains("☐ Check the circumradius", input.Text);
        Press("Pin");
        Press("Color");
        var local = new NoteStore(Path.GetDirectoryName(disk.First));
        for (int i = 0; i < 80; i++)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
            local.Load();
            if (local.Find(false).Any(n => n.Pinned && n.Color == 1))
                break;
        }
        var original = Assert.Single(local.Find(false));
        Assert.True(original.Pinned);
        Assert.Equal(1, original.Color);
        Assert.Equal(input.Text, original.Body);
        Capture(window, "LEMMA_NOTE_EDIT_SCREENSHOT");
        KeyStroke(window, PhysicalKey.N, RawInputModifiers.Control);
        KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
        Assert.True(string.IsNullOrEmpty(input.Text));
        window.KeyTextInput("Формулы на завтра");
        KeyStroke(window, PhysicalKey.Enter);
        window.KeyTextInput("Повторить свойства окружности");
        Press("NewNote");
        window.KeyTextInput("Exam checklist");
        KeyStroke(window, PhysicalKey.Enter);
        window.KeyTextInput("Pack pencils and a ruler");
        Press("Color");
        Press("Color");
        Press("ToList");
        var cards = popup.FindControl<ItemsControl>("Cards")!;
        Assert.Equal(3, cards.ItemCount);
        Assert.Equal(original, Assert.IsType<NoteCard>(cards.Items[0]).Item);
        Capture(window, "LEMMA_NOTE_LIST_SCREENSHOT");
        window.KeyTextInput("СВОЙСТВА");
        window.UpdateLayout();
        Assert.Equal(1, cards.ItemCount);
        KeyStroke(window, PhysicalKey.Enter);
        Assert.Contains("Формулы", input.Text);
        KeyStroke(window, PhysicalKey.E);
        Assert.Equal(tool, sketch.Tool);
        window.KeyTextInput("!");
        Tap(window, new Point(230, 290));
        Assert.False(popup.IsEffectivelyVisible);
        Assert.Equal(viewport, sketch.View);
        Assert.Empty(sketch.Notes);
        Assert.False(sketch.IsDirty);
        window.Close();

        window = disk.CreateWindow();
        window.Show();
        popup = window.FindControl<NotesView>("NotesPopup")!;
        Click(window, window.FindControl<Button>("HomeNotes")!);
        Assert.False(popup.FindControl<Button>("SketchNote")!.IsEffectivelyVisible);
        window.KeyTextInput("окружности");
        window.UpdateLayout();
        Click(window, Assert.Single(popup.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("card")));
        Assert.EndsWith("окружности!", popup.FindControl<TextBox>("NotesInput")!.Text);
        Press("Remove");
        Press("Trash");
        KeyStroke(window, PhysicalKey.Enter);
        Assert.True(popup.FindControl<TextBox>("NotesInput")!.IsReadOnly);
        Press("Restore");
        Assert.Equal(3, popup.FindControl<ItemsControl>("Cards")!.ItemCount);
        window.Close();
    }

    [AvaloniaFact]
    public void NotesInCompactEditorAcceptTextWithoutFiringDrawingShortcutsAndSaveOnClose()
    {
        using var disk = new Workspace();
        var window = disk.CreateWindow();
        window.Width = 780;
        window.Height = 530;
        window.Show();
        var (view, sketch, _) = OpenDrawing(window, "CanvasButton");
        Click(window, view.FindControl<Button>("NotesButton")!);
        var popup = window.FindControl<NotesView>("NotesPopup")!;
        var field = popup.FindControl<TextBox>("NotesInput")!;
        Assert.True(field.IsFocused, $"Focused {window.FocusManager?.GetFocusedElement()}, visible {field.IsEffectivelyVisible}, size {field.Bounds}");
        var bottomRight = popup.TranslatePoint(new Point(popup.Bounds.Width, popup.Bounds.Height), window)!.Value;
        Assert.True(bottomRight.X < window.Bounds.Width && bottomRight.Y < window.Bounds.Height);
        KeyStroke(window, PhysicalKey.E);
        KeyStroke(window, PhysicalKey.P, RawInputModifiers.Control);
        window.KeyTextInput("Задача 12");
        KeyStroke(window, PhysicalKey.Enter);
        window.KeyTextInput("Найти x + y");
        Assert.Equal(DrawingTool.Pen, sketch.Tool);
        Assert.False(window.FindControl<PrintView>("Print")!.IsVisible);
        Assert.False(sketch.IsDirty);
        Capture(window, "LEMMA_NOTE_SMALL_SCREENSHOT");
        window.Close();
        var storage = new NoteStore(Path.GetDirectoryName(disk.First));
        storage.Load();
        Assert.Equal("Задача 12\nНайти x + y", Assert.Single(storage.Find(false)).Body.ReplaceLineEndings("\n"));
    }

    [AvaloniaFact]
    public void ConflictingNotesCanBeSavedAsACopyWithoutLosingEitherVersion()
    {
        using var disk = new Workspace();
        var storage = new NoteStore(Path.GetDirectoryName(disk.First));
        var source = Note.Blank() with { Body = "Initial" };
        storage.Save(source);
        var window = disk.CreateWindow();
        window.Show();
        KeyStroke(window, PhysicalKey.N, RawInputModifiers.Control | RawInputModifiers.Shift);
        var popup = window.FindControl<NotesView>("NotesPopup")!;
        KeyStroke(window, PhysicalKey.Enter);
        storage.Save(source with { Body = "External edit" });
        window.KeyTextInput(" local");
        KeyStroke(window, PhysicalKey.Escape);
        Assert.True(popup.FindControl<Button>("SaveCopy")!.IsEffectivelyVisible);
        Click(window, popup.FindControl<Button>("SaveCopy")!);
        KeyStroke(window, PhysicalKey.Escape);
        Assert.False(popup.IsEffectivelyVisible);
        storage.Load();
        Assert.Equal(2, storage.Find(false).Count());
        Assert.Equal("External edit", Assert.Single(storage.Find(false, "external")).Body);
        Assert.Equal("Initial local", Assert.Single(storage.Find(false, "local")).Body);
        window.Close();
    }

    [Fact]
    public void NoteStorePreservesConcurrentEditsAndSkipsBrokenFiles()
    {
        using var disk = new Workspace();
        var root = Path.GetDirectoryName(disk.First)!;
        var first = new NoteStore(root);
        var second = new NoteStore(root);
        var note = Note.Blank() with { Body = "initial" };
        first.Save(note);
        second.Load();
        first.Save(note with { Body = "latest" });
        Assert.Throws<IOException>(() => second.Save(note with { Body = "stale" }));
        File.WriteAllText(Path.Combine(root, "Notes", $"{Guid.NewGuid():N}.json"), "{");
        second.Load();
        Assert.True(second.ReadWarning);
        var last = Assert.Single(second.Find(false));
        Assert.Equal("latest", last.Body);
        Assert.Throws<InvalidOperationException>(() => second.Delete(last));
        var discarded = last with { Trashed = true };
        second.Save(discarded);
        second.Delete(discarded);
        second.Load();
        Assert.Empty(second.Find(true));
        Assert.Empty(second.Find(false));
    }
}
