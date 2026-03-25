using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace InputEnhancement.Platform.Win32;

/// <summary>
/// 键盘 + 鼠标 全局低层 Hook
/// - WasKeyPressed: 只记录 KeyDown
/// - HasAnyActivity: 键盘或鼠标发生过动作
/// - ShouldSuppressKey: 允许外部决定是否吞键
/// </summary>
public sealed class Win32InputHookActivity : IKeyboardActivity, IDisposable
{
    private readonly int[] _pressed = new int[256]; // 用数组下标 [vk] 存某个虚拟键是否被按过
    private readonly int[] _isDown = new int[256];
    private int _anyActivityFlag;

    // 由外部决定是否吞键
    public Func<int, bool>? ShouldSuppressKey { get; set; }

    // 保存引用，否则委托可能被 GC 回收，Hook 回调不起作用
    private readonly LowLevelKeyboardProc _kbdProc;
    private readonly LowLevelMouseProc _mouseProc;

    // Hook ID，Dispose 时需要用到
    private IntPtr _kbdHookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;

    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYUP = 0x0105;

    public Win32InputHookActivity()
    {
        _kbdProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;

        _kbdHookId = SetKeyboardHook(_kbdProc);
        _mouseHookId = SetMouseHook(_mouseProc);

        if (_kbdHookId == IntPtr.Zero)
            throw new InvalidOperationException($"Keyboard hook install failed. Win32Error={Marshal.GetLastWin32Error()}");

        if (_mouseHookId == IntPtr.Zero)
        {
            if (_kbdHookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_kbdHookId);
                _kbdHookId = IntPtr.Zero;
            }

            throw new InvalidOperationException($"Mouse hook install failed. Win32Error={Marshal.GetLastWin32Error()}");
        }

        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    public void ResetState()
    {
        for (int i = 0; i < 256; i++)
        {
            Interlocked.Exchange(ref _pressed[i], 0);
            Interlocked.Exchange(ref _isDown[i], 0);
        }

        Interlocked.Exchange(ref _anyActivityFlag, 0);
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        switch (e.Reason)
        {
            case SessionSwitchReason.SessionLock:
            case SessionSwitchReason.SessionUnlock:
            case SessionSwitchReason.ConsoleConnect:
            case SessionSwitchReason.ConsoleDisconnect:
            case SessionSwitchReason.RemoteConnect:
            case SessionSwitchReason.RemoteDisconnect:
                ResetState();
                break;
        }
    }

    public bool HasAnyActivity() => Interlocked.Exchange(ref _anyActivityFlag, 0) == 1;

    public bool WasKeyPressed(int virtualKey)
    {
        if ((uint)virtualKey >= 256) return false;
        return Interlocked.Exchange(ref _pressed[virtualKey], 0) == 1;
    }

    public bool IsKeyDown(int virtualKey)
    {
        if ((uint)virtualKey >= 256) return false;
        return Interlocked.CompareExchange(ref _isDown[virtualKey], 0, 0) == 1;
    }

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;

        if (_kbdHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_kbdHookId);
            _kbdHookId = IntPtr.Zero;
        }

        if (_mouseHookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHookId);
            _mouseHookId = IntPtr.Zero;
        }
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int vk = (int)info.vkCode;

                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    if ((uint)vk < 256)
                    {
                        Interlocked.Exchange(ref _pressed[vk], 1);
                        Interlocked.Exchange(ref _isDown[vk], 1);
                    }

                    Interlocked.Exchange(ref _anyActivityFlag, 1);

                    var shouldSuppress = ShouldSuppressKey;
                    if (shouldSuppress != null && shouldSuppress(vk))
                        return (IntPtr)1;
                }
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
                {
                    if ((uint)vk < 256)
                        Interlocked.Exchange(ref _isDown[vk], 0);
                }
            }
        }
        catch {}

        return CallNextHookEx(_kbdHookId, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();

            // 鼠标点击、滚轮滚动
            if (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN || msg == WM_MBUTTONDOWN || msg == WM_MOUSEWHEEL)
            {
                Interlocked.Exchange(ref _anyActivityFlag, 1);
            }
        }

        return CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    private static IntPtr SetKeyboardHook(LowLevelKeyboardProc proc)
    {
        using var cur = Process.GetCurrentProcess();
        using var mod = cur.MainModule!;
        IntPtr hMod = GetModuleHandle(mod.ModuleName);
        return SetWindowsHookEx(WH_KEYBOARD_LL, proc, hMod, 0);
    }

    private static IntPtr SetMouseHook(LowLevelMouseProc proc)
    {
        using var cur = Process.GetCurrentProcess();
        using var mod = cur.MainModule!;
        IntPtr hMod = GetModuleHandle(mod.ModuleName);
        return SetWindowsHookEx(WH_MOUSE_LL, proc, hMod, 0);
    }

    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;

    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;

    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_MOUSEWHEEL = 0x020A;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);
}