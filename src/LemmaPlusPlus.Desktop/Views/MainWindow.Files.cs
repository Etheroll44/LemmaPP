using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Desktop.Resources;
using LemmaPlusPlus.Desktop.ViewModels;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class MainWindow
{
    private readonly DispatcherTimer _recoveryTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    private SketchLibrary? _library;
    private IFilePicker _picker = null!;
    private bool _allowClose;
    private bool _checkpointing;

    private void InitializeFiles(SketchLibrary? library, IFilePicker picker, string? startFile)
    {
        _picker = picker;
        _library = library;
        Drawing.SaveRequested += RequestSave;
        if (library is null)
            return;

        try { _home.Restore(library.List()); }
        catch (Exception ex) when (FileError(ex)) { _home.SessionNote = Strings.RecentsFailed; }

        _recoveryTimer.Interval = TimeSpan.FromSeconds(_home.Preferences.RecoverySeconds);
        _home.Preferences.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WorkspacePreferences.RecoverySeconds))
                _recoveryTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(_home.Preferences.RecoverySeconds, 5, 60));
        };
        _recoveryTimer.Tick += (_, _) => Checkpoint();
        Opened += async (_, _) =>
        {
            _recoveryTimer.Start();
            if (startFile is not null)
                await OpenAsync(startFile);
        };
        Closing += OnWindowClosing;
        Closed += (_, _) => _recoveryTimer.Stop();
    }

    private static bool FileError(Exception ex) => ex is IOException or InvalidDataException
        or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException;

    private void Remember()
    {
        try { _library?.Remember(_home.All); }
        catch (Exception ex) when (FileError(ex)) { _home.SessionNote = Strings.RecentsFailed; }
    }

    private async void Checkpoint()
    {
        if (_library is null || _checkpointing || _allowClose || BusyShade.IsVisible)
            return;
        _checkpointing = true;
        try
        {
            foreach (var item in _home.All.ToArray())
            {
                if (_allowClose || BusyShade.IsVisible)
                    break;
                if (!_home.All.Contains(item))
                    continue; // The tab may have been discarded while a previous checkpoint was writing.
                try { await _library.CheckpointAsync(item); }
                catch (Exception ex) when (FileError(ex)) { _home.SessionNote = Strings.RecoveryFailed; }
            }
        }
        finally { _checkpointing = false; }
    }

    private async void Open_Click(object? sender, RoutedEventArgs e) => await OpenAsync();

    private async Task OpenAsync(string? path = null, DrawingViewModel? recent = null)
    {
        if (BusyShade.IsVisible)
            return;
        Drawing.FinishStroke();
        SetBusy(true);
        try
        {
            Guid? recovery = recent?.IsRecovered == true ? recent.RecoveryKey : null;
            path = recovery.HasValue ? _library!.RecoveryPath(recovery.Value) : path ?? await _picker.OpenAsync();
            if (path is null)
                return;
            path = Path.GetFullPath(path);
            if (!recovery.HasValue && !path.EndsWith(".lemma", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException();

            recent ??= _home.Find(path);
            if (recent is { Deferred: false })
            {
                _home.Open(recent);
                return;
            }

            var (state, stamp) = await Task.Run(() =>
            {
                var before = FileStamp.Read(path) ?? throw new FileNotFoundException();
                var sketch = LemmaFile.Read(path);
                if (before != FileStamp.Read(path))
                    throw new FileChangedException();
                return (sketch, before);
            });
            var loaded = DrawingViewModel.FromFile(_home.Preferences, state, recovery.HasValue ? null : path,
                recovery.HasValue ? null : stamp, recovery);
            if (recent is not null)
            {
                loaded.IsFavorite = recent.IsFavorite;
                _home.Forget(recent);
            }
            _returnFocus = HomeButton;
            _home.Open(loaded);
            Remember();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (FileError(ex)) { ShowError(Strings.OpenError, ex); }
        finally { SetBusy(false); }
    }

    private async void RequestSave(bool saveAs)
    {
        if (_home.Active is not { IsTest: false } item || BusyShade.IsVisible)
            return;
        Drawing.FinishStroke();
        SetBusy(true);
        try { await SaveAsync(item, saveAs); }
        finally { SetBusy(false); }
    }

    private async Task<bool> SaveAsync(DrawingViewModel item, bool saveAs)
    {
        try
        {
            var state = item.CaptureSketch();
            string? path = saveAs || item.FilePath is null ? await _picker.SaveAsync(state.Title) : item.FilePath;
            if (path is null)
                return false;
            path = Path.GetFullPath(path);
            if (!path.EndsWith(".lemma", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException();

            var existing = _home.Find(path);
            if (existing != null && existing != item && !existing.Deferred)
            {
                ShowMessage(Strings.SaveError, Strings.AlreadyOpen);
                return false;
            }
            var expected = existing == item ? item.Stamp : FileStamp.Read(path);
            var stamp = await Task.Run(() => LemmaFile.Save(path, state, expected));
            if (existing is { Deferred: true })
                _home.Forget(existing);
            item.MarkSaved(state, path, stamp);
            Remember();
            if (_library is not null)
            {
                try { await _library.CheckpointAsync(item, discard: true); }
                catch (Exception ex) when (FileError(ex)) { _home.SessionNote = Strings.RecoveryFailed; }
            }
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) when (FileError(ex))
        {
            ShowError(Strings.SaveError, ex);
            return false;
        }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose || e.Cancel)
            return;
        if (BusyShade.IsVisible || MessageShade.IsVisible || Print.IsExporting)
        {
            e.Cancel = true;
            return;
        }
        if (CommandShade.IsVisible)
            EndSearch();
        if (SettingsLayer.IsVisible)
            CloseSettings(immediate: true);
        if (Drawing.IsDialogOpen)
        {
            e.Cancel = true;
            return;
        }
        Drawing.FinishStroke();
        Remember();
        int dirty = _home.All.Count(item => item.IsDirty);
        if (dirty == 0)
        {
            // Undo can return to the saved revision between two timer ticks.
            if (_library!.HasPendingCopies)
            {
                e.Cancel = true;
                _ = ResolveCloseAsync(false);
            }
            return;
        }
        e.Cancel = true;
        ShowMessage(Strings.CloseHeading, dirty == 1 ? Strings.CloseOne : string.Format(Strings.CloseText, dirty),
            closing: true);
    }

    private async void SaveAll_Click(object? sender, RoutedEventArgs e) => await ResolveCloseAsync(false);
    private async void Discard_Click(object? sender, RoutedEventArgs e) => await ResolveCloseAsync(true);

    private async Task ResolveCloseAsync(bool discard)
    {
        MessageShade.IsVisible = false;
        if (_closingTab is { } tab)
        {
            _closingTab = null;
            await FinishClosingTabAsync(tab, discard);
            return;
        }
        SetBusy(true);
        try
        {
            // Finish the original Closing event before requesting the final close.
            await Task.Yield();
            foreach (var item in _home.All.ToArray())
            {
                if (discard || !item.IsDirty)
                    await _library!.CheckpointAsync(item, discard: true);
                else if (!await SaveAsync(item, false))
                    return;
            }
            _allowClose = true;
            Close();
        }
        catch (Exception ex) when (FileError(ex)) { ShowError(Strings.SaveError, ex); }
        finally { SetBusy(false); }
    }

    private void SetBusy(bool busy)
    {
        BusyShade.IsVisible = busy;
        WorkspaceHost.IsEnabled = Print.IsEnabled = HomeScreen.IsEnabled = !busy && !MessageShade.IsVisible;
        if (!busy && MessageShade.IsVisible)
            CancelButton.Focus();
    }

    private void ShowError(string heading, Exception ex) => ShowMessage(heading, ex switch
    {
        NewerFormatException => Strings.NewFileFormat,
        FileChangedException => Strings.FileChanged,
        InvalidDataException => Strings.BrokenFile,
        NotSupportedException => Strings.LocalOnly,
        _ => Strings.FileProblem
    });

    private void ShowMessage(string heading, string body, bool closing = false)
    {
        MessageHeading.Text = heading;
        MessageBody.Text = body;
        SaveAllButton.Content = _closingTab is null ? Strings.SaveAll : Strings.SaveFile;
        CancelButton.Content = closing ? Strings.Cancel : Strings.Dismiss;
        DiscardButton.IsVisible = SaveAllButton.IsVisible = closing;
        MessageShade.IsVisible = true;
        WorkspaceHost.IsEnabled = Print.IsEnabled = HomeScreen.IsEnabled = false;
        CancelButton.Focus();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Dismiss();

    private void Dismiss()
    {
        MessageShade.IsVisible = false;
        _closingTab = null;
        WorkspaceHost.IsEnabled = Print.IsEnabled = HomeScreen.IsEnabled = true;
    }

    private bool HandleFileKey(KeyEventArgs e)
    {
        if (BusyShade.IsVisible)
            return true;
        if (MessageShade.IsVisible)
        {
            if (e.Key == Key.Escape)
                Dismiss();
            return true;
        }
        if (e.Key == Key.O && e.KeyModifiers == KeyModifiers.Control)
            _ = OpenAsync();
        else if (e.Key == Key.S && _home.Active is { IsTest: false } &&
            (e.KeyModifiers == KeyModifiers.Control || e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift)))
            RequestSave(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        else
            return false;
        return true;
    }
}
