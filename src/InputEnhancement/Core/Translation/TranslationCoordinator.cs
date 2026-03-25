using InputEnhancement.Core.Config;
using InputEnhancement.Core.Diagnostics;
using InputEnhancement.Core.Probe;

namespace InputEnhancement.Core.Translation;

public sealed class TranslationCoordinator
{
    private readonly TranslationService _translationService;
    private readonly ErrorReporterService _errorReporter;
    private readonly AppWhitelistService _appWhitelistService;

    private bool _enabled = true;
    private string _targetLanguage = "English";
    private CancellationTokenSource? _cts;

    public bool IsRunning => _cts != null;

    public TranslationCoordinator(
        TranslationService translationService,
        ErrorReporterService errorReporter,
        AppWhitelistService appWhitelistService)
    {
        _translationService = translationService ?? throw new ArgumentNullException(nameof(translationService));
        _errorReporter = errorReporter ?? throw new ArgumentNullException(nameof(errorReporter));
        _appWhitelistService = appWhitelistService ?? throw new ArgumentNullException(nameof(appWhitelistService));
    }

    public void ApplySettings(AppSettings s)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));

        _enabled = s.Translation.Enabled;
        _targetLanguage = string.IsNullOrWhiteSpace(s.Translation.TargetLanguage)
            ? "English"
            : s.Translation.TargetLanguage.Trim();

        _appWhitelistService.ApplySettings(s);
    }

    public TranslationRequest? TryCreateRequest()
    {
        if (!_enabled)
            return null;

        if (!_appWhitelistService.IsFocusedAppAllowedForTranslation())
            return null;

        var probe = ContextProbe.TryGetPreCaretText(2000);

        if (!probe.ShouldAttend)
            return null;

        if (string.IsNullOrWhiteSpace(probe.SelectedText))
            return null;

        return new TranslationRequest
        {
            OriginalText = probe.SelectedText   // 不加Trim()
        };
    }

    public async Task<TranslationResult?> ExecuteAsync(TranslationRequest request)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;

        try
        {
            return await _translationService.TranslateAsync(
                request.OriginalText,
                _targetLanguage,
                cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ex, source: "LLM translation");
            return null;
        }
        finally
        {
            if (ReferenceEquals(_cts, cts))
                _cts = null;

            cts.Dispose();
        }
    }

    public void Cancel()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts == null) return;

        try { cts.Cancel(); }
        catch { }
        finally { cts.Dispose(); }
    }
}