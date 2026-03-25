using InputEnhancement.Core.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace InputEnhancement.Platform.Win32;

/// <summary>
/// Caret locator for FollowCaret mode.
/// Output coordinates are in SCREEN PIXELS (Win32 coordinate space).
/// Strategy:
/// 1) UIA TextPattern (GetSelection -> GetBoundingRectangles)
/// 2) Win32 GetGUIThreadInfo (classic Win32/RichEdit)
///
/// Note: TextPattern2 is intentionally NOT used (commented out) due to env limitation.
/// </summary>
public sealed class CaretLocator
{
    public bool TryGetCaretRect(out Rect caretRectPx)
    {
        caretRectPx = default;

        // 1) UIAutomation TextPattern
        if (TryGetCaretRectByUia(out caretRectPx))
            return true;

        // 2) Win32 GUI thread info fallback
        if (TryGetCaretRectByGuiThreadInfo(out caretRectPx))
            return true;

        return false;
    }

    private static bool TryGetCaretRectByUia(out Rect caretRectPx)
    {
        caretRectPx = default;

        try
        {
            var el = AutomationElement.FocusedElement;
            if (el == null) return false;

            if (!el.TryGetCurrentPattern(TextPattern.Pattern, out object? patternObj) || patternObj is not TextPattern tp)
                return false;

            // If selection is available, caret is typically at the end of selection range.
            var ranges = tp.GetSelection();
            if (ranges == null || ranges.Length == 0)
                return false;

            // Some apps return multiple rects; pick the last non-empty rect.
            // GetBoundingRectangles returns double[]: [left, top, width, height, ...]
            Rect best = default;
            bool found = false;

            foreach (var r in ranges)
            {
                Rect[] rects = r.GetBoundingRectangles();
                if (rects == null || rects.Length == 0) continue;

                foreach (var rect in rects)
                {
                    if (rect.Width <= 0 || rect.Height <= 0) continue;

                    best = rect;     // 取最后一个非空 rect
                    found = true;
                }
            }

            if (!found) return false;

            caretRectPx = best;
            return true;

            // -------- TextPattern2 (disabled for now) --------
            // if (el.TryGetCurrentPattern(TextPattern2.Pattern, out object? p2Obj) && p2Obj is TextPattern2 tp2)
            // {
            //     // Some apps expose caret range directly with TextPattern2.GetCaretRange(...)
            // }
        }
        catch
        {
            return false;
        }
    }

    private static bool TryGetCaretRectByGuiThreadInfo(out Rect caretRectPx)
    {
        caretRectPx = default;

        try
        {
            GUITHREADINFO info = new GUITHREADINFO();
            info.cbSize = Marshal.SizeOf<GUITHREADINFO>();

            // GetGUIThreadInfo needs the thread that owns the foreground window.
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;

            uint tid = GetWindowThreadProcessId(hwnd, IntPtr.Zero);
            if (tid == 0) return false;

            if (!GetGUIThreadInfo(tid, ref info))
                return false;

            // rcCaret is in client coordinates of hwndCaret; convert to screen.
            var rc = info.rcCaret;

            // Some apps report 0 rect.
            if (rc.Right <= rc.Left && rc.Bottom <= rc.Top)
                return false;

            // Convert two points to screen
            POINT pt1 = new POINT(rc.Left, rc.Top);
            POINT pt2 = new POINT(rc.Right, rc.Bottom);

            if (!ClientToScreen(info.hwndCaret, ref pt1))
                return false;
            if (!ClientToScreen(info.hwndCaret, ref pt2))
                return false;

            double left = Math.Min(pt1.X, pt2.X);
            double top = Math.Min(pt1.Y, pt2.Y);
            double right = Math.Max(pt1.X, pt2.X);
            double bottom = Math.Max(pt1.Y, pt2.Y);

            double width = Math.Max(1, right - left);
            double height = Math.Max(1, bottom - top);

            caretRectPx = new Rect(left, top, width, height);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ---- Win32 ----
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct GUITHREADINFO
    {
        public int cbSize;
        public int flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
        public POINT(int x, int y) { X = x; Y = y; }
    }
}