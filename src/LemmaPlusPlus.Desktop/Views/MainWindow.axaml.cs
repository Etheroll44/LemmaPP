using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Resources;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class MainWindow : Window
{
    private readonly HomeViewModel _home;
    private readonly SettingsStore? _store;
    private bool _preferencesChanged;
    private Control? _returnFocus;

    public MainWindow() : this(null) { }

    public MainWindow(SettingsStore? store, SketchLibrary? library = null,
        IFilePicker? picker = null, string? startFile = null)
    {
        _store = store;
        bool failed = false;
        _home = new HomeViewModel(store?.Load(out failed));
        if (failed)
            _home.SessionNote = Strings.SettingsLoadError;
        _home.Preferences.PropertyChanged += (_, _) => _preferencesChanged = true;
        InitializeComponent();
        if (Screens.Primary is { } display)
        {
            Width = Math.Min(Width, display.WorkingArea.Width / display.Scaling - 32);
            Height = Math.Min(Height, display.WorkingArea.Height / display.Scaling - 48);
        }
        DataContext = _home;
        InitializeNotes(library?.DirectoryPath ?? store?.DirectoryPath);
        InitializeFiles(library, picker ?? new DesktopFilePicker(this), startFile);
        InitializeWorkspace();
        InitializeSettings();
        Closed += (_, _) => SavePreferences();
        Deactivated += (_, _) => Drawing.FinishStroke();
        AddHandler(KeyUpEvent, (_, e) =>
        {
            if (e.Key == Key.Space)
                Drawing.ReleaseSpace();
        }, RoutingStrategies.Tunnel);
    }

    private void Home_Click(object? sender, RoutedEventArgs e) => _home.ShowMenu(false);
    private void Favorites_Click(object? sender, RoutedEventArgs e) => _home.ShowMenu(true);

    private void Create_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: PaperKind kind } button)
        {
            _returnFocus = button;
            _home.Create(kind);
        }
    }

    private async void Resume_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DrawingViewModel sketch })
        {
            _returnFocus = _home.FavoritesOnly ? FavoritesButton : HomeButton;
            if (sketch.Deferred)
                await OpenAsync(sketch.FilePath, sketch);
            else
                _home.Open(sketch);
        }
    }

    private void Favorite_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DrawingViewModel sketch })
        {
            _home.ToggleFavorite(sketch);
            Remember();
        }
    }

    private void Settings_Click(object? sender, RoutedEventArgs e) => OpenSettings();

    private void Page_Click(object? sender, RoutedEventArgs e)
    {
        _returnFocus = NewPageButton;
        _home.Create(PaperKind.GridPaper);
        Drawing.AddSheet();
    }

    private void Drawing_BackRequested(object? sender, EventArgs e) => Back();

    private void SavePreferences()
    {
        if (!_preferencesChanged || _store is null)
            return;

        _preferencesChanged = !_store.TrySave(_home.Preferences);
        _home.SessionNote = _preferencesChanged ? Strings.SettingsSaveError : Strings.SessionNote;
    }

    private void Back()
    {
        SetFocusMode(false);
        Drawing.FinishStroke();
        if (_home.Active is { } current)
            current.Title = string.IsNullOrWhiteSpace(current.Title) ? current.PaperName : current.Title.Trim();
        _home.ShowMenu(_home.FavoritesOnly);
        SavePreferences();
        Remember();
        Checkpoint();
        _returnFocus?.Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
            return;

        if (BusyShade.IsVisible || MessageShade.IsVisible)
            e.Handled = HandleFileKey(e);
        else if (NotesLayer.IsVisible)
        {
            if (e.Key == Key.Escape || NotesShortcut(e))
                CloseNotes();
            else
                return;
        }
        else if (SettingsLayer.IsVisible)
        {
            if (!SettingsPane.IsPopupOpen && (e.Key == Key.Escape ||
                (e.Key == Key.OemComma && e.KeyModifiers == KeyModifiers.Control)))
                CloseSettings();
            else
                return;
        }
        else if (Print.IsVisible)
            e.Handled = Print.HandleKey(e);
        else if (CommandShade.IsVisible || Drawing.IsDialogOpen || Drawing.IsEnteringDimensions)
            return;
        else if (NotesShortcut(e))
            OpenNotes();
        else if (HandleFileKey(e) || HandleWorkspaceKey(e))
            e.Handled = true;
        else if (_home.Active is { IsTest: false } && Drawing.HandleKey(e))
            e.Handled = true;
        else if (e.Key == Key.Escape && _home.IsEditing)
            Back();
        else if (e.Key == Key.Escape && _home.FavoritesOnly)
            _home.ShowMenu(false);
        else if (!_home.IsEditing && e.KeyModifiers == KeyModifiers.Control && e.Key == Key.OemComma)
            OpenSettings();
        else if (!_home.IsEditing && e.KeyModifiers == KeyModifiers.Control && e.Key == Key.N)
        {
            _returnFocus = CanvasButton;
            NewTab();
        }
        else
            return;

        e.Handled = true;
    }
}
