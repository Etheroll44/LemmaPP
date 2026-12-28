using Avalonia.Controls;
using Avalonia.Platform.Storage;
using LemmaPlusPlus.Desktop.Resources;

namespace LemmaPlusPlus.Desktop;

public interface IFilePicker
{
    Task<string?> OpenAsync();
    Task<string?> SaveAsync(string title);
}

internal sealed class DesktopFilePicker(Window owner) : IFilePicker
{
    private static readonly FilePickerFileType Lemma = new(Strings.LemmaType) { Patterns = ["*.lemma"] };

    public async Task<string?> OpenAsync()
    {
        var items = await owner.StorageProvider.OpenFilePickerAsync(new()
        {
            Title = Strings.OpenFile, FileTypeFilter = [Lemma], AllowMultiple = false
        });
        using var file = items.FirstOrDefault();
        return LocalPath(file);
    }

    public async Task<string?> SaveAsync(string title)
    {
        var invalid = Path.GetInvalidFileNameChars();
        string name = string.Concat(title.Select(c => invalid.Contains(c) ? '_' : c)).Trim(' ', '.');
        using var file = await owner.StorageProvider.SaveFilePickerAsync(new()
        {
            Title = Strings.SaveAs, FileTypeChoices = [Lemma], DefaultExtension = "lemma",
            SuggestedFileName = (name.Length == 0 ? "Drawing" : name) + ".lemma", ShowOverwritePrompt = true
        });
        return LocalPath(file);
    }

    private static string? LocalPath(IStorageFile? file) =>
        file is null ? null : file.TryGetLocalPath() ?? throw new NotSupportedException();
}
