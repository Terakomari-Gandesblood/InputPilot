using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace InputEnhancement.Platform.Win32;

public static class Win32WindowStyles
{
    private const int GWL_EXSTYLE = -20;

    private const int WS_EX_TRANSPARENT = 0x00000020;  // 鼠标穿透
    private const int WS_EX_TOOLWINDOW = 0x00000080;  // 不出现在Alt-Tab
    private const int WS_EX_NOACTIVATE = 0x08000000;  // 不激活

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    public static void MakeClickThroughAndNoActivate(Window w)
    {
        void Apply()
        {
            var hWnd = new WindowInteropHelper(w).Handle;
            if (hWnd == IntPtr.Zero) return;

            var exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            SetWindowLong(hWnd, GWL_EXSTYLE, exStyle);
        }

        if (new WindowInteropHelper(w).Handle != IntPtr.Zero)
        {
            Apply();
        }
        else
        {
            w.SourceInitialized += (_, __) => Apply();
        }
    }
}