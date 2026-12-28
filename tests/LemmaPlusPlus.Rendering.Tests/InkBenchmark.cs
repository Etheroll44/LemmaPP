using System.Diagnostics;
using LemmaPlusPlus.Core.Ink;
using SkiaSharp;

namespace LemmaPlusPlus.Rendering.Tests;

public class InkBenchmark
{
    [Fact]
    public void MeasureDenseCanvasWhenRequested()
    {
        if (Environment.GetEnvironmentVariable("LEMMA_BENCHMARK") is not { Length: > 0 } path)
            return;

        var pad = new InkDocument();
        var random = new Random(17);
        for (int i = 0; i < 2000; i++)
        {
            int x = random.Next(20, 1180);
            int y = random.Next(40, 680);
            pad.Begin(new(x, y, 0), 0xFFB398FF);
            for (int j = 1; j < 24; j++)
                pad.Move(new(x + j * 3, y + random.Next(-10, 11), j / 24f));
            pad.End();
        }

        using var bitmap = new SKBitmap(1280, 720);
        using var canvas = new SKCanvas(bitmap);
        var paper = new Paper(false, true, true);
        pad.Begin(new(100, 100, 0.3f), 0xFFFFFFFF);
        var replay = Measure(i =>
        {
            pad.Move(new(100 + i, 101, 0.5f));
            paper.Draw(canvas, 1280, 720, Viewport.Origin);
            InkRenderer.Draw(canvas, pad.Snapshot());
        });
        using var layer = new InkLayer();
        var cached = Measure(i =>
        {
            pad.Move(new(160 + i, 102, 0.5f));
            layer.Draw(canvas, 1280, 720, paper, Viewport.Origin, pad.Capture());
        });
        pad.End();
        var rapid = Measure(i =>
        {
            pad.Begin(new(100 + i, 100, 0.3f), 0xFFFFFFFF);
            for (int j = 1; j < 24; j++)
                pad.Move(new(100 + i + j * 3, 100 + j * 2, j / 24f));
            pad.End();
            layer.Draw(canvas, 1280, 720, paper, Viewport.Origin, pad.Capture());
        });
        var pan = Measure(i =>
            layer.Draw(canvas, 1280, 720, paper, Viewport.Origin.Pan(i * 3, -i * 2), pad.Capture()));
        string Erase(bool partial)
        {
            var editor = new InkEditor();
            editor.Document.Load(pad.Completed);
            editor.Begin(DrawingTool.Eraser, new(250, 320), new(0xff000000, 3), Viewport.Origin,
                partialErase: partial);
            return Measure(i =>
            {
                editor.Move(new(250 + (i + 5) * 10, 320));
                layer.Draw(canvas, 1280, 720, paper, Viewport.Origin, editor.CaptureFrame(),
                    editor.CaptureOverlay().Hidden);
            });
        }
        string Release(bool partial)
        {
            var editor = new InkEditor();
            editor.Document.Load(pad.Completed);
            return Measure(i =>
            {
                editor.Finish();
                layer.Draw(canvas, 1280, 720, paper, Viewport.Origin, editor.CaptureFrame());
            }, i =>
            {
                editor.Begin(DrawingTool.Eraser, new(230 + (i + 4) * 15, 320),
                    new(0xff000000, 3), Viewport.Origin, partialErase: partial);
                var hidden = editor.CaptureOverlay().Hidden;
                layer.Draw(canvas, 1280, 720, paper, Viewport.Origin, editor.CaptureFrame(),
                    hidden.IsEmpty ? null : hidden);
            });
        }
        File.WriteAllLines(path, [
            "Skia CPU, 1280 x 720, 2000 strokes x 24 samples, 4 warmups + 30 frames per case",
            $"Full replay, one new sample per frame: {replay}",
            $"Cached, one new sample per frame: {cached}",
            $"Cached, a whole new 24-sample stroke per frame: {rapid}",
            $"Cached, pan by (3, -2) pixels per frame: {pan}",
            $"Whole stroke eraser, moving 10 pixels per frame: {Erase(false)}",
            $"Partial eraser, moving 10 pixels per frame: {Erase(true)}",
            $"Whole stroke eraser, release after preview: {Release(false)}",
            $"Partial eraser, release after preview: {Release(true)}"
        ]);
    }

    private static string Measure(Action<int> draw, Action<int>? prepare = null)
    {
        const int warmup = 4;
        double[] milliseconds = new double[30];
        for (int i = -warmup; i < milliseconds.Length; i++)
        {
            prepare?.Invoke(i);
            var start = Stopwatch.GetTimestamp();
            draw(i);
            if (i >= 0)
                milliseconds[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        Array.Sort(milliseconds);
        double median = (milliseconds[14] + milliseconds[15]) / 2;
        return $"median {median:F3} ms, p95 {milliseconds[28]:F3} ms";
    }
}
