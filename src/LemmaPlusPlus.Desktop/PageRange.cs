using System.Collections.Immutable;
using System.Globalization;
using LemmaPlusPlus.Core.Ink;
using LemmaPlusPlus.Rendering;

namespace LemmaPlusPlus.Desktop;

/// <summary>Explicit page numbers follow the user's order, including repeated pages.</summary>
internal static class PageRange
{
    internal static ImmutableList<InkBounds>? Resolve(ImmutableList<InkBounds> frames, string text)
    {
        if (frames.IsEmpty || string.IsNullOrWhiteSpace(text))
            return null;

        bool Parse(string value, out int page) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out page)
            && page >= 1 && page <= frames.Count;

        var chosen = ImmutableList.CreateBuilder<InkBounds>();
        foreach (var token in text.Replace('–', '-').Split(','))
        {
            var pair = token.Split('-', StringSplitOptions.TrimEntries);
            if (pair.Length > 2 || !Parse(pair[0], out int start))
                return null;
            int end = start;
            if (pair.Length == 2 && !Parse(pair[1], out end))
                return null;
            int step = start <= end ? 1 : -1;
            for (int page = start; ; page += step)
            {
                if (chosen.Count >= PdfExporter.PageLimit)
                    return null;
                chosen.Add(frames[page - 1]);
                if (page == end)
                    break;
            }
        }
        return chosen.ToImmutable();
    }
}
