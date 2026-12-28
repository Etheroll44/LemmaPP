using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Resources;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

public sealed record WorkspaceCommand(string Label, string Shortcut, Action Run);

public sealed partial class MainWindow
{
    private DrawingViewModel? _closingTab;
    private readonly List<WorkspaceCommand> _commands = [];
    private bool _focusMode;

    private void InitializeWorkspace()
    {
        Drawing.FocusExitRequested += () => SetFocusMode(false);
        Drawing.EditRequested += () => ShowCommands(editOnly: true);
        Drawing.SelectionPdfRequested += () => ShowPrint(true);
        Drawing.ModalChanged += open => TabHost.IsEnabled = !open;
        Drawing.ImportFailed += () => ShowMessage(Strings.ImportProblem, Strings.ImageError);
        Drawing.ExportFailed += () => ShowMessage("Couldn’t save image", "Choose a writable location or try a smaller selection.");
        Print.BackRequested += () =>
        {
            Print.IsVisible = false;
            WorkspaceHost.SetCurrentValue(IsVisibleProperty, true);
            Drawing.RefreshPanel();
            Drawing.SyncSheetFormat();
            Drawing.FocusPad();
        };
        _home.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(_home.Active) && _home.ShowTabs)
                Dispatcher.UIThread.Post(RevealTab, DispatcherPriority.Loaded);
        };
        TabScroll.PointerWheelChanged += (_, e) =>
        {
            TabScroll.Offset = new Vector(TabScroll.Offset.X - e.Delta.Y * 90, 0);
            e.Handled = true;
        };
        CommandCancel.Click += (_, _) => EndSearch();
        CommandSearch.TextChanged += (_, _) => FilterCommands();
        CommandShade.AddHandler(KeyDownEvent, SearchKey, RoutingStrategies.Tunnel);
        CommandList.AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (e.Source is Visual v && v.FindAncestorOfType<ListBoxItem>(true)?.DataContext is WorkspaceCommand command)
                RunCommand(command);
        }, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void RevealTab()
    {
        if (_home.Active is { } item && _home.Tabs.IndexOf(item) is int index && index >= 0)
            Tabs.ContainerFromIndex(index)?.BringIntoView();
    }

    private void Tab_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DrawingViewModel item })
            SwitchTo(item);
    }

    private void SwitchTo(DrawingViewModel item)
    {
        Drawing.FinishStroke();
        _home.Open(item);
        Drawing.FocusPad();
    }

    private void NewTab()
    {
        Drawing.FinishStroke();
        _home.Create((PaperKind)Math.Clamp(_home.Preferences.NewTabPaper, 0, 3));
        Drawing.FocusPad();
    }

    private void AddTab_Click(object? sender, RoutedEventArgs e) => NewTab();

    private void TabClose_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DrawingViewModel item })
            CloseTab(item);
    }

    private void CloseTab(DrawingViewModel item)
    {
        Drawing.FinishStroke();
        if (item.IsDirty)
        {
            _closingTab = item;
            ShowMessage(Strings.CloseTabTitle, string.Format(Strings.CloseTabText, item.Title), closing: true);
        }
        else
            _ = FinishClosingTabAsync(item, discard: true);
    }

    private async Task FinishClosingTabAsync(DrawingViewModel item, bool discard)
    {
        SetBusy(true);
        try
        {
            if (!discard && !await SaveAsync(item, false))
                return;
            if (_library is not null)
                await _library.CheckpointAsync(item, discard: true);
            _home.CloseTab(item);
            if (!_home.ShowTabs)
            {
                SetFocusMode(false);
                SavePreferences();
            }
            Remember();
        }
        catch (Exception ex) when (FileError(ex)) { ShowError(Strings.SaveError, ex); }
        finally { SetBusy(false); }
    }

    private void Focus_Click(object? sender, RoutedEventArgs e) => SetFocusMode(!_focusMode);

    private void SetFocusMode(bool enabled)
    {
        if (_focusMode == enabled)
            return;
        _focusMode = enabled;
        TabHost.IsVisible = !enabled;
        Drawing.SetFocusMode(enabled);
    }

    private void Print_Click(object? sender, RoutedEventArgs e) => ShowPrint();

    private void ShowPrint() => ShowPrint(false);

    private void ShowPrint(bool selectionOnly)
    {
        if (_home.Active is not { IsTest: false } item || (selectionOnly && !item.HasSelection))
            return;
        Drawing.FinishStroke();
        WorkspaceHost.SetCurrentValue(IsVisibleProperty, false);
        Print.IsVisible = true;
        Print.Begin(item, selectionOnly);
    }

    private bool HandleWorkspaceKey(KeyEventArgs e)
    {
        if (_home.Active is not { IsTest: false } item)
            return false;
        if (e.KeyModifiers == KeyModifiers.None)
        {
            if (e.Key == Key.F11 || (e.Key == Key.Escape && _focusMode && !item.HasSelection))
                SetFocusMode(!_focusMode);
            else
                return false;
        }
        else if (e.Key == Key.Tab &&
            e.KeyModifiers is KeyModifiers.Control or (KeyModifiers.Control | KeyModifiers.Shift))
        {
            int direction = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1;
            var tabs = _home.Tabs;
            SwitchTo(tabs[(tabs.IndexOf(item) + direction + tabs.Count) % tabs.Count]);
        }
        else if (e.KeyModifiers == KeyModifiers.Control)
        {
            switch (e.Key)
            {
                case Key.N: NewTab(); break;
                case Key.W: CloseTab(item); break;
                case Key.P: ShowPrint(); break;
                case Key.K: ShowCommands(); break;
                case Key.OemComma: OpenSettings(); break;
                default: return false;
            }
        }
        else
            return false;
        return true;
    }

    private void Commands_Click(object? sender, RoutedEventArgs e) => ShowCommands();

    private void ShowCommands(bool editOnly = false)
    {
        if (_home.Active is not { IsTest: false } item)
            return;
        Drawing.FinishStroke();
        _commands.Clear();
        _commands.AddRange(Drawing.EditActions(item));
        if (!editOnly)
        {
            _commands.AddRange([
                new(Strings.MoreColors, "Ctrl+Shift+C", Drawing.PickColor),
                new(Strings.ShowPdf, "Ctrl+P", ShowPrint),
                new(_focusMode ? Strings.LeaveFocus : Strings.EnterFocus, "F11", () => SetFocusMode(!_focusMode)),
                new(Strings.GridSwitch, "", () => item.ShowGrid = !item.ShowGrid),
                new(Strings.NewSketch, "Ctrl+N", NewTab),
                new(Strings.OpenFile, "Ctrl+O", () => _ = OpenAsync()),
                new(Strings.SaveFile, "Ctrl+S", () => RequestSave(false)),
                new(Strings.SaveCopy, "Ctrl+Shift+S", () => RequestSave(true)),
                new(Strings.Settings, "Ctrl+,", OpenSettings),
                new(Strings.Return, "Esc", Back)
            ]);
            for (int i = 0; i < item.Tools.Count; i++)
            {
                int index = i;
                _commands.Add(new(DrawingView.ToolName(item.Tools[i]), item.Preferences.ToolKeys[i].ToString(),
                    () => item.ToolIndex = index));
            }
            foreach (var other in _home.Tabs.Where(d => d != item))
                _commands.Add(new(string.Format(Strings.GoToTab, other.Title), "", () => SwitchTo(other)));
        }

        WorkspaceHost.IsEnabled = false;
        CommandSearch.Text = "";
        CommandShade.IsVisible = true;
        FilterCommands();
        CommandSearch.Focus();
    }

    private void FilterCommands()
    {
        if (!CommandShade.IsVisible)
            return;
        var query = CommandSearch.Text?.Trim() ?? "";
        var results = _commands.Where(c => c.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            c.Shortcut.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        CommandList.ItemsSource = results;
        EmptyCommands.IsVisible = results.Length == 0;
        if (results.Length > 0)
        {
            CommandList.SelectedIndex = 0;
            CommandList.ScrollIntoView(0);
        }
    }

    private void SearchKey(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: EndSearch(); break;
            case Key.Enter when CommandList.SelectedItem is WorkspaceCommand command: RunCommand(command); break;
            case Key.Up or Key.Down when CommandList.ItemCount > 0:
                int count = CommandList.ItemCount;
                CommandList.SelectedIndex = (CommandList.SelectedIndex + (e.Key == Key.Up ? -1 : 1) + count) % count;
                CommandList.ScrollIntoView(CommandList.SelectedIndex);
                break;
            default: return;
        }
        e.Handled = true;
    }

    private void EndSearch()
    {
        CommandShade.IsVisible = false;
        WorkspaceHost.IsEnabled = true;
        CommandList.ItemsSource = null;
        _commands.Clear();
        Drawing.FocusPad();
    }

    private void RunCommand(WorkspaceCommand command)
    {
        EndSearch();
        command.Run();
    }
}
