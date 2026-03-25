using System.Globalization;
using InputEnhancement.Core.Correction;

namespace InputEnhancement.UI.Correction;

public static class CorrectionHighlightBuilder
{
    public sealed record Segment(string Text, bool IsHighlighted);

    public static IReadOnlyList<Segment> BuildOriginalSegments(CorrectionResult result, int selectedEditIndex = -1)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));
        return BuildSegments(result.OriginalText, result.Edits, selectedEditIndex, useReplacementText: false);
    }

    public static IReadOnlyList<Segment> BuildCorrectedSegments(CorrectionResult result, int selectedEditIndex = -1)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));
        return BuildSegments(result.OriginalText, result.Edits, selectedEditIndex, useReplacementText: true);
    }

    private static IReadOnlyList<Segment> BuildSegments(
        string originalText,
        IReadOnlyList<TextEdit> edits,
        int selectedEditIndex,
        bool useReplacementText)
    {
        originalText ??= string.Empty;
        edits ??= Array.Empty<TextEdit>();

        var elements = SplitTextElements(originalText);
        var segments = new List<Segment>();

        int cursor = 0;

        for (int i = 0; i < edits.Count; i++)
        {
            var edit = edits[i];

            int start = Math.Clamp(edit.Start, 0, elements.Length);
            int length = Math.Clamp(edit.Length, 0, elements.Length - start);

            if (start > cursor)
            {
                segments.Add(new Segment(
                    string.Concat(elements.Skip(cursor).Take(start - cursor)),
                    false));
            }

            bool highlight = selectedEditIndex < 0 || selectedEditIndex == i;

            string text = useReplacementText
                ? (edit.ReplacementText ?? string.Empty)
                : string.Concat(elements.Skip(start).Take(length));

            if (!string.IsNullOrEmpty(text))
                segments.Add(new Segment(text, highlight));

            cursor = start + length;
        }

        if (cursor < elements.Length)
        {
            segments.Add(new Segment(
                string.Concat(elements.Skip(cursor)),
                false));
        }

        return MergeAdjacent(segments);
    }

    private static string[] SplitTextElements(string s)
    {
        if (string.IsNullOrEmpty(s))
            return Array.Empty<string>();

        var indices = StringInfo.ParseCombiningCharacters(s);
        var result = new string[indices.Length];

        for (int i = 0; i < indices.Length; i++)
        {
            int start = indices[i];
            int len = (i == indices.Length - 1 ? s.Length : indices[i + 1]) - start;
            result[i] = s.Substring(start, len);
        }

        return result;
    }

    private static IReadOnlyList<Segment> MergeAdjacent(List<Segment> segments)
    {
        if (segments.Count == 0)
            return segments;

        var merged = new List<Segment>();
        Segment current = segments[0];

        for (int i = 1; i < segments.Count; i++)
        {
            var next = segments[i];

            if (next.IsHighlighted == current.IsHighlighted)
            {
                current = current with { Text = current.Text + next.Text };
            }
            else
            {
                if (!string.IsNullOrEmpty(current.Text))
                    merged.Add(current);

                current = next;
            }
        }

        if (!string.IsNullOrEmpty(current.Text))
            merged.Add(current);

        return merged;
    }
}