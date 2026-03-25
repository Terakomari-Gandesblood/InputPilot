using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;
using System.Runtime.InteropServices;

namespace InputEnhancement.Platform.Win32;

public static class ScreenUtil
{
    /// <summary>
    /// Convert screen PX to WPF DIP for a given visual.
    /// </summary>
    public static Point ScreenPxToDip(Visual visual, double xPx, double yPx)
    {
        var src = PresentationSource.FromVisual(visual);
        if (src?.CompositionTarget == null)
        {
            // Fallback: assume 1:1
            return new Point(xPx, yPx);
        }

        Matrix m = src.CompositionTarget.TransformFromDevice; // device(px) -> dip
        return m.Transform(new Point(xPx, yPx));
    }

    /// <summary>
    /// Clamp a DIP-positioned window into the work area of the monitor containing a screen point (px).
    /// </summary>
    public static Point ClampWindowToWorkAreaByPointPx(double desiredLeftDip, double desiredTopDip,
                                                       double windowWidthDip, double windowHeightDip,
                                                       double anchorPxX, double anchorPxY,
                                                       Visual visualForDpi)
    {
        // Get work area in PX, then convert to DIP for the same visual
        RECT waPx;
        if (!TryGetWorkAreaByPointPx(anchorPxX, anchorPxY, out waPx))
            return new Point(desiredLeftDip, desiredTopDip);

        // Convert work area corners to DIP
        var tlDip = ScreenPxToDip(visualForDpi, waPx.Left, waPx.Top);
        var brDip = ScreenPxToDip(visualForDpi, waPx.Right, waPx.Bottom);

        double minLeft = tlDip.X;
        double minTop = tlDip.Y;
        double maxLeft = brDip.X - windowWidthDip;
        double maxTop = brDip.Y - windowHeightDip;

        double clampedLeft = Math.Clamp(desiredLeftDip, minLeft, Math.Max(minLeft, maxLeft));
        double clampedTop = Math.Clamp(desiredTopDip, minTop, Math.Max(minTop, maxTop));

        return new Point(clampedLeft, clampedTop);
    }

    private static bool TryGetWorkAreaByPointPx(double x, double y, out RECT workAreaPx)
    {
        workAreaPx = default;

        POINT pt = new POINT { X = (int)Math.Round(x), Y = (int)Math.Round(y) };
        IntPtr hmon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
        if (hmon == IntPtr.Zero) return false;

        MONITORINFO mi = new MONITORINFO();
        mi.cbSize = Marshal.SizeOf<MONITORINFO>();
        if (!GetMonitorInfo(hmon, ref mi)) return false;

        workAreaPx = mi.rcWork;
        return true;
    }

    // ---- Win32 ----
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
    }
}