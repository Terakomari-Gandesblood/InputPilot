using InputEnhancement.Core.Config;
using InputEnhancement.Core.Diagnostics;
using InputEnhancement.Core.Probe;

namespace InputEnhancement.Core.Completion;

public sealed class CompletionCoordinator
{
    private readonly CompletionService _completionService;  // 实际调用 LLM 补全的服务
    private readonly AppWhitelistService _appWhitelistService;  // 白名单控制
    private readonly ErrorReporterService _errorReporter;  

    private CancellationTokenSource? _cts;  // 当前补全请求的取消源
    private int _inFlightFlag;  // 是否有请求在执行
    private bool _enabled = true;
    private int _minChars = 5;
    private int _maxChars = 300;

    public bool IsEnabled => _enabled;

    public bool IsRunning => Interlocked.CompareExchange(ref _inFlightFlag, 0, 0) == 1;

    public CompletionCoordinator(
        CompletionService completionService,
        AppWhitelistService appWhitelistService,
        ErrorReporterService errorReporter)
    {
        _completionService = completionService ?? throw new ArgumentNullException(nameof(completionService));
        _appWhitelistService = appWhitelistService ?? throw new ArgumentNullException(nameof(appWhitelistService));
        _errorReporter = errorReporter ?? throw new ArgumentNullException(nameof(errorReporter));
    }

    public void ApplySettings(AppSettings s)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));

        _enabled = s.Completion.Enabled;
        _appWhitelistService.ApplySettings(s);
        _minChars = Math.Max(1, s.Completion.ContextMinChars);
        _maxChars = Math.Max(10, s.Completion.ContextMaxChars);
    }

    public void Cancel()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts == null) return;

        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
        finally { cts.Dispose(); }
    }

    public async Task<CompletionResult?> TryCompleteAsync()
    {
        if (!_enabled)
            return null;

        if (!_appWhitelistService.IsFocusedAppAllowedForCompletion())
            return null;

        var probe = ContextProbe.TryGetPreCaretText(_maxChars);  // 获取光标前上下文

        if (!ShouldTriggerSuggestion(probe))
            return null;

        Cancel();  // 取消旧请求

        var cts = new CancellationTokenSource();
        _cts = cts;
        var ct = cts.Token;

        Interlocked.Exchange(ref _inFlightFlag, 1);

        try
        {
            var completion = await _completionService.CompleteAsync(probe, ct).ConfigureAwait(false);  // 调用 LLM 补全

            // 期间被取消则丢弃结果
            if (ct.IsCancellationRequested)
                return null;

            return string.IsNullOrWhiteSpace(completion?.GhostText) ? null : completion;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ex, source: "LLM completion");
            return null;
        }
        finally
        {
            Interlocked.Exchange(ref _inFlightFlag, 0);

            if (ReferenceEquals(_cts, cts))
                _cts = null;

            cts.Dispose();
        }
    }

    private bool ShouldTriggerSuggestion(ProbeResult probe)
    {
        if (!probe.ShouldAttend)
            return false;

        var text = probe.PreCaretText ?? probe.FullTextTail ?? string.Empty;
        return !string.IsNullOrWhiteSpace(text) && text.Trim().Length >= _minChars;
    }
}