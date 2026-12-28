using System.Collections.Immutable;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using LemmaPlusPlus.Core.Ink;

namespace LemmaPlusPlus.Core.Files;

/// <summary>Reads canvas formats 1–3. Entries are read in memory, never extracted.</summary>
public static class LemmaFile
{
    private const int Version = 3;
    private const int SurfaceLimit = 48 * 1024 * 1024;
    private const int ManifestLimit = 4096;
    private const string ManifestName = "manifest.json";
    private const string SurfaceName = "surfaces/canvas.json";
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 12,
        NumberHandling = JsonNumberHandling.Strict,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private sealed record Manifest(int Version, Guid Id, string Title, PaperKind Paper);
    private sealed record Surface(bool ShowGrid, double GridSpacing, int Ink, Viewport View, Mark[] Strokes,
        uint? CustomColor = null, ImmutableList<InkBounds>? PrintFrames = null, Asset[]? Assets = null,
        string? Notes = null);
    private sealed record Mark(StrokeKind Kind, uint Color, float Width, ImmutableList<InkPoint> Points, int? Asset = null);
    private sealed record Asset(double Aspect, string? Text = null, byte[]? Image = null);

    public static Sketch Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > SurfaceLimit + 65536)
                throw Invalid();
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            var header = ReadEntry<Manifest>(zip, ManifestName, ManifestLimit);
            if (header.Version > Version)
                throw new NewerFormatException();
            if (header.Version < 1 || zip.Entries.Count != 2 || header.Id == Guid.Empty ||
                string.IsNullOrWhiteSpace(header.Title) || header.Title.Length > 48 ||
                header.Title.Any(char.IsControl) || !Enum.IsDefined(header.Paper))
                throw Invalid();

            var data = ReadEntry<Surface>(zip, SurfaceName, SurfaceLimit);
            if (data.GridSpacing is < 12 or > 60 || data.Ink is < 0 or > 4 ||
                data.View.Zoom is < 0.1 or > 8 || !Coordinate(data.View.X) || !Coordinate(data.View.Y) ||
                data.Strokes is null || data.Strokes.Length > 100_000)
                throw Invalid();

            var frames = data.PrintFrames ?? [];
            if (data.Notes is { Length: > 65536 } || data.CustomColor is < 0xff000000 || frames.Count > 100 ||
                frames.Any(f => !Coordinate(f.Left) || !Coordinate(f.Top) || !Coordinate(f.Right) ||
                    !Coordinate(f.Bottom) || f.Right - f.Left < 0.001 || f.Bottom - f.Top < 0.001) ||
                data.Assets is { Length: > 100_000 })
                throw Invalid();
            var assets = new List<StampData>();
            long pixels = 0;
            foreach (var asset in data.Assets ?? [])
            {
                if (asset == null)
                    throw Invalid();
                try
                {
                    var stamp = new StampData(asset.Aspect, asset.Text, asset.Image);
                    if ((pixels += stamp.PixelCount) > 48_000_000)
                        throw Invalid();
                    assets.Add(stamp);
                }
                catch (ArgumentException) { throw Invalid(); }
            }
            var strokes = ImmutableList.CreateBuilder<Stroke>();
            int remaining = 600_000;
            foreach (var mark in data.Strokes)
            {
                if (mark?.Points is not { Count: > 0 } points || (remaining -= points.Count) < 0 ||
                    mark.Width is <= 0 or > 64 || !Enum.IsDefined(mark.Kind) ||
                    (mark.Kind == StrokeKind.Point && points.Count != 1) ||
                    (mark.Kind is StrokeKind.Segment or StrokeKind.Circle or StrokeKind.Stamp && points.Count != 2) ||
                    (mark.Kind == StrokeKind.Stamp) != mark.Asset.HasValue ||
                    mark.Asset is int index && (index < 0 || index >= assets.Count || points[0].DistanceTo(points[1]) <= 0))
                    throw Invalid();
                foreach (var p in points)
                {
                    if (!Coordinate(p.X) || !Coordinate(p.Y) || p.Pressure is < 0 or > 1)
                        throw Invalid();
                }
                strokes.Add(new(mark.Color, points, mark.Width, mark.Kind,
                    mark.Asset is int key ? assets[key] : null));
            }
            return new(header.Id, header.Title, header.Paper, data.ShowGrid, data.GridSpacing,
                data.Ink, data.View, strokes.ToImmutable())
                { CustomColor = data.CustomColor, PrintFrames = frames, Notes = data.Notes ?? "" };
        }
        catch (Exception ex) when (ex is JsonException or EndOfStreamException or NotSupportedException)
        {
            throw new InvalidDataException("Invalid Lemma++ document.", ex);
        }
    }

    private static bool Coordinate(double value) => Math.Abs(value) <= 1e12;
    private static InvalidDataException Invalid() => new("Invalid or oversized Lemma++ document.");

    private static T ReadEntry<T>(ZipArchive zip, string name, int maximum) where T : class
    {
        var entry = zip.GetEntry(name) ?? throw Invalid();
        if (entry.Length <= 0 || entry.Length > maximum)
            throw Invalid();
        using var content = entry.Open();
        byte[] bytes = new byte[(int)entry.Length];
        content.ReadExactly(bytes);
        if (content.ReadByte() != -1)
            throw Invalid();
        return JsonSerializer.Deserialize<T>(bytes, Options) ?? throw Invalid();
    }

    /// <summary>A null stamp means the destination must still be a new file.</summary>
    public static FileStamp Save(string path, Sketch sketch, FileStamp? expected)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        string temporary = Path.Combine(directory, $".lemma-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    // A v2 reader would silently drop notes when resaving the document.
                    var header = new Manifest(sketch.Notes.Length == 0 ? 2 : Version, sketch.Id, sketch.Title, sketch.Paper);
                    // Copies and transformed objects share the same immutable payload.
                    Dictionary<StampData, int> keys = [];
                    List<Asset> assets = [];
                    int? Store(StampData? value)
                    {
                        if (value is null)
                            return null;
                        if (keys.TryGetValue(value, out var key))
                            return key;
                        keys.Add(value, assets.Count);
                        assets.Add(new(value.Aspect, value.Text, value.Image?.ToArray()));
                        return assets.Count - 1;
                    }
                    var marks = sketch.Strokes.Select(s =>
                        new Mark(s.Kind, s.Color, s.Width, s.Points, Store(s.Stamp))).ToArray();
                    var surface = new Surface(sketch.ShowGrid, sketch.GridSpacing, sketch.Ink, sketch.View, marks,
                        sketch.CustomColor, sketch.PrintFrames.Count > 0 ? sketch.PrintFrames : null,
                        assets.Count > 0 ? assets.ToArray() : null, sketch.Notes.Length > 0 ? sketch.Notes : null);
                    WriteEntry(zip, ManifestName, header);
                    WriteEntry(zip, SurfaceName, surface);
                }
                stream.Flush(flushToDisk: true);
            }

            // Reopen the completed archive with the actual reader before touching the last good copy.
            var verified = Read(temporary);
            if (verified.Id != sketch.Id || verified.Strokes.Count != sketch.Strokes.Count)
                throw Invalid();
            if (FileStamp.Read(path) != expected)
                throw new FileChangedException();
            File.Move(temporary, path, overwrite: expected.HasValue);
            return FileStamp.Read(path) ?? throw new IOException("Missing saved document.");
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void WriteEntry<T>(ZipArchive zip, string name, T value)
    {
        using var entry = zip.CreateEntry(name, CompressionLevel.Fastest).Open();
        JsonSerializer.Serialize(entry, value, Options);
    }
}
