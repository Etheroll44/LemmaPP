using System.Text.Json;

namespace LemmaPlusPlus.Desktop;

internal sealed record Note(Guid Id, string Title, string Body, DateTimeOffset Updated,
    bool Pinned = false, int Color = 0, bool Trashed = false)
{
    public static Note Blank() => new(Guid.NewGuid(), "", "", DateTimeOffset.UtcNow);
    public bool IsEmpty => string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(Body);
}

/// <summary>One local file per personal note. Sketch annotations still travel in the .lemma file.</summary>
internal sealed class NoteStore(string? root)
{
    private readonly Dictionary<Guid, Note> _notes = [];
    private readonly string? _folder = string.IsNullOrEmpty(root) ? null : Path.Combine(root, "Notes");
    public bool ReadWarning { get; private set; }
    public bool IsTemporary => _folder is null;

    public void Load()
    {
        if (_folder is null)
            return;
        _notes.Clear();
        ReadWarning = false;
        try
        {
            foreach (var path in Directory.EnumerateFiles(_folder, "*.json"))
            {
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out var id))
                    continue;
                try
                {
                    var note = Read(path);
                    if (note?.Id == id)
                        _notes[id] = note;
                    else
                        ReadWarning = true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
                {
                    ReadWarning = true;
                }
            }
        }
        catch (DirectoryNotFoundException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ReadWarning = true; }
    }

    private static Note? Read(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 512 * 1024)
            return null;
        var note = JsonSerializer.Deserialize<Note>(file);
        return note is { Title.Length: <= 120, Body.Length: <= 65536, Color: >= 0 and < 5 } ? note : null;
    }

    public IEnumerable<Note> Find(bool trash, string query = "")
    {
        query = query.Trim();
        return _notes.Values.Where(n => n.Trashed == trash &&
                (n.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 n.Body.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(n => !trash && n.Pinned).ThenByDescending(n => n.Updated);
    }

    public bool Contains(Guid id) => _notes.ContainsKey(id);

    public void Save(Note note) => Write(note, false);

    public void Delete(Note note)
    {
        if (!note.Trashed || !_notes.TryGetValue(note.Id, out var saved) || saved != note)
            throw new InvalidOperationException("Only a note in Trash can be deleted.");
        Write(note, true);
    }

    private void Write(Note note, bool delete)
    {
        if (_folder is not null)
        {
            Directory.CreateDirectory(_folder);
            string path = Path.Combine(_folder, $"{note.Id:N}.json");
            string temp = path + ".tmp";
            // Writers to the same note share a lock. A stale copy must never replace a newer edit.
            using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write,
                FileShare.None, 1, FileOptions.DeleteOnClose);
            bool exists = _notes.TryGetValue(note.Id, out var previous);
            if (exists != File.Exists(path) || (exists && Read(path) != previous))
                throw new IOException("Note changed in another window.");
            if (delete)
                File.Delete(path);
            else
            {
                try
                {
                    File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(note));
                    File.Move(temp, path, overwrite: exists);
                }
                finally
                {
                    try { File.Delete(temp); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                }
            }
        }
        if (delete)
            _notes.Remove(note.Id);
        else
            _notes[note.Id] = note;
    }
}
