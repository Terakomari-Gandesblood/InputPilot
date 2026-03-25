using System.Globalization;

namespace InputEnhancement.Core.Correction;

public static class CorrectionApplyUtil
{
    public static string BuildAppliedText(CorrectionResult result, int selectedEditIndex)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));

        if (!result.HasChanges || result.Edits.Count == 0 || selectedEditIndex < 0)
            return result.CorrectedText ?? result.OriginalText ?? string.Empty;

        if (selectedEditIndex >= result.Edits.Count)
            return result.CorrectedText ?? result.OriginalText ?? string.Empty;

        var edit = result.Edits[selectedEditIndex];
        var elements = SplitTextElements(result.OriginalText ?? string.Empty);

        int start = Math.Clamp(edit.Start, 0, elements.Length);
        int length = Math.Clamp(edit.Length, 0, elements.Length - start);

        var prefix = string.Concat(elements.Take(start));
        var suffix = string.Concat(elements.Skip(start + length));

        return prefix + (edit.ReplacementText ?? string.Empty) + suffix;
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
}