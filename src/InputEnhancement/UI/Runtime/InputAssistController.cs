using InputEnhancement.Core.Completion;
using InputEnhancement.Core.Config;
using InputEnhancement.Core.Correction;
using InputEnhancement.Core.Translation;
using InputEnhancement.Platform.Win32;
using InputEnhancement.UI.Completion;
using InputEnhancement.UI.Correction;
using InputEnhancement.UI.Translation;
using System.Windows.Threading;

namespace InputEnhancement.UI.Runtime;

public sealed class InputAssistController : IDisposable
{
    private CompletionPresenter? _completionPresenter;
    private CorrectionPresenter? _correctionPresenter;
    private TranslationPresenter? _translationPresenter;

    private readonly CompletionCoordinator _completionCoordinator;
    private readonly CorrectionCoordinator _correctionCoordinator;
    private readonly TranslationCoordinator _translationCoordinator;

    private readonly IKeyboardActivity _keyboard;
    private readonly TextInjector _injector;

    private readonly DispatcherTimer _heartbeatTimer;
    private readonly DispatcherTimer _debounceTimer;

    private bool _started;
    private int _disposed;
    private bool _completionEnabled = true;

    private CompletionResult? _currentCompletion;
    private CorrectionResult? _currentCorrection;
    private TranslationResult? _currentTranslation;

    private int _hasCompletionFlag;
    private int _hasCorrectionFlag;
    private int _hasTranslationFlag;

    private int _lastFocusedRuntimeIdHash;
    private int _pendingFocusHash;
    private int _pendingFocusCount;

    private HotkeyGesture _translationHotkey = HotkeyGesture.FromVirtualKey(0x77); // F8

    private volatile bool _enabled = true;
    private int _vkAccept = 0x09; // Tab
    private int _vkCancel = 0x1B; // Esc
    private int _vkCorrectionCycle = 0xC0; // Oem3，通常是 ` / ~ / · 所在键
    private int _selectedCorrectionEditIndex = -1; // -1 表示“全部”
    private HotkeyGesture _correctionHotkey = HotkeyGesture.FromVirtualKey(0x73); // F4
    private bool _suppressCorrectionTriggerKey = true;
    private bool _suppressTranslationTriggerKey = true;

    private int _correctionPendingFlag;
    private int _translationPendingFlag;
    private bool _ignoreNextKeyboardActivity;


    public InputAssistController(
        CompletionCoordinator completionCoordinator,
        CorrectionCoordinator correctionCoordinator,
        TranslationCoordinator translationCoordinator,
        IKeyboardActivity keyboard,
        TextInjector injector)
    {
        _completionCoordinator = completionCoordinator ?? throw new ArgumentNullException(nameof(completionCoordinator));
        _correctionCoordinator = correctionCoordinator ?? throw new ArgumentNullException(nameof(correctionCoordinator));
        _translationCoordinator = translationCoordinator ?? throw new ArgumentNullException(nameof(translationCoordinator));

        _keyboard = keyboard ?? throw new ArgumentNullException(nameof(keyboard));
        _injector = injector ?? throw new ArgumentNullException(nameof(injector));

        _heartbeatTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        _heartbeatTimer.Tick += (_, _) => HeartbeatTick();

        _debounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _debounceTimer.Tick += async (_, _) =>
        {
            _debounceTimer.Stop();
            await RunCompletionCycleAsync();
        };
    }

    public void AttachCompletionView(ICompletionView view)
    {
        _completionPresenter = new CompletionPresenter(view);
    }

    public void AttachCorrectionView(ICorrectionView view)
    {
        _correctionPresenter = new CorrectionPresenter(view);
    }

    public void AttachTranslationView(ITranslationView view)
    {
        _translationPresenter = new TranslationPresenter(view);
    }

    public void Start()
    {
        if (_completionPresenter == null)
            throw new InvalidOperationException("OverlayController: completion view not attached.");

        if (_correctionPresenter == null)
            throw new InvalidOperationException("OverlayController: correction view not attached.");

        if (_started) return;
        _started = true;

        _lastFocusedRuntimeIdHash = GetFocusedRuntimeIdHash();
        _heartbeatTimer.Start();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        _heartbeatTimer.Stop();
        _debounceTimer.Stop();

        _completionCoordinator.Cancel();
        _correctionCoordinator.Cancel();
        _translationCoordinator.Cancel();

        _completionPresenter?.Dispose();

        if (_keyboard is IDisposable d)
            d.Dispose();
    }

    public void ApplySettings(AppSettings s)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));

        _injector.ApplySettings(s);
        _completionCoordinator.ApplySettings(s);
        _correctionCoordinator.ApplySettings(s);
        _translationCoordinator.ApplySettings(s);
        
        _translationPresenter?.ApplyFloatingPanelSettings(s.FloatingPanel );

        bool wasEnabled = _enabled;
        bool oldCompletionEnabled = _completionEnabled;

        _enabled = s.General.Enabled;
        _completionEnabled = s.Completion.Enabled;

        _vkAccept = ParseVk(s.Completion.AcceptKey, fallbackVk: 0x09);
        _vkCancel = ParseVk(s.Completion.CancelKey, fallbackVk: 0x1B);

        _correctionHotkey = HotkeyGesture.Parse(
            s.Correction.TriggerKey,
            HotkeyGesture.FromVirtualKey(0x73));

        _translationHotkey = HotkeyGesture.Parse(
            s.Translation.TriggerKey,
            HotkeyGesture.FromVirtualKey(0x77));

        _correctionHotkey = HotkeyGesture.Parse(
            s.Correction.TriggerKey,
            HotkeyGesture.FromVirtualKey(0x73));

        _translationHotkey = HotkeyGesture.Parse(
            s.Translation.TriggerKey,
            HotkeyGesture.FromVirtualKey(0x77));

        _suppressCorrectionTriggerKey = s.Correction.SuppressTriggerKey;
        _suppressTranslationTriggerKey = s.Translation.SuppressTriggerKey;

        _vkCorrectionCycle = ParseVk(s.Correction.CycleKey, fallbackVk: 0xC0);

        _completionPresenter?.SetEnabled(_enabled);
        _correctionPresenter?.SetEnabled(_enabled);
        _translationPresenter?.SetEnabled(_enabled);

        if (_keyboard is Win32InputHookActivity hk)
        {
            hk.ShouldSuppressKey = vk =>
            {
                bool hasCompletion = Interlocked.CompareExchange(ref _hasCompletionFlag, 0, 0) == 1;
                bool hasCorrection = Interlocked.CompareExchange(ref _hasCorrectionFlag, 0, 0) == 1;
                bool correctionPending = Interlocked.CompareExchange(ref _correctionPendingFlag, 0, 0) == 1;
                bool hasTranslation = Interlocked.CompareExchange(ref _hasTranslationFlag, 0, 0) == 1;
                bool translationPending = Interlocked.CompareExchange(ref _translationPendingFlag, 0, 0) == 1;

                if (hasCompletion)
                    return vk == _vkAccept || vk == _vkCancel;

                if (hasCorrection)
                {
                    bool correctionHasChanges = _currentCorrection?.HasChanges == true;

                    if (correctionHasChanges)
                        return vk == _vkAccept || vk == _vkCancel || vk == _vkCorrectionCycle;

                    return vk == _vkCancel;
                }

                if (correctionPending)
                    return vk == _vkCancel;

                if (hasTranslation)
                    return vk == _vkAccept || vk == _vkCancel;

                if (translationPending)
                    return vk == _vkCancel;

                if (_suppressCorrectionTriggerKey &&
                    _correctionHotkey.MatchesKeyDown(_keyboard, vk) &&
                    CanTriggerCorrectionNow())
                {
                    return true;
                }

                if (_suppressTranslationTriggerKey &&
                    _translationHotkey.MatchesKeyDown(_keyboard, vk) &&
                    CanTriggerTranslationNow())
                {
                    return true;
                }

                return false;
            };
        }

        if (!_enabled)
        {
            ClearCompletion();
            ClearCorrection();
        }
        else if (oldCompletionEnabled && !_completionEnabled)
        {
            // 单独关闭补全时，只清补全，不影响纠错
            ClearCompletion();
            _completionCoordinator.Cancel();
            _debounceTimer.Stop();
        }

        if (wasEnabled != _enabled)
        {
            _completionCoordinator.Cancel();
            _correctionCoordinator.Cancel();

            if (_enabled)
            {
                _lastFocusedRuntimeIdHash = GetFocusedRuntimeIdHash();
                _pendingFocusHash = 0;
                _pendingFocusCount = 0;
            }
        }
    }

    public void ApplyFloatingPanelSettings(FloatingPanelSettings s)
    {
        _completionPresenter?.ApplySettings(s);
        _correctionPresenter?.ApplyFloatingPanelSettings(s);
    }

    private void HeartbeatTick()
    {
        if (!_enabled)
            return;

        if (_keyboard.WasKeyPressed(_vkCancel))
        {
            if (_currentTranslation != null || IsTranslationPending())
            {
                _translationCoordinator.Cancel();
                ClearTranslation();
                return;
            }

            if (_currentCorrection != null)
            {
                ClearCorrection();
                return;
            }

            ClearCompletion();
            return;
        }

        if (_keyboard.WasKeyPressed(_vkAccept))
        {
            if (_currentTranslation != null)
            {
                AcceptTranslation();
                return;
            }

            if (_currentCorrection != null)
            {
                if (_currentCorrection.HasChanges)
                {
                    AcceptCorrection();
                    return;
                }
            }
            else
            {
                AcceptCompletion();
                return;
            }
        }

        

        if (_currentCorrection != null &&
            _currentCorrection.HasChanges &&
            _keyboard.WasKeyPressed(_vkCorrectionCycle))
        {
            CycleCorrectionSelection();

            // 避免下一次 Heartbeat 把这次切换键当成“普通输入活动”而关闭浮窗
            _ignoreNextKeyboardActivity = true;
            return;
        }

        if (_translationHotkey.IsTriggered(_keyboard))
        {
            TriggerTranslation();
            return;
        }

        if (_correctionHotkey.IsTriggered(_keyboard))
        {
            TriggerCorrection();
            return;
        }

        if (_keyboard.HasAnyActivity())
        {
            if (_ignoreNextKeyboardActivity)
            {
                _ignoreNextKeyboardActivity = false;
                return;
            }

            if (IsTranslationPending())
            {
                _translationCoordinator.Cancel();
                ClearTranslation();
                MarkActivity();
                return;
            }

            if (_currentTranslation != null)
            {
                ClearTranslation();
                MarkActivity();
                return;
            }

            if (IsCorrectionPending())
            {
                _correctionCoordinator.Cancel();
                ClearCorrection();
                MarkActivity();
                return;
            }

            // 用户继续操作，关掉纠错窗
            if (_currentCorrection != null)
            {
                ClearCorrection();
                MarkActivity();
                return;
            }

            if (_currentCompletion != null)
                ClearCompletion();

            MarkActivity();
            return;
        }

        int ridHash = GetFocusedRuntimeIdHash();
        if (ridHash == 0)
            return;

        if (_lastFocusedRuntimeIdHash == 0)
        {
            _lastFocusedRuntimeIdHash = ridHash;
            return;
        }

        if (ridHash != _lastFocusedRuntimeIdHash)
        {
            if (_pendingFocusHash == ridHash)
                _pendingFocusCount++;
            else
            {
                _pendingFocusHash = ridHash;
                _pendingFocusCount = 1;
            }

            if (_pendingFocusCount >= 2)
            {
                _pendingFocusHash = 0;
                _pendingFocusCount = 0;
                _lastFocusedRuntimeIdHash = ridHash;

                ClearCompletion();
                ClearCorrection();
                MarkActivity();
            }

            return;
        }

        _pendingFocusHash = 0;
        _pendingFocusCount = 0;
    }

    private void MarkActivity()
    {
        _completionCoordinator.Cancel();
        _correctionCoordinator.Cancel();

        _debounceTimer.Stop();

        if (_enabled && _completionEnabled)
            _debounceTimer.Start();
    }

    private async Task RunCompletionCycleAsync()
    {
        if (!_enabled || !_completionEnabled || IsCorrectionPending() || _currentCorrection != null || _correctionCoordinator.IsRunning)
            return;

        var completion = await _completionCoordinator.TryCompleteAsync();

        if (string.IsNullOrWhiteSpace(completion?.GhostText))
        {
            ClearCompletion();
            return;
        }

        _currentCompletion = completion;
        Interlocked.Exchange(ref _hasCompletionFlag, 1);
        _completionPresenter?.ShowCompletion(completion.GhostText);
    }

    private void TriggerCorrection()
    {
        if (!_enabled)
            return;

        if (_correctionCoordinator.IsRunning || IsCorrectionPending())
            return;

        _debounceTimer.Stop();
        _completionCoordinator.Cancel();
        ClearCompletion();
        ClearCorrection();

        var request = _correctionCoordinator.TryCreateRequest();
        if (request == null)
            return;

        _selectedCorrectionEditIndex = -1;

        Interlocked.Exchange(ref _correctionPendingFlag, 1);
        _correctionPresenter?.ShowPending(request.OriginalText);

        _ignoreNextKeyboardActivity = true;

        _ = RunCorrectionCycleAsync(request);
    }

    private async Task RunCorrectionCycleAsync(CorrectionRequest request)
    {
        try
        {
            var result = await _correctionCoordinator.ExecuteAsync(request);

            if (result == null)
            {
                ClearCorrection();
                return;
            }

            _selectedCorrectionEditIndex = -1;
            _currentCorrection = result;
            Interlocked.Exchange(ref _hasCorrectionFlag, 1);
            _correctionPresenter?.Show(result, _selectedCorrectionEditIndex);
        }
        finally
        {
            Interlocked.Exchange(ref _correctionPendingFlag, 0);
        }
    }

    private void AcceptCompletion()
    {
        if (_currentCompletion == null)
            return;

        try
        {
            _injector.InsertText(_currentCompletion.CommitText);
        }
        finally
        {
            ClearCompletion();
            MarkActivity();
        }
    }

    private void AcceptCorrection()
    {
        if (_currentCorrection == null || !_currentCorrection.HasChanges)
            return;

        try
        {
            string appliedText = _selectedCorrectionEditIndex < 0
                ? _currentCorrection.CorrectedText
                : CorrectionApplyUtil.BuildAppliedText(_currentCorrection, _selectedCorrectionEditIndex);

            // 直接覆盖当前选区，不再使用 Backspace 回删逻辑。
            _injector.InsertText(appliedText);
        }
        finally
        {
            ClearCorrection();
            MarkActivity();
        }
    }

    private void ClearCompletion()
    {
        _currentCompletion = null;
        Interlocked.Exchange(ref _hasCompletionFlag, 0);
        _completionPresenter?.ClearCompletion();
    }

    private void ClearCorrection()
    {
        _currentCorrection = null;
        _selectedCorrectionEditIndex = -1;
        Interlocked.Exchange(ref _hasCorrectionFlag, 0);
        Interlocked.Exchange(ref _correctionPendingFlag, 0);
        _correctionPresenter?.Hide();
    }

    private static int GetFocusedRuntimeIdHash()
    {
        try
        {
            var el = System.Windows.Automation.AutomationElement.FocusedElement;
            if (el == null) return 0;

            var rid = el.GetRuntimeId();
            if (rid == null || rid.Length == 0) return 0;

            unchecked
            {
                int h = 17;
                for (int i = 0; i < rid.Length; i++)
                    h = h * 31 + rid[i];
                return h;
            }
        }
        catch
        {
            return 0;
        }
    }

    private static int ParseVk(string? key, int fallbackVk)
    {
        if (string.IsNullOrWhiteSpace(key)) return fallbackVk;
        key = key.Trim();

        if (key.Equals("Tab", StringComparison.OrdinalIgnoreCase)) return 0x09;
        if (key.Equals("Esc", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Escape", StringComparison.OrdinalIgnoreCase)) return 0x1B;
        if (key.Equals("Enter", StringComparison.OrdinalIgnoreCase)) return 0x0D;
        if (key.Equals("Space", StringComparison.OrdinalIgnoreCase)) return 0x20;

        if (key.Equals("Oem3", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Oem_3", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Grave", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("BackQuote", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("`", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("~", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("·", StringComparison.OrdinalIgnoreCase))
            return 0xC0;

        if (key.Length >= 2 && (key[0] == 'F' || key[0] == 'f'))
        {
            if (int.TryParse(key[1..], out int fn) && fn >= 1 && fn <= 24)
                return 0x70 + (fn - 1);
        }

        return fallbackVk;
    }

    private bool IsCorrectionPending()
    {
        return Interlocked.CompareExchange(ref _correctionPendingFlag, 0, 0) == 1;
    }

    private void CycleCorrectionSelection()
    {
        if (_currentCorrection == null || !_currentCorrection.HasChanges)
            return;

        int count = _currentCorrection.Edits.Count;
        if (count <= 0)
            return;

        if (_selectedCorrectionEditIndex < count - 1)
            _selectedCorrectionEditIndex++;
        else
            _selectedCorrectionEditIndex = -1;

        _correctionPresenter?.Show(_currentCorrection, _selectedCorrectionEditIndex);
    }

    private bool IsTranslationPending()
    {
        return Interlocked.CompareExchange(ref _translationPendingFlag, 0, 0) == 1;
    }

    private void TriggerTranslation()
    {
        if (!_enabled)
            return;

        if (_translationCoordinator.IsRunning || IsTranslationPending())
            return;

        _debounceTimer.Stop();
        _completionCoordinator.Cancel();
        ClearCompletion();
        ClearCorrection();
        ClearTranslation();

        var request = _translationCoordinator.TryCreateRequest();
        if (request == null)
            return;

        Interlocked.Exchange(ref _translationPendingFlag, 1);
        _translationPresenter?.ShowPending(request.OriginalText);

        _ignoreNextKeyboardActivity = true;
        _ = RunTranslationCycleAsync(request);
    }

    private bool CanTriggerCorrectionNow()
    {
        if (!_enabled)
            return false;

        if (_correctionCoordinator.IsRunning || IsCorrectionPending())
            return false;

        return _correctionCoordinator.TryCreateRequest() != null;
    }

    private bool CanTriggerTranslationNow()
    {
        if (!_enabled)
            return false;

        if (_translationCoordinator.IsRunning || IsTranslationPending())
            return false;

        return _translationCoordinator.TryCreateRequest() != null;
    }

    private async Task RunTranslationCycleAsync(TranslationRequest request)
    {
        try
        {
            var result = await _translationCoordinator.ExecuteAsync(request);

            if (result == null)
            {
                ClearTranslation();
                return;
            }

            _currentTranslation = result;
            Interlocked.Exchange(ref _hasTranslationFlag, 1);
            _translationPresenter?.Show(result);
        }
        finally
        {
            Interlocked.Exchange(ref _translationPendingFlag, 0);
        }
    }

    private void AcceptTranslation()
    {
        if (_currentTranslation == null)
            return;

        try
        {
            // 翻译只在“选中文本存在”时触发，因此这里直接插入，
            // 依赖目标输入框当前的选区被新文本覆盖。
            _injector.InsertText(_currentTranslation.TranslatedText);
        }
        finally
        {
            ClearTranslation();
            MarkActivity();
        }
    }

    private void ClearTranslation()
    {
        _currentTranslation = null;
        Interlocked.Exchange(ref _hasTranslationFlag, 0);
        Interlocked.Exchange(ref _translationPendingFlag, 0);
        _translationPresenter?.Hide();
    }
}