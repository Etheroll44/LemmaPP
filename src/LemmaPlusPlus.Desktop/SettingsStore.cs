using System.Text.Json;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop;

public sealed class SettingsStore(string path)
{
    public string? DirectoryPath => Path.GetDirectoryName(path);
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static SettingsStore ForCurrentUser()
    {
        var directory = Environment.GetFolderPath(OperatingSystem.IsWindows()
            ? Environment.SpecialFolder.LocalApplicationData : Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolderOption.DoNotVerify);
        return new SettingsStore(string.IsNullOrEmpty(directory) ? "" :
            Path.Combine(directory, "Lemma++", "settings.json"));
    }

    public WorkspacePreferences Load(out bool failed)
    {
        failed = false;
        try
        {
            if (string.IsNullOrEmpty(path))
                throw new IOException();
            using var stream = File.OpenRead(path);
            if (stream.Length > 64 * 1024)
                throw new JsonException();
            var preferences = JsonSerializer.Deserialize<WorkspacePreferences>(stream, Options)
                ?? throw new JsonException();
            preferences.Validate();
            return preferences;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            failed = true;
            return new();
        }
    }

    public bool TrySave(WorkspacePreferences preferences)
    {
        if (string.IsNullOrEmpty(path))
            return false;

        // A crash during a write leaves the previous complete file intact.
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(preferences, Options));
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temporary); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }
}
