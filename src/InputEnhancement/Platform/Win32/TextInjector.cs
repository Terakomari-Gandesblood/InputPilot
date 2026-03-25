using System.Diagnostics;
using InputEnhancement.Core.Config;
using System.Runtime.InteropServices;

namespace InputEnhancement.Platform.Win32;

public sealed class TextInjector
{
    private const int ClipboardRetryCount = 10;  // 剪切板重试次数
    private const int ClipboardRetryDelayMs = 20;  // 重试间隔
    private const int DefaultPasteSettleDelayMs = 300;  // Ctrl+V 后等待时间
    private const int UnicodeLineEnterDelayMs = 10;  // UnicodeLines 模式下，发 Enter 后的等待时间
    private int _clipboardPasteSettleDelayMs = DefaultPasteSettleDelayMs;

    private readonly object _settingsSync = new();  // 配置加锁（改设置在UI线程，读配置在补全线程）

    private string _configuredMode = InsertModeNames.Auto;
    private string _clipboardRestoreMode = ClipboardRestoreModeNames.TextOnly;
    private InsertModeRule[] _userAutoRules = Array.Empty<InsertModeRule>();

    /// <summary>
    /// 用户 json 规则优先级更高
    /// </summary>
    private static readonly InsertModeRule[] BuiltinAutoRules =
    {
         new InsertModeRule { ProcessName = "Notepad", Mode = InsertModeNames.Clipboard },  // 记事本
         new InsertModeRule { ProcessName = "devenv", Mode = InsertModeNames.UnicodeLines },  // Visual Studio
         new InsertModeRule { ProcessName = "Code", Mode = InsertModeNames.Clipboard },  // VS Code
    };

    public void ApplySettings(AppSettings s)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));

        var completion = s.Completion ?? new CompletionSettings();

        lock (_settingsSync)
        {
            _configuredMode = InsertModeNames.Normalize(completion.InsertMode);
            _clipboardRestoreMode = ClipboardRestoreModeNames.Normalize(completion.ClipboardRestoreMode);

            _clipboardPasteSettleDelayMs = Math.Max(
                0,
                completion.ClipboardPasteSettleDelayMs > 0
                    ? completion.ClipboardPasteSettleDelayMs
                    : DefaultPasteSettleDelayMs);

            _userAutoRules = (completion.InsertModeAutoRules ?? Array.Empty<InsertModeRule>())
                .Select(NormalizeRule)
                .Where(HasAnyMatcher)
                .ToArray();
        }
    }

    public void InsertText(string text)
    {
        _ = TryInsertText(text, out _);
    }

    public bool TryInsertText(string text, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(text))
            return true;

        try
        {
            var mode = ResolveEffectiveMode();

            switch (mode)
            {
                case InsertModeNames.Unicode:
                    InsertByUnicode(text);
                    return true;

                case InsertModeNames.UnicodeLines:
                    InsertByUnicodeLines(text);
                    return true;

                case InsertModeNames.Clipboard:
                default:
                    InsertByClipboard(text);
                    return true;
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private string ResolveEffectiveMode()
    {
        string configuredMode;
        InsertModeRule[] userRules;

        lock (_settingsSync)
        {
            configuredMode = _configuredMode;
            userRules = _userAutoRules;
        }

        configuredMode = InsertModeNames.Normalize(configuredMode);

        if (!string.Equals(configuredMode, InsertModeNames.Auto, StringComparison.OrdinalIgnoreCase))
            return configuredMode;

        if (TryGetForegroundAppInfo(out var app))
        {
            var rule = FindMatchedRule(userRules, app) ?? FindMatchedRule(BuiltinAutoRules, app);
            if (rule != null)
                return InsertModeNames.Normalize(rule.Mode);
        }

        // Auto 默认Clipboard
        return InsertModeNames.Clipboard;
    }

    private static InsertModeRule? FindMatchedRule(IEnumerable<InsertModeRule> rules, ForegroundAppInfo app)
    {
        foreach (var rule in rules)
        {
            if (RuleMatches(rule, app))
                return rule;
        }

        return null;
    }

    private static bool RuleMatches(InsertModeRule rule, ForegroundAppInfo app)
    {
        bool hasName = !string.IsNullOrWhiteSpace(rule.ProcessName);
        bool hasPath = !string.IsNullOrWhiteSpace(rule.ProcessPathContains);

        if (!hasName && !hasPath)
            return false;

        bool nameOk = true;
        bool pathOk = true;

        if (hasName)
        {
            nameOk = string.Equals(
                NormalizeProcessName(rule.ProcessName),
                NormalizeProcessName(app.ProcessName),
                StringComparison.OrdinalIgnoreCase);
        }

        if (hasPath)
        {
            var needle = rule.ProcessPathContains!.Trim();
            var haystack = app.ProcessPath ?? string.Empty;

            pathOk = haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        return nameOk && pathOk;
    }

    private static bool HasAnyMatcher(InsertModeRule rule)
    {
        return !string.IsNullOrWhiteSpace(rule.ProcessName) ||
               !string.IsNullOrWhiteSpace(rule.ProcessPathContains);
    }

    private static InsertModeRule NormalizeRule(InsertModeRule rule)
    {
        if (rule == null) return new InsertModeRule();

        return new InsertModeRule
        {
            ProcessName = NormalizeProcessName(rule.ProcessName),
            ProcessPathContains = string.IsNullOrWhiteSpace(rule.ProcessPathContains)
                ? null
                : rule.ProcessPathContains.Trim(),
            Mode = NormalizeConcreteMode(rule.Mode)
        };
    }

    private static string NormalizeConcreteMode(string? mode)
    {
        var normalized = InsertModeNames.Normalize(mode);

        // Auto 规则命中后不能再返回 Auto，否则没有意义，直接兜底成 Clipboard
        return string.Equals(normalized, InsertModeNames.Auto, StringComparison.OrdinalIgnoreCase)
            ? InsertModeNames.Clipboard
            : normalized;
    }

    private static string NormalizeProcessName(string? processName)
    {
        var s = (processName ?? string.Empty).Trim();

        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            s = s[..^4];

        return s;
    }

    private static bool TryGetForegroundAppInfo(out ForegroundAppInfo app)
    {
        app = default!;

        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
            return false;

        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0)
            return false;

        try
        {
            using var process = Process.GetProcessById((int)pid);

            string processName = process.ProcessName;
            string? processPath = null;

            try
            {
                processPath = process.MainModule?.FileName;
            }
            catch
            {
                // 某些进程读 MainModule 可能失败，忽略即可
            }

            app = new ForegroundAppInfo(
                ProcessName: NormalizeProcessName(processName),
                ProcessPath: processPath);

            return true;
        }
        catch
        {
            return false;
        }
    }

    private void InsertByClipboard(string text)
    {
        text = NormalizeForClipboard(text);

        string restoreMode;
        int pasteSettleDelayMs;

        lock (_settingsSync)
        {
            restoreMode = ClipboardRestoreModeNames.Normalize(_clipboardRestoreMode);
            pasteSettleDelayMs = _clipboardPasteSettleDelayMs;
        }

        // STA 线程执行剪贴板操作
        RunInSta(() =>
        {
            ClipboardSnapshot snapshot = restoreMode switch
            {
                ClipboardRestoreModeNames.Full
                    => CaptureClipboardFullSnapshotCore(),

                ClipboardRestoreModeNames.TextOnly
                    => CaptureClipboardTextSnapshotCore(),

                _ => ClipboardSnapshot.None
            };

            try
            {
                SetClipboardTextCore(text);
                SendCtrlV();

                Thread.Sleep(pasteSettleDelayMs);
            }
            finally
            {
                RestoreClipboardSnapshotCore(snapshot, restoreMode);
            }
        });
    }

    private static string NormalizeForClipboard(string text)
    {
        return text
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Replace("\n", "\r\n");
    }

    // =========================
    // Mode 2: Unicode raw
    // =========================

    private static void InsertByUnicode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return;

        text = NormalizeForUnicodeRaw(text);

        var inputs = new List<INPUT>(text.Length * 2);

        foreach (char ch in text)
        {
            inputs.Add(CreateUnicodeKeyDown(ch));
            inputs.Add(CreateUnicodeKeyUp(ch));
        }

        SendInputsOrThrow(inputs);
    }

    private static string NormalizeForUnicodeRaw(string text)
    {
        return text
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Replace("\n", "\r\n");
    }

    // =========================
    // Mode 3: Unicode lines
    // =========================

    private static void InsertByUnicodeLines(string text)
    {
        if (string.IsNullOrEmpty(text))
            return;

        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = text.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            if (!string.IsNullOrEmpty(lines[i]))
            {
                SendUnicodeText(lines[i]);
            }

            if (i < lines.Length - 1)
            {
                SendEnter();
                Thread.Sleep(UnicodeLineEnterDelayMs);
            }
        }
    }

    private static void SendUnicodeText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return;

        var inputs = new List<INPUT>(text.Length * 2);

        foreach (char ch in text)
        {
            inputs.Add(CreateUnicodeKeyDown(ch));
            inputs.Add(CreateUnicodeKeyUp(ch));
        }

        SendInputsOrThrow(inputs);
    }

    private static void SendEnter()
    {
        var inputs = new[]
        {
            CreateKeyDown(VK_RETURN),
            CreateKeyUp(VK_RETURN)
        };

        SendInputsOrThrow(inputs);
    }

    // =========================
    // Clipboard helpers
    // =========================

    // 确保代码在 STA 线程运行
    private static void RunInSta(Action action)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            action();
            return;
        }

        Exception? captured = null;

        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });

        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (captured != null)
            throw captured;
    }

    // 捕获剪贴板数据对象快照
    private static ClipboardSnapshot CaptureClipboardFullSnapshotCore()
    {
        try
        {
            var data = ExecuteClipboardFuncWithRetry(
                () => System.Windows.Forms.Clipboard.GetDataObject());

            return new ClipboardSnapshot(
                Kind: ClipboardSnapshotKind.FullDataObject,
                Captured: true,
                HadText: false,
                Text: null,
                HadDataObject: data != null,
                DataObject: data);
        }
        catch
        {
            return ClipboardSnapshot.None;
        }
    }

    // 只捕获文本剪贴板
    private static ClipboardSnapshot CaptureClipboardTextSnapshotCore()
    {
        try
        {
            bool hasText = ExecuteClipboardFuncWithRetry(
                () => System.Windows.Forms.Clipboard.ContainsText(System.Windows.Forms.TextDataFormat.UnicodeText));

            string? text = null;

            if (hasText)
            {
                text = ExecuteClipboardFuncWithRetry(
                    () => System.Windows.Forms.Clipboard.GetText(System.Windows.Forms.TextDataFormat.UnicodeText));
            }

            return new ClipboardSnapshot(
                Kind: ClipboardSnapshotKind.TextOnly,
                Captured: true,
                HadText: hasText,
                Text: text,
                HadDataObject: false,
                DataObject: null);
        }
        catch
        {
            return ClipboardSnapshot.None;
        }
    }

    // 恢复剪贴板
    private static void RestoreClipboardSnapshotCore(ClipboardSnapshot snapshot, string restoreMode)
    {
        restoreMode = ClipboardRestoreModeNames.Normalize(restoreMode);

        if (restoreMode == ClipboardRestoreModeNames.None)
            return;

        if (!snapshot.Captured)
            return;

        try
        {
            if (restoreMode == ClipboardRestoreModeNames.Full &&
                snapshot.Kind == ClipboardSnapshotKind.FullDataObject)
            {
                if (snapshot.HadDataObject && snapshot.DataObject != null)
                {
                    ExecuteClipboardActionWithRetry(() =>
                        System.Windows.Forms.Clipboard.SetDataObject(snapshot.DataObject, true));
                }
                else
                {
                    ExecuteClipboardActionWithRetry(() =>
                        System.Windows.Forms.Clipboard.Clear());
                }

                return;
            }

            if (restoreMode == ClipboardRestoreModeNames.TextOnly &&
                snapshot.Kind == ClipboardSnapshotKind.TextOnly)
            {
                // TextOnly 模式只恢复“原来就是文本”的情况；
                // 若原来不是文本，则不清空、不强行覆盖，直接保留本次补全文本。
                if (snapshot.HadText && snapshot.Text != null)
                {
                    ExecuteClipboardActionWithRetry(() =>
                        System.Windows.Forms.Clipboard.SetText(
                            snapshot.Text,
                            System.Windows.Forms.TextDataFormat.UnicodeText));
                }

                return;
            }
        }
        catch
        {
            // 恢复失败不再抛出，避免粘贴成功但因恢复失败整体报错
        }
    }

    // 把文本写入系统剪贴板
    private static void SetClipboardTextCore(string text)
    {
        ExecuteClipboardActionWithRetry(() =>
            System.Windows.Forms.Clipboard.SetText(
                text,
                System.Windows.Forms.TextDataFormat.UnicodeText));
    }

    // 剪贴板写操作重试
    private static void ExecuteClipboardActionWithRetry(Action action)
    {
        Exception? last = null;

        for (int i = 0; i < ClipboardRetryCount; i++)
        {
            try
            {
                action();
                return;
            }
            catch (ExternalException ex)
            {
                last = ex;
                Thread.Sleep(ClipboardRetryDelayMs);
            }
        }

        throw new InvalidOperationException("剪切板当前被其他程序占用，写入失败。", last);
    }

    private static T ExecuteClipboardFuncWithRetry<T>(Func<T> func)
    {
        Exception? last = null;

        for (int i = 0; i < ClipboardRetryCount; i++)
        {
            try
            {
                return func();
            }
            catch (ExternalException ex)
            {
                last = ex;
                Thread.Sleep(ClipboardRetryDelayMs);
            }
        }

        throw new InvalidOperationException("剪切板当前被其他程序占用，读取失败。", last);
    }

    // =========================
    // SendInput helpers
    // =========================

    // 构造 Unicode 字符按下事件
    private static INPUT CreateUnicodeKeyDown(char ch)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,
                    wScan = ch,
                    dwFlags = KEYEVENTF_UNICODE,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };
    }

    private static INPUT CreateUnicodeKeyUp(char ch)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,
                    wScan = ch,
                    dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };
    }

    private static void SendCtrlV()
    {
        var inputs = new[]
        {
            CreateKeyDown(VK_CONTROL),
            CreateKeyDown(VK_V),
            CreateKeyUp(VK_V),
            CreateKeyUp(VK_CONTROL)
        };

        SendInputsOrThrow(inputs);
    }

    private static INPUT CreateKeyDown(ushort vk)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = 0,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };
    }

    private static INPUT CreateKeyUp(ushort vk)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = KEYEVENTF_KEYUP,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };
    }

    private static void SendInputsOrThrow(IReadOnlyList<INPUT> inputs)
    {
        if (inputs == null || inputs.Count == 0)
            return;

        var arr = inputs as INPUT[] ?? inputs.ToArray();

        uint sent = SendInput((uint)arr.Length, arr, Marshal.SizeOf<INPUT>());
        if (sent != arr.Length)
        {
            int err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"发送按键失败，Win32Error={err}。");
        }
    }

    private enum ClipboardSnapshotKind
    {
        None = 0,
        TextOnly = 1,
        FullDataObject = 2
    }

    private sealed record ClipboardSnapshot(
        ClipboardSnapshotKind Kind,
        bool Captured,
        bool HadText,
        string? Text,
        bool HadDataObject,
        System.Windows.Forms.IDataObject? DataObject)
    {
        public static ClipboardSnapshot None { get; } = new(
            Kind: ClipboardSnapshotKind.None,
            Captured: false,
            HadText: false,
            Text: null,
            HadDataObject: false,
            DataObject: null);
    }

    private sealed record ForegroundAppInfo(
        string ProcessName,
        string? ProcessPath);

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;

    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_V = 0x56;
    private const ushort VK_RETURN = 0x0D;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }
}