using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Desktop.Formulas;
using LemmaPlusPlus.Desktop.Views;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Tests;

public partial class MainWindowTests
{
    [Fact]
    public void FormulaCatalogContainsUniqueTypesetEntriesAndRussianSearchAliases()
    {
        Assert.Equal(100, FormulaCatalog.All.Length);
        Assert.Equal(100, FormulaCatalog.All.Select(f => f.Id).Distinct().Count());
        foreach (var item in FormulaCatalog.All)
        {
            var stamp = StampFactory.CreateText(item.Label, default, 24, 0xff000000);
            Assert.False(StampFactory.HasMathFallback(stamp), item.Title);
            Assert.Equal(item.Label, stamp.Stamp!.Text);
            Assert.NotEmpty(item.Conditions);
            Assert.NotEmpty(item.Aliases);
        }
        Assert.Equal("ball", Assert.Single(FormulaCatalog.Find("ШАРА объём")).Id);
        Assert.Equal("heron", Assert.Single(FormulaCatalog.Find("герон")).Id);
        Assert.Empty(FormulaCatalog.Find("герон", "Algebra"));
        Assert.True(StampFactory.HasMathFallback(StampFactory.CreateText(@"$\unknown{x}$", default, 18, 0xff000000)));
    }

    [AvaloniaFact]
    public async Task FormulaSearchFavoritesAndInsertionSurviveRestart()
    {
        using var disk = new Workspace();
        var store = new SettingsStore(Path.ChangeExtension(disk.First, ".json"));
        var window = new MainWindow(store, disk.Library, disk) { Width = 780, Height = 530 };
        window.Show();
        var (view, sketch, _) = OpenDrawing(window, "CanvasButton");
        var library = view.FindControl<FormulaLibrary>("Catalog")!;
        KeyStroke(window, PhysicalKey.M, RawInputModifiers.Control);
        Assert.True(library.FindControl<TextBox>("Search")!.IsFocused);
        window.KeyTextInput("герон");
        window.UpdateLayout();
        var list = library.FindControl<ListBox>("Results")!;
        Assert.Equal(1, list.ItemCount);
        Assert.Equal("heron", Assert.IsType<FormulaEntry>(list.SelectedItem).Id);
        Click(window, library.FindControl<Button>("Star")!);
        Capture(window, "LEMMA_CATALOG_SMALL_SCREENSHOT");
        Click(window, library.FindControl<Button>("Insert")!);
        Assert.False(library.IsEffectivelyVisible);
        var label = Assert.Single(sketch.Editor.Selection);
        Assert.Contains(@"\sqrt", label.Stamp!.Text);
        KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
        Assert.Empty(sketch.Pad.Completed);
        KeyStroke(window, PhysicalKey.Y, RawInputModifiers.Control);
        Assert.Same(label, Assert.Single(sketch.Pad.Completed));
        disk.NextPath = disk.First;
        KeyStroke(window, PhysicalKey.S, RawInputModifiers.Control);
        await Ready(window);
        Assert.Equal(label.Stamp.Text, Assert.Single(LemmaFile.Read(disk.First).Strokes).Stamp!.Text);
        window.Close();

        window = new MainWindow(store);
        try
        {
            window.Show();
            (view, _, _) = OpenDrawing(window, "CanvasButton");
            library = view.FindControl<FormulaLibrary>("Catalog")!;
            Click(window, view.FindControl<Button>("FormulaButton")!);
            list = library.FindControl<ListBox>("Results")!;
            foreach (var tab in new[] { "Recent", "Favorites" })
            {
                Click(window, library.FindControl<Button>(tab)!);
                Assert.Equal("heron", Assert.IsType<FormulaEntry>(Assert.Single(list.Items)).Id);
            }
            Click(window, library.FindControl<Button>("Star")!);
            Assert.Empty(list.Items);
            Assert.False(library.FindControl<Button>("Insert")!.IsEnabled);
            Click(window, library.FindControl<Button>("Reset")!);
            Assert.Equal(FormulaCatalog.All.Length, list.ItemCount);
            KeyStroke(window, PhysicalKey.Escape);
            Assert.False(library.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void FormulaLibraryPreservesInlineSelectionAndEscRestoresTheDraft()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var (view, sketch, _) = OpenDrawing(window, "CanvasButton");
            KeyStroke(window, PhysicalKey.T, RawInputModifiers.Control);
            var input = view.FindControl<TextBox>("LabelInput")!;
            var library = view.FindControl<FormulaLibrary>("Catalog")!;
            input.Text = "Given $x$ and $y$.";
            input.SelectionStart = 7;
            input.SelectionEnd = 8;
            KeyStroke(window, PhysicalKey.M, RawInputModifiers.Control);
            KeyStroke(window, PhysicalKey.Escape);
            Assert.True(input.IsFocused);
            Assert.Equal("x", input.SelectedText);
            Click(window, view.FindControl<Button>("BrowseFormulas")!);
            Assert.False(library.FindControl<Button>("EditFirst")!.IsVisible);
            window.KeyTextInput("пифагор");
            KeyStroke(window, PhysicalKey.Enter);
            Assert.Equal("Given $a^2+b^2=c^2$ and $y$.", input.Text);
            KeyStroke(window, PhysicalKey.Enter, RawInputModifiers.Control);
            var stored = Assert.Single(sketch.Pad.Completed);
            Assert.Equal(input.Text, stored.Stamp!.Text);
            KeyStroke(window, PhysicalKey.Enter);
            input.SelectAll();
            KeyStroke(window, PhysicalKey.M, RawInputModifiers.Control);
            window.KeyTextInput("круга");
            KeyStroke(window, PhysicalKey.Enter);
            Assert.Equal(@"$S=\pi r^2$", input.Text);
            KeyStroke(window, PhysicalKey.Enter, RawInputModifiers.Control);
            Assert.Equal(input.Text, Assert.Single(sketch.Pad.Completed).Stamp!.Text);
            Capture(window, "LEMMA_FORMULA_SCREENSHOT");
            KeyStroke(window, PhysicalKey.Z, RawInputModifiers.Control);
            Assert.Same(stored, Assert.Single(sketch.Pad.Completed));
        }
        finally { window.Close(); }
    }
}
