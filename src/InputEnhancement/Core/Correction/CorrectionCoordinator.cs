using InputEnhancement.Core.Config;
using InputEnhancement.Core.Diagnostics;
using InputEnhancement.Core.Probe;

namespace InputEnhancement.Core.Correction;

public sealed class CorrectionCoordinator
{
    private readonly CorrectionService _correctionService;
    private readonly ErrorReporterService _errorReporter;
    private readonly AppWhitelistService _appWhitelistService;

    private CancellationTokenSource? _cts;
    private int _inFlightFlag;

    private bool _enabled = true;

    public bool IsEnabled => _enabled;

    public bool IsRunning => Interlocked.CompareExchange(ref _inFlightFlag, 0, 0) == 1;

    public CorrectionCoordinator(
    CorrectionService correctionService,
    ErrorReporterService errorReporter,
    AppWhitelistService appWhitelistService)
    {
        _correctionService = correctionService ?? throw new ArgumentNullException(nameof(correctionService));
        _errorReporter = errorReporter ?? throw new ArgumentNullException(nameof(errorReporter));
        _appWhitelistService = appWhitelistService ?? throw new ArgumentNullException(nameof(appWhitelistService));
    }

    public void ApplySettings(AppSettings s)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));

        _enabled = s.Correction.Enabled;
    }

    public void Cancel()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts == null) return;

        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
        finally { cts.Dispose(); }
    }

    public CorrectionRequest? TryCreateRequest()
    {
        if (!_enabled)
            return null;

        if (!_appWhitelistService.IsFocusedAppAllowedForCorrection())
            return null;

        // 改为只支持选中后触发
        var probe = ContextProbe.TryGetPreCaretText(1);

        if (!probe.ShouldAttend)
            return null;

        if (string.IsNullOrWhiteSpace(probe.SelectedText))
            return null;

        return new CorrectionRequest
        {
            // 保留原始选区
            OriginalText = probe.SelectedText
        };
    }

    public async Task<CorrectionResult?> ExecuteAsync(CorrectionRequest request)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        if (!_enabled)
            return null;

        if (Interlocked.CompareExchange(ref _inFlightFlag, 1, 0) == 1)
            return null;

        var cts = new CancellationTokenSource();
        _cts = cts;
        var ct = cts.Token;

        try
        {
            var result = await _correctionService.CorrectAsync(request.OriginalText, ct).ConfigureAwait(false);

            if (ct.IsCancellationRequested)
                return null;

            return result;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ex, source: "LLM correction");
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
}