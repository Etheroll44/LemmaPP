using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LemmaPlusPlus.Desktop.Formulas;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class FormulaLibrary : UserControl
{
    private WorkspacePreferences? _preferences;
    private Button? _tab;
    private bool _changing;

    internal event Action? CancelRequested;
    internal event Action<FormulaEntry, bool>? InsertRequested;

    public FormulaLibrary()
    {
        InitializeComponent();
        Category.ItemsSource = new[] { "All categories" }.Concat(FormulaCatalog.All.Select(f => f.Category).Distinct()).ToArray();
        Category.SelectionChanged += (_, _) => Refresh();
        Search.TextChanging += (_, _) => Refresh();
        Results.SelectionChanged += (_, _) => UpdatePreview();
        Star.Click += (_, _) => ToggleStar();
        Cancel.Click += (_, _) => CancelRequested?.Invoke();
        Insert.Click += (_, _) => Use(false);
        EditFirst.Click += (_, _) => Use(true);
        foreach (var tab in new[] { All, Favorites, Recent })
            tab.Click += (_, _) => SwitchTab(tab);
        Reset.Click += (_, _) => SwitchTab(All);
        AddHandler(KeyDownEvent, Shortcut, RoutingStrategies.Tunnel);
    }

    internal void Begin(WorkspacePreferences preferences, bool inline)
    {
        _preferences = preferences;
        EditFirst.IsVisible = !inline;
        Insert.Content = inline ? "Add to text" : "Insert";
        SwitchTab(All);
    }

    private void SwitchTab(Button selected)
    {
        _changing = true;
        _tab = selected;
        foreach (var tab in new[] { All, Favorites, Recent })
            tab.Classes.Set("active", tab == selected);
        Search.Text = "";
        Category.SelectedIndex = 0;
        _changing = false;
        Refresh();
        UpdateLayout();
        Search.Focus();
    }

    private void Refresh()
    {
        if (_preferences is null || _changing)
            return;
        var entries = FormulaCatalog.Find(Search.Text, Category.SelectedIndex > 0 ? (string?)Category.SelectedItem : null);
        if (_tab == Favorites)
            entries = entries.Where(f => _preferences.FavoriteFormulas.Contains(f.Id));
        else if (_tab == Recent)
            entries = entries.Join(_preferences.RecentFormulas, f => f.Id, id => id, (f, _) => f)
                .OrderBy(f => Array.IndexOf(_preferences.RecentFormulas, f.Id));
        var list = entries.ToArray();
        Results.ItemsSource = list;
        Results.SelectedIndex = list.Length == 0 ? -1 : 0;
        if (list.Length > 0)
            Results.ScrollIntoView(0);
        Results.IsVisible = Detail.IsVisible = Insert.IsEnabled = EditFirst.IsEnabled = list.Length > 0;
        Empty.IsVisible = list.Length == 0;
        bool filtered = Category.SelectedIndex > 0 || !string.IsNullOrWhiteSpace(Search.Text);
        EmptyTitle.Text = filtered ? "No matching formulas" : _tab == Favorites ? "No favorites yet" : "No recent formulas";
        EmptyHint.Text = filtered ? "Try a shorter query or a different category." :
            _tab == Favorites ? "Select the star beside a formula to save it here." : "The last 12 formulas you use will appear here.";
        Counter.Text = $"{list.Length} of {FormulaCatalog.All.Length} formulas   ·   ↑ ↓ to browse";
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (Results.SelectedItem is not FormulaEntry entry || _preferences is null)
            return;
        NameText.Text = entry.Title;
        Conditions.Text = entry.Conditions;
        Source.Text = entry.Source;
        Sample.ShowText(entry.Label, 32);
        bool liked = _preferences.FavoriteFormulas.Contains(entry.Id);
        StarShape.Classes.Set("filled", liked);
        ToolTip.SetTip(Star, liked ? "Remove from favorites" : "Add to favorites");
    }

    private void ToggleStar()
    {
        if (Results.SelectedItem is not FormulaEntry entry || _preferences is null)
            return;
        var favorites = _preferences.FavoriteFormulas;
        _preferences.FavoriteFormulas = favorites.Contains(entry.Id)
            ? favorites.Where(id => id != entry.Id).ToArray() : [.. favorites, entry.Id];
        if (_tab == Favorites)
            Refresh();
        else
            UpdatePreview();
    }

    private void Use(bool edit)
    {
        if (Results.SelectedItem is not FormulaEntry entry || _preferences is null)
            return;
        _preferences.RecentFormulas = _preferences.RecentFormulas.Where(id => id != entry.Id)
            .Prepend(entry.Id).Take(12).ToArray();
        InsertRequested?.Invoke(entry, edit);
    }

    private void Shortcut(object? sender, KeyEventArgs e)
    {
        if (Category.IsDropDownOpen)
            return;
        if (e.Key == Key.Escape)
            CancelRequested?.Invoke();
        else if (e.Key == Key.Enter && (Search.IsFocused || Results.IsKeyboardFocusWithin))
            Use(false);
        else if (Search.IsFocused && Results.ItemCount > 0 && e.Key is Key.Up or Key.Down)
        {
            Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + (e.Key == Key.Up ? -1 : 1), 0, Results.ItemCount - 1);
            Results.ScrollIntoView(Results.SelectedIndex);
        }
        else
            return;
        e.Handled = true;
    }
}
