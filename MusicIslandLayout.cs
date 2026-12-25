// Pure layout/timing helpers for the side vertical lyric panel, kept separate so the
// verification suite can exercise them without creating the layered island window.
using System;
using System.Globalization;
using System.Text;

namespace VineDock
{
    internal static class MusicIslandLayout
    {
        internal const float SideWidth = 188f;
        internal const float SideHeight = 356f;
        internal const int SideLyricRows = 9;

        // Splits a lyric line into two balanced vertical columns of single grapheme clusters.
        // The first column is read first (left-to-right), then the second; long lines keep
        // rows characters per column and end with an ellipsis.
        internal static string[][] VerticalColumns(string text, int rows)
        {
            if (rows < 1) rows = 1;
            string value = text ?? "";
            int[] offsets = StringInfo.ParseCombiningCharacters(value);
            int limit = rows * 2;
            int total = Math.Min(offsets.Length, limit);
            string[] parts = new string[total];
            for (int i = 0; i < total; i++)
            {
                int from = offsets[i];
                int to = i + 1 < offsets.Length ? offsets[i + 1] : value.Length;
                parts[i] = value.Substring(from, to - from);
            }
            if (offsets.Length > limit && total > 0) parts[total - 1] = "…";
            int firstCount;
            if (total <= 1) firstCount = total;
            else firstCount = Math.Min(rows, (total + 1) / 2);
            int secondCount = total - firstCount;
            string[] first = new string[firstCount];
            string[] second = new string[secondCount];
            for (int i = 0; i < firstCount; i++) first[i] = parts[i];
            for (int i = 0; i < secondCount; i++) second[i] = parts[firstCount + i];
            return new string[][] { first, second };
        }

        // Single vertical strip for the collapsed side pill: first characters of the lyric line
        // in reading order, ending with an ellipsis when the line is longer than the strip.
        internal static string[] VerticalPrefix(string text, int count)
        {
            if (count < 1) count = 1;
            string value = text ?? "";
            int[] offsets = StringInfo.ParseCombiningCharacters(value);
            int total = Math.Min(offsets.Length, count);
            string[] parts = new string[total];
            for (int i = 0; i < total; i++)
            {
                int from = offsets[i];
                int to = i + 1 < offsets.Length ? offsets[i + 1] : value.Length;
                parts[i] = value.Substring(from, to - from);
            }
            if (offsets.Length > count && total > 0) parts[total - 1] = "…";
            return parts;
        }

        // Highlight index in grapheme units. Word-timed lines use the karaoke timeline;
        // plain LRC lines interpolate linearly across the line until the next timestamp.
        internal static double LineProgress(LyricsService.Line line, double nextAt, double clock, int length)
        {
            if (line == null || length <= 0) return 0;
            if (line.Words != null && line.Words.Length > 0) return LyricsService.Highlight(line, clock);
            double end = nextAt > line.At ? nextAt : line.At + 4.0;
            double span = Math.Max(0.25, end - line.At);
            double fraction = (clock - line.At) / span;
            if (fraction < 0) fraction = 0;
            if (fraction > 1) fraction = 1;
            return fraction * length;
        }
    }
}