using System.Collections.Immutable;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Resources;

namespace LemmaPlusPlus.Desktop.ViewModels;

public sealed partial class DrawingViewModel
{
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial bool CurrentTab { get; internal set; }

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial string Notes { get; set; } = "";
    partial void OnNotesChanged(string value) => UpdateFileStatus();

    public int PageIndex { get; set; }

    private Guid _id = Guid.NewGuid();
    private Sketch? _baseline;
    private double _spacing;
    private ImmutableList<InkBounds> _printFrames = [];
    public ImmutableList<InkBounds> PrintFrames
    {
        get => _printFrames;
        set
        {
            if (SetProperty(ref _printFrames, value))
                UpdateFileStatus();
        }
    }

    public double GridSpacing
    {
        get => IsTest ? Preferences.GridSpacing : _spacing;
        private set => SetProperty(ref _spacing, value);
    }

    internal void RefreshGrid() => OnPropertyChanged(nameof(GridSpacing));

    internal Guid RecoveryKey { get; set; } = Guid.NewGuid();
    internal FileStamp? Stamp { get; private set; }
    internal bool Deferred { get; private set; }
    internal bool IsRecovered { get; private set; }
    public string? FilePath { get; private set; }
    public bool IsDirty => !IsTest && !Deferred && _baseline is { } saved &&
        (IsRecovered || saved.Strokes != Pad.Completed || saved.Title != NormalizedTitle || saved.Notes != Notes ||
         (saved.PrintFrames != PrintFrames && !saved.PrintFrames.SequenceEqual(PrintFrames)) ||
         (FilePath is not null && saved.ShowGrid != ShowGrid));
    public string FileStatus => IsRecovered ? Strings.Recovered : IsDirty ? Strings.Modified
        : FilePath is null ? Strings.Unsaved : Strings.Saved;
    public string FileHint => FilePath ?? FileStatus;
    internal string SavedTitle => _baseline?.Title ?? Title;
    private string NormalizedTitle => string.IsNullOrWhiteSpace(Title) ? PaperName : Title.Trim();

    partial void OnTitleChanged(string value) => UpdateFileStatus();

    private void UpdateFileStatus()
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(FileStatus));
        OnPropertyChanged(nameof(FileHint));
    }

    public Sketch CaptureSketch() => new(_id, NormalizedTitle, Kind, ShowGrid, GridSpacing,
        Math.Clamp(SelectedIndex, 0, 4), View, Pad.Completed)
        { PrintFrames = PrintFrames, CustomColor = CustomColor, Notes = Notes };

    internal static DrawingViewModel Placeholder(WorkspacePreferences preferences, RecentFile file) =>
        new(preferences, file.Paper, file.Title)
        {
            FilePath = file.Path, IsFavorite = file.Favorite, LastOpened = file.LastOpened, Deferred = true,
            IsRecovered = file.RecoveryKey.HasValue, RecoveryKey = file.RecoveryKey ?? Guid.NewGuid()
        };

    internal static DrawingViewModel FromFile(WorkspacePreferences preferences, Sketch state,
        string? path, FileStamp? stamp, Guid? recoveryKey = null)
    {
        var item = new DrawingViewModel(preferences, state.Paper, state.Title)
        {
            _id = state.Id, GridSpacing = state.GridSpacing, ShowGrid = state.ShowGrid, Notes = state.Notes,
            SelectedIndex = state.Ink, CustomColor = state.CustomColor, View = state.View, PrintFrames = state.PrintFrames,
            _baseline = state, FilePath = path, Stamp = stamp,
            IsRecovered = recoveryKey.HasValue, RecoveryKey = recoveryKey ?? Guid.NewGuid()
        };
        item.Pad.Load(state.Strokes);
        item.UpdateState();
        return item;
    }

    internal void MarkSaved(Sketch saved, string path, FileStamp stamp)
    {
        _baseline = saved;
        FilePath = path;
        Stamp = stamp;
        IsRecovered = false;
        Title = saved.Title;
        UpdateFileStatus();
    }
}
