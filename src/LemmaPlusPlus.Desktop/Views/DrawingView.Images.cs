using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using LemmaPlusPlus.Core.Files;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Desktop.Resources;
using LemmaPlusPlus.Desktop.ViewModels;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop.Views;

public sealed partial class DrawingView
{
    internal event Action? ExportFailed;
    private ImmutableList<Stroke> _copied = [];
    private bool _importing;
    private static readonly DataFormat<string> SelectionId =
        DataFormat.CreateStringApplicationFormat("lemma-selection-id");
    private static readonly FilePickerFileType Pictures = new("PNG, JPEG, WebP, BMP, GIF")
    {
        Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp", "*.gif"]
    };
    private string? _copyId;
    private const int ImageByteLimit = 12 * 1024 * 1024;

    private void InitializeImages()
    {
        DragDrop.SetAllowDrop(PenPad, true);
        DragDrop.AddDragOverHandler(PenPad, (_, e) =>
        {
            bool accept = DataContext is DrawingViewModel { IsTest: false } && !IsDialogOpen &&
                (e.DataTransfer.Contains(DataFormat.File) || e.DataTransfer.Contains(DataFormat.Bitmap));
            e.DragEffects = accept ? e.DragEffects & DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        DragDrop.AddDropHandler(PenPad, (_, e) =>
        {
            if (DataContext is not DrawingViewModel { IsTest: false } model || IsDialogOpen)
                return;
            e.Handled = true;
            e.DragEffects &= DragDropEffects.Copy;
            if (e.DragEffects != DragDropEffects.None)
                Import(model, false, e.DataTransfer, e.GetPosition(PenPad));
        });
    }

    private static bool TransferError(Exception ex) => ex is IOException or InvalidDataException or
        ArgumentException or InvalidOperationException or UnauthorizedAccessException or NotSupportedException or
        System.Runtime.InteropServices.ExternalException;

    private async void Copy(DrawingViewModel model, bool cut)
    {
        if (!model.HasSelection)
            return;
        var selection = _copied = model.Editor.CopySelection();
        _copyId = null;
        if (cut)
            PenPad.Edit(e => e.Delete());
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            return;
        try
        {
            // The token lets Ctrl+V distinguish our editable selection from a later external copy.
            var token = Guid.NewGuid().ToString("N");
            var item = DataTransferItem.Create(SelectionId, token);
            bool light = model.IsLight;
            item.Set(DataFormat.Bitmap, () =>
            {
                using var stream = new MemoryStream(SelectionExporter.Encode(selection, false, light, 2048));
                return new Bitmap(stream);
            });
            var data = new DataTransfer();
            data.Add(item);
            await clipboard.SetDataAsync(data);
            if (_copied == selection)
                _copyId = token;
        }
        catch (Exception ex) when (TransferError(ex) || ex is OperationCanceledException)
        {
            // Keep the editable selection even when the OS clipboard is unavailable.
        }
    }

    private void Paste(DrawingViewModel model)
    {
        if (_copyId == null && !_copied.IsEmpty)
            Insert(model, _copied);
        else
            Import(model, true, allowEditable: true);
    }

    private void Insert(DrawingViewModel model, ImmutableList<Stroke> strokes, Point? at = null)
    {
        var p = at ?? new Point(PenPad.Bounds.Width / 2, PenPad.Bounds.Height / 2);
        var center = model.View.ToWorld(p.X, p.Y);
        model.ToolIndex = (int)DrawingTool.Select;
        PenPad.Edit(e => e.Paste(strokes, center));
    }

    private void StartTransfer()
    {
        FinishStroke();
        _importing = true;
        ModalChanged?.Invoke(true);
        CanvasRow.IsEnabled = HeaderRow.IsEnabled = ToolRow.IsEnabled = FooterRow.IsEnabled = FloatingBar.IsEnabled = false;
    }

    private void EndTransfer()
    {
        _importing = false;
        SetOverlay(null);
    }

    private static async Task<byte[]> FileBytes(IStorageFile file)
    {
        await using var input = await file.OpenReadAsync();
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[65536];
        int read;
        while ((read = await input.ReadAsync(chunk)) > 0)
        {
            if (buffer.Length + read > ImageByteLimit)
                throw new InvalidDataException();
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    private static byte[] BitmapBytes(Bitmap bitmap)
    {
        if ((long)bitmap.PixelSize.Width * bitmap.PixelSize.Height > 16_000_000)
            throw new InvalidDataException();
        using var buffer = new MemoryStream();
        bitmap.Save(buffer, PngBitmapEncoderOptions.Default);
        return buffer.ToArray();
    }

    private async void Import(DrawingViewModel model, bool clipboard, IDataTransfer? drop = null,
        Point? at = null, bool allowEditable = false)
    {
        if (_importing || TopLevel.GetTopLevel(this) is not { } host)
            return;
        StartTransfer();
        try
        {
            byte[] bytes;
            if (drop != null)
            {
                if (drop.TryGetFiles()?.OfType<IStorageFile>().FirstOrDefault() is { } dropped)
                    bytes = await FileBytes(dropped);
                else
                    bytes = BitmapBytes(drop.TryGetBitmap() ?? throw new InvalidDataException());
            }
            else if (clipboard)
            {
                var source = host.Clipboard ?? throw new InvalidDataException();
                if (allowEditable && _copyId != null && await source.TryGetValueAsync(SelectionId) == _copyId)
                {
                    Insert(model, _copied);
                    return;
                }
                using var file = await source.TryGetFileAsync() as IStorageFile;
                if (file != null)
                    bytes = await FileBytes(file);
                else if (await source.TryGetBitmapAsync() is { } bitmap)
                {
                    using (bitmap)
                        bytes = BitmapBytes(bitmap);
                }
                else
                {
                    var text = await source.TryGetTextAsync() ?? throw new InvalidDataException();
                    Insert(model, [StampFactory.CreateText(text, default, LabelSize.Value, model.SelectedColor)]);
                    return;
                }
            }
            else
            {
                var files = await host.StorageProvider.OpenFilePickerAsync(new()
                {
                    Title = Strings.InsertImage, AllowMultiple = false, FileTypeFilter = [Pictures]
                });
                using var file = files.FirstOrDefault();
                if (file is null)
                    return;
                bytes = await FileBytes(file);
            }
            var w = PenPad.Bounds.Width * 0.75 / model.View.Zoom;
            var h = PenPad.Bounds.Height * 0.75 / model.View.Zoom;
            var image = await Task.Run(() => StampFactory.CreateImage(bytes, default, w, h));
            if (DataContext == model)
                Insert(model, [image], at);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (TransferError(ex)) { ImportFailed?.Invoke(); }
        finally { EndTransfer(); }
    }

    private void ExportPng_Click(object? sender, RoutedEventArgs e) => ExportSelection(false);
    private void ExportJpeg_Click(object? sender, RoutedEventArgs e) => ExportSelection(true);

    private async void ExportSelection(bool jpeg)
    {
        if (DataContext is not DrawingViewModel { HasSelection: true } model || IsDialogOpen ||
            TopLevel.GetTopLevel(this) is not { } host)
            return;
        StartTransfer();
        try
        {
            var selection = model.Editor.CopySelection();
            string ext = jpeg ? "jpg" : "png";
            var format = new FilePickerFileType(jpeg ? "JPEG" : "PNG")
            {
                Patterns = jpeg ? ["*.jpg", "*.jpeg"] : ["*.png"]
            };
            var title = string.Concat(model.Title.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
            using var file = await host.StorageProvider.SaveFilePickerAsync(new()
            {
                Title = "Export selection", FileTypeChoices = [format], DefaultExtension = ext,
                SuggestedFileName = $"{title}-selection.{ext}", ShowOverwritePrompt = true
            });
            if (file == null)
                return;
            string path = file.TryGetLocalPath() ?? throw new NotSupportedException();
            var stamp = FileStamp.Read(path);
            bool light = model.IsLight;
            await Task.Run(() => SelectionExporter.Save(path, selection, jpeg, light, stamp));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (TransferError(ex)) { ExportFailed?.Invoke(); }
        finally { EndTransfer(); }
    }
}
