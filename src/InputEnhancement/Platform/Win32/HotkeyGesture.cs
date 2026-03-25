using System.Runtime.InteropServices;

namespace InputEnhancement.Platform.Win32;

public sealed record HotkeyGesture(
    int MainKeyVk,
    bool Ctrl = false,
    bool Alt = false,
    bool Shift = false,
    bool Win = false)
{
    public static HotkeyGesture FromVirtualKey(int vk) => new(vk);

    public static HotkeyGesture Parse(string? raw, HotkeyGesture fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return fallback;

        try
        {
            bool ctrl = false;
            bool alt = false;
            bool shift = false;
            bool win = false;
            int? mainKey = null;

            var parts = raw.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            foreach (var partRaw in parts)
            {
                var part = partRaw.Trim();

                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("Control", StringComparison.OrdinalIgnoreCase))
                {
                    ctrl = true;
                    continue;
                }

                if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                {
                    alt = true;
                    continue;
                }

                if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                {
                    shift = true;
                    continue;
                }

                if (part.Equals("Win", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("Windows", StringComparison.OrdinalIgnoreCase))
                {
                    win = true;
                    continue;
                }

                mainKey = ParseMainKey(part);
            }

            return mainKey.HasValue
                ? new HotkeyGesture(mainKey.Value, ctrl, alt, shift, win)
                : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    public bool IsTriggered(IKeyboardActivity keyboard)
    {
        if (keyboard == null) return false;
        if (!keyboard.WasKeyPressed(MainKeyVk)) return false;

        bool ctrlDown = IsAnyDownRealtime(0x11, 0xA2, 0xA3);
        bool altDown = IsAnyDownRealtime(0x12, 0xA4, 0xA5);
        bool shiftDown = IsAnyDownRealtime(0x10, 0xA0, 0xA1);
        bool winDown = IsAnyDownRealtime(0x5B, 0x5C);

        return ctrlDown == Ctrl
            && altDown == Alt
            && shiftDown == Shift
            && winDown == Win;
    }

    public bool MatchesKeyDown(IKeyboardActivity keyboard, int virtualKey)
    {
        if (keyboard == null) return false;
        if (MainKeyVk != virtualKey) return false;

        bool ctrlDown = IsAnyDownRealtime(0x11, 0xA2, 0xA3);
        bool altDown = IsAnyDownRealtime(0x12, 0xA4, 0xA5);
        bool shiftDown = IsAnyDownRealtime(0x10, 0xA0, 0xA1);
        bool winDown = IsAnyDownRealtime(0x5B, 0x5C);

        return ctrlDown == Ctrl
            && altDown == Alt
            && shiftDown == Shift
            && winDown == Win;
    }

    private static bool IsAnyDownRealtime(params int[] keys)
    {
        for (int i = 0; i < keys.Length; i++)
        {
            if (IsKeyPhysicallyDown(keys[i]))
                return true;
        }

        return false;
    }

    private static bool IsKeyPhysicallyDown(int virtualKey)
    {
        return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private static int? ParseMainKey(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        token = token.Trim();

        if (token.Equals("Tab", StringComparison.OrdinalIgnoreCase)) return 0x09;
        if (token.Equals("Esc", StringComparison.OrdinalIgnoreCase) ||
            token.Equals("Escape", StringComparison.OrdinalIgnoreCase)) return 0x1B;
        if (token.Equals("Enter", StringComparison.OrdinalIgnoreCase)) return 0x0D;
        if (token.Equals("Space", StringComparison.OrdinalIgnoreCase)) return 0x20;
        if (token.Equals("/", StringComparison.OrdinalIgnoreCase) ||
            token.Equals("Slash", StringComparison.OrdinalIgnoreCase)) return 0xBF;

        if (token.Length == 1)
        {
            char ch = token[0];

            if (ch >= 'A' && ch <= 'Z')
                return ch;

            if (ch >= 'a' && ch <= 'z')
                return char.ToUpperInvariant(ch);

            if (ch >= '0' && ch <= '9')
                return ch;
        }

        if (token.Length >= 2 && (token[0] == 'F' || token[0] == 'f'))
        {
            if (int.TryParse(token[1..], out int fn) && fn >= 1 && fn <= 24)
                return 0x70 + (fn - 1);
        }

        return null;
    }
}