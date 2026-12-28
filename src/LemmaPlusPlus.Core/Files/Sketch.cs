using System.Collections.Immutable;
using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Files;

/// <summary>A frozen, editable drawing. History, input settings and paths stay on the device.</summary>
public sealed record Sketch(Guid Id, string Title, PaperKind Paper, bool ShowGrid, double GridSpacing,
    int Ink, Viewport View, ImmutableList<Stroke> Strokes)
{
    public uint? CustomColor { get; init; }
    public string Notes { get; init; } = "";
    public ImmutableList<InkBounds> PrintFrames { get; init; } = [];
}

public readonly record struct FileStamp(long Size, DateTime ModifiedUtc)
{
    public static FileStamp? Read(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? new(file.Length, file.LastWriteTimeUtc) : null;
    }
}

public sealed class FileChangedException() : IOException("The file changed on disk.");
public sealed class NewerFormatException() : IOException("The file requires a newer version of Lemma++.");
