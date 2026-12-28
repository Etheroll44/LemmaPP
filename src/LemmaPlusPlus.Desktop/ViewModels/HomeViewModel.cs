using System.Collections.ObjectModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Resources;

namespace LemmaPlusPlus.Desktop.ViewModels;

/// <summary>Home contains open sketches and lightweight references to saved files.</summary>
public sealed partial class HomeViewModel : ObservableObject
{
    private readonly List<DrawingViewModel> _recent = [];
    internal IReadOnlyList<DrawingViewModel> All => _recent;
    public ObservableCollection<DrawingViewModel> Tabs { get; } = [];
    public WorkspacePreferences Preferences { get; }
    public DrawingViewModel PenTest { get; }
    public string Version { get; } = string.Format(Strings.VersionFormat,
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion
            .Split('+')[0].Replace("-beta", " - Beta", StringComparison.Ordinal));

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ListTitle)), NotifyPropertyChangedFor(nameof(EmptyTitle)),
        NotifyPropertyChangedFor(nameof(EmptyHint))]
    public partial bool FavoritesOnly { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsEditing)), NotifyPropertyChangedFor(nameof(ShowTabs))]
    public partial DrawingViewModel? Active { get; private set; }
    public bool ShowTabs => Active is { IsTest: false };

    partial void OnActiveChanged(DrawingViewModel? oldValue, DrawingViewModel? newValue)
    {
        if (oldValue is not null)
            oldValue.CurrentTab = false;
        if (newValue is not null)
            newValue.CurrentTab = true;
    }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSketches))]
    public partial IReadOnlyList<DrawingViewModel> Sketches { get; private set; } = [];
    [ObservableProperty] public partial int FavoriteCount { get; private set; }
    public bool IsEditing => Active is not null;
    public bool HasSketches => Sketches.Count > 0;
    public string ListTitle => FavoritesOnly ? Strings.Favorites : Strings.Recent;
    public string EmptyTitle => FavoritesOnly ? Strings.NoStars : Strings.EmptyTitle;
    public string EmptyHint => FavoritesOnly ? Strings.NoStarsHint : Strings.EmptyRecent;

    [ObservableProperty] public partial string SessionNote { get; set; } = Strings.SessionNote;

    public HomeViewModel(WorkspacePreferences? preferences = null)
    {
        Preferences = preferences ?? new WorkspacePreferences();
        PenTest = new DrawingViewModel(Preferences, PaperKind.Canvas, Strings.PenTest, isTest: true);
        Preferences.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Preferences.GridSpacing))
                PenTest.RefreshGrid();
        };
    }

    internal void Restore(IEnumerable<RecentFile> files)
    {
        _recent.AddRange(files.Select(file => DrawingViewModel.Placeholder(Preferences, file)));
        Refresh();
    }

    internal void Forget(DrawingViewModel item)
    {
        _recent.Remove(item);
        Refresh();
    }

    internal DrawingViewModel? Find(string path) => _recent.FirstOrDefault(item =>
        string.Equals(item.FilePath, path, OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal));

    public void Create(PaperKind kind)
    {
        FavoritesOnly = false;
        Open(new DrawingViewModel(Preferences, kind, string.Format(Strings.Untitled, _recent.Count + 1)));
    }

    public void Open(DrawingViewModel drawing)
    {
        if (!drawing.IsTest)
        {
            if (!Tabs.Contains(drawing))
                Tabs.Add(drawing);
            _recent.Remove(drawing);
            _recent.Insert(0, drawing);
            drawing.LastOpened = DateTime.Now.ToString("HH:mm");
        }
        Active = drawing;
    }

    internal void CloseTab(DrawingViewModel item)
    {
        int index = Tabs.IndexOf(item);
        if (index < 0)
            return;
        Tabs.RemoveAt(index);
        int recentIndex = _recent.IndexOf(item);
        if (item.FilePath is { } path)
            _recent[recentIndex] = DrawingViewModel.Placeholder(Preferences,
                new(path, item.SavedTitle, item.Kind, item.IsFavorite, item.LastOpened));
        else
            _recent.Remove(item);
        if (Active == item)
        {
            if (Tabs.Count == 0)
                ShowMenu(false);
            else
                Open(Tabs[Math.Min(index, Tabs.Count - 1)]);
        }
        Refresh();
    }

    public void ShowMenu(bool favorites)
    {
        Active = null;
        FavoritesOnly = favorites;
        Refresh();
    }

    public void ToggleFavorite(DrawingViewModel item)
    {
        item.IsFavorite = !item.IsFavorite;
        Refresh();
    }

    private void Refresh()
    {
        FavoriteCount = _recent.Count(item => item.IsFavorite);
        Sketches = _recent.Where(item => !FavoritesOnly || item.IsFavorite).ToArray();
    }
}
