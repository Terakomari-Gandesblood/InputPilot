namespace InputEnhancement.Core.Config;

public static class InsertModeNames
{
    public const string Auto = "Auto";
    public const string Unicode = "Unicode";
    public const string UnicodeLines = "UnicodeLines";
    public const string Clipboard = "Clipboard";

    public static readonly string[] All =
    {
        Auto,
        Unicode,
        UnicodeLines,
        Clipboard
    };

    public static string Normalize(string? mode)
    {
        var s = (mode ?? string.Empty).Trim();

        if (s.Equals(Unicode, StringComparison.OrdinalIgnoreCase))
            return Unicode;

        if (s.Equals(UnicodeLines, StringComparison.OrdinalIgnoreCase))
            return UnicodeLines;

        if (s.Equals(Clipboard, StringComparison.OrdinalIgnoreCase))
            return Clipboard;

        return Auto;
    }
}

public static class ClipboardRestoreModeNames
{
    public const string Full = "Full";
    public const string TextOnly = "TextOnly";
    public const string None = "None";

    public static readonly string[] All =
    {
        Full,
        TextOnly,
        None
    };

    public static string Normalize(string? mode)
    {
        var s = (mode ?? string.Empty).Trim();

        if (s.Equals(Full, StringComparison.OrdinalIgnoreCase))
            return Full;

        if (s.Equals(None, StringComparison.OrdinalIgnoreCase))
            return None;

        return TextOnly;
    }
}