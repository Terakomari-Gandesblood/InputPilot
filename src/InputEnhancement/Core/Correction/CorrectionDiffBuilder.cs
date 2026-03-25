using System.Globalization;

namespace InputEnhancement.Core.Correction;

public static class CorrectionDiffBuilder
{
    private enum DiffOpKind
    {
        Equal = 0,
        Delete = 1,
        Insert = 2
    }

    private sealed record DiffOp(DiffOpKind Kind, string Text);

    public static IReadOnlyList<TextEdit> Build(string original, string corrected)
    {
        original ??= string.Empty;
        corrected ??= string.Empty;

        if (string.Equals(original, corrected, StringComparison.Ordinal))
            return Array.Empty<TextEdit>();

        var a = SplitTextElements(original);
        var b = SplitTextElements(corrected);

        int m = a.Length;
        int n = b.Length;

        var dp = new int[m + 1, n + 1];

        for (int i = 1; i <= m; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                if (string.Equals(a[i - 1], b[j - 1], StringComparison.Ordinal))
                    dp[i, j] = dp[i - 1, j - 1] + 1;
                else
                    dp[i, j] = Math.Max(dp[i - 1, j], dp[i, j - 1]);
            }
        }

        var ops = new List<DiffOp>();
        int x = m;
        int y = n;

        while (x > 0 || y > 0)
        {
            if (x > 0 && y > 0 &&
                string.Equals(a[x - 1], b[y - 1], StringComparison.Ordinal))
            {
                ops.Add(new DiffOp(DiffOpKind.Equal, a[x - 1]));
                x--;
                y--;
            }
            else if (y > 0 && (x == 0 || dp[x, y - 1] >= dp[x - 1, y]))
            {
                ops.Add(new DiffOp(DiffOpKind.Insert, b[y - 1]));
                y--;
            }
            else
            {
                ops.Add(new DiffOp(DiffOpKind.Delete, a[x - 1]));
                x--;
            }
        }

        ops.Reverse();

        var edits = new List<TextEdit>();
        int originalIndex = 0;

        int editStart = -1;
        var originalParts = new List<string>();
        var replacementParts = new List<string>();

        void FlushEdit()
        {
            if (editStart < 0)
                return;

            edits.Add(new TextEdit
            {
                Start = editStart,
                Length = originalParts.Count,
                OriginalText = string.Concat(originalParts),
                ReplacementText = string.Concat(replacementParts)
            });

            editStart = -1;
            originalParts.Clear();
            replacementParts.Clear();
        }

        foreach (var op in ops)
        {
            switch (op.Kind)
            {
                case DiffOpKind.Equal:
                    FlushEdit();
                    originalIndex++;
                    break;

                case DiffOpKind.Delete:
                    if (editStart < 0)
                        editStart = originalIndex;

                    originalParts.Add(op.Text);
                    originalIndex++;
                    break;

                case DiffOpKind.Insert:
                    if (editStart < 0)
                        editStart = originalIndex;

                    replacementParts.Add(op.Text);
                    break;
            }
        }

        FlushEdit();
        return edits;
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