using System.Text.Json;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Resources;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop;

internal sealed record RecentFile(string? Path, string Title, PaperKind Paper, bool Favorite, string LastOpened,
    Guid? RecoveryKey = null);

/// <summary>Device-local paths and crash snapshots are kept outside shared documents.</summary>
public sealed class SketchLibrary(string? root)
{
    private readonly Dictionary<Guid, Sketch> _checkpoints = [];
    private readonly SemaphoreSlim _writer = new(1, 1);
    internal bool HasPendingCopies => _writer.CurrentCount == 0 || _checkpoints.Count != 0;
    internal string? DirectoryPath => root;
    private string Root => string.IsNullOrEmpty(root) ? throw new IOException() : root;
    private string IndexPath => Path.Combine(Root, "recent.json");
    private string RecoveryDirectory => Path.Combine(Root, "Recovery");

    public string RecoveryPath(Guid key) => Path.Combine(RecoveryDirectory, key.ToString("N") + ".recovery");

    internal IReadOnlyList<RecentFile> List()
    {
        var items = new List<RecentFile>();
        if (Directory.Exists(RecoveryDirectory))
        {
            foreach (var path in Directory.EnumerateFiles(RecoveryDirectory, "*.recovery"))
            {
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out var key))
                    continue;
                var modified = File.GetLastWriteTime(path);
                items.Add(new(null, string.Format(Strings.RecoveryTitle, modified), PaperKind.Canvas,
                    false, modified.ToString("HH:mm"), key));
            }
        }

        if (File.Exists(IndexPath) && new FileInfo(IndexPath).Length <= 1024 * 1024)
        {
            try
            {
                var files = JsonSerializer.Deserialize<RecentFile[]>(File.ReadAllText(IndexPath)) ?? [];
                items.AddRange(files.Where(f => f is { Path: not null, Title.Length: > 0 and <= 48 } &&
                    Path.IsPathFullyQualified(f.Path) && f.Path.EndsWith(".lemma", StringComparison.OrdinalIgnoreCase)
                    && f.RecoveryKey is null && Enum.IsDefined(f.Paper)).Take(50));
            }
            catch (JsonException) { } // A stale index must not hide recovery files.
        }
        return items;
    }

    internal void Remember(IEnumerable<DrawingViewModel> items)
    {
        var files = items.Where(s => s.FilePath != null)
            .Select(s => new RecentFile(s.FilePath, s.SavedTitle, s.Kind, s.IsFavorite, s.LastOpened))
            .OrderByDescending(f => f.Favorite).Take(50).ToArray();
        if (files.Length == 0 && !File.Exists(IndexPath))
            return;

        Directory.CreateDirectory(Root);
        var temporary = IndexPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(files));
            File.Move(temporary, IndexPath, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    // Snapshot on the UI thread, compress off thread. Serializing writes also prevents
    // an older timer tick from recreating a recovery file after a successful manual save.
    public async Task CheckpointAsync(DrawingViewModel item, bool discard = false)
    {
        if (item.IsTest || item.Deferred)
            return;

        var key = item.RecoveryKey;
        await _writer.WaitAsync();
        try
        {
            var path = RecoveryPath(key);
            if (discard || !item.IsDirty)
            {
                if (_checkpoints.Remove(key) || item.IsRecovered || File.Exists(path))
                    File.Delete(path);
                return;
            }

            var snapshot = item.CaptureSketch();
            if (_checkpoints.TryGetValue(key, out var previous) && previous == snapshot)
                return;
            await Task.Run(() =>
            {
                Directory.CreateDirectory(RecoveryDirectory);
                LemmaFile.Save(path, snapshot, FileStamp.Read(path));
            });
            _checkpoints[key] = snapshot;
        }
        finally { _writer.Release(); }
    }
}
