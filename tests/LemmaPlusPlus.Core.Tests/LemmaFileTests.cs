using System.IO.Compression;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Tests;

public sealed class LemmaFileTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("lemma-file-");
    private string PathName => Path.Combine(_root.FullName, "Задача №1.lemma");
    private static Sketch Example => new(Guid.NewGuid(), "Треугольник", PaperKind.DarkGrid, true, 32, 3,
        new Viewport(2.5, 85.25, -912.125),
        [
            new(0xff001122, [new(-50.25, 30, 0), new(1, 5, 0.32f), new(900, 45, 1)], 3.5f),
            new(0xff334455, [new(20, 50)], 6, StrokeKind.Point),
            new(0xff556677, [new(20, 50), new(32, 55)], 4, StrokeKind.Segment),
            new(0xff667788, [new(20, 50), new(72, 81)], 2, StrokeKind.Circle)
        ]);

    [Fact]
    public void ArchiveKeepsAllEditablePropertiesAndStartsANewHistory()
    {
        var before = Example;
        LemmaFile.Save(PathName, before, null);
        var after = LemmaFile.Read(PathName);
        Assert.Equal(before, after with { Strokes = before.Strokes });
        Assert.Equal(before.Strokes.Count, after.Strokes.Count);
        foreach (var (a, b) in before.Strokes.Zip(after.Strokes))
        {
            Assert.Equal(a.Kind, b.Kind);
            Assert.Equal(a.Color, b.Color);
            Assert.Equal(a.Width, b.Width);
            Assert.Equal(a.Points.ToArray(), b.Points.ToArray());
        }
        var editor = new InkEditor();
        editor.Document.Load(after.Strokes);
        Assert.False(editor.Document.CanUndo);
        editor.SelectAll();
        editor.Duplicate(8);
        Assert.Equal(8, editor.Document.Count);
        editor.Undo();
        Assert.Same(after.Strokes, editor.Document.Completed);
    }

    [Fact]
    public void NotesRequireANewerReaderButOrdinaryDrawingsStillUseVersionTwo()
    {
        int Version()
        {
            using var zip = ZipFile.OpenRead(PathName);
            using var stream = zip.GetEntry("manifest.json")!.Open();
            using var header = System.Text.Json.JsonDocument.Parse(stream);
            return header.RootElement.GetProperty("version").GetInt32();
        }

        var sketch = Example;
        var stamp = LemmaFile.Save(PathName, sketch, null);
        Assert.Equal(2, Version());
        var changed = sketch with { Notes = "Проверить знак" };
        LemmaFile.Save(PathName, changed, stamp);
        Assert.Equal(3, Version());
        Assert.Equal(changed.Notes, LemmaFile.Read(PathName).Notes);
    }

    [Fact]
    public void AFailedSaveOrConflictLeavesTheLastGoodFileIntact()
    {
        var original = Example;
        var stamp = LemmaFile.Save(PathName, original, null);
        var content = File.ReadAllBytes(PathName);
        Assert.Throws<InvalidDataException>(() => LemmaFile.Save(PathName, original with { GridSpacing = 0 }, stamp));
        Assert.Throws<FileChangedException>(() => LemmaFile.Save(PathName, Example, null));
        Assert.Equal(content, File.ReadAllBytes(PathName));
        Assert.Single(_root.GetFiles());
        var changed = original with { Title = "Second version" };
        LemmaFile.Save(PathName, changed, stamp);
        Assert.Equal(changed.Title, LemmaFile.Read(PathName).Title);
    }

    [Fact]
    public void DamagedOrFutureDocumentsFailBeforeReplacingASketch()
    {
        File.WriteAllText(PathName, "damaged");
        Assert.Throws<InvalidDataException>(() => LemmaFile.Read(PathName));
        File.Delete(PathName);
        using (var zip = ZipFile.Open(PathName, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open()))
            writer.Write("""{"version":99,"title":"Later","id":"11111111-2222-3333-4444-555555555555","paper":"Canvas"}""");
        Assert.Throws<NewerFormatException>(() => LemmaFile.Read(PathName));
    }

    public void Dispose()
    {
        File.Delete(PathName);
        _root.Delete();
    }
}
