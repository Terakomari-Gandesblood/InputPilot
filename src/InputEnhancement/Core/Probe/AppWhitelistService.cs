using InputEnhancement.Core.Config;

namespace InputEnhancement.Core.Probe;

/// <summary>
/// 运行时白名单判断服务
/// </summary>
public sealed class AppWhitelistService
{
    private readonly object _sync = new();

    private Dictionary<string, AppCatalogEntry> _catalogById = new(StringComparer.OrdinalIgnoreCase);

    private HashSet<string> _completionSelectedIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _completionWhitelistEnabled;

    private HashSet<string> _correctionSelectedIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _correctionWhitelistEnabled;

    private HashSet<string> _translationSelectedIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _translationWhitelistEnabled;

    public void ApplySettings(AppSettings s)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));

        var probe = s.Probe ?? new ProbeSettings();
        var catalog = probe.AppCatalog ?? Array.Empty<AppCatalogEntry>();
        var completionWhitelist = probe.CompletionAppWhitelist ?? new FeatureAppWhitelistSettings();
        var correctionWhitelist = probe.CorrectionAppWhitelist ?? new FeatureAppWhitelistSettings();
        var translationWhitelist = probe.TranslationAppWhitelist ?? new FeatureAppWhitelistSettings();

        lock (_sync)
        {
            _catalogById = catalog
                .Where(x => !string.IsNullOrWhiteSpace(x.Id))
                .ToDictionary(x => x.Id, x => NormalizeEntry(x), StringComparer.OrdinalIgnoreCase);

            _completionSelectedIds = new HashSet<string>(
                completionWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            _completionWhitelistEnabled = completionWhitelist.Enabled;

            _correctionSelectedIds = new HashSet<string>(
                correctionWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            _correctionWhitelistEnabled = correctionWhitelist.Enabled;

            _translationSelectedIds = new HashSet<string>(
                translationWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            _translationWhitelistEnabled = translationWhitelist.Enabled;
        }
    }

    public bool IsFocusedAppAllowedForCompletion()
    {
        return IsFocusedAppAllowed(
            whitelistEnabledSelector: () => _completionWhitelistEnabled,
            selectedIdsSelector: () => _completionSelectedIds);
    }

    public bool IsFocusedAppAllowedForCorrection()
    {
        return IsFocusedAppAllowed(
            whitelistEnabledSelector: () => _correctionWhitelistEnabled,
            selectedIdsSelector: () => _correctionSelectedIds);
    }

    public bool IsFocusedAppAllowedForTranslation()
    {
        return IsFocusedAppAllowed(
            whitelistEnabledSelector: () => _translationWhitelistEnabled,
            selectedIdsSelector: () => _translationSelectedIds);
    }

    private bool IsFocusedAppAllowed(
        Func<bool> whitelistEnabledSelector,
        Func<HashSet<string>> selectedIdsSelector)
    {
        bool enabled;
        Dictionary<string, AppCatalogEntry> catalog;
        HashSet<string> selectedIds;

        lock (_sync)
        {
            enabled = whitelistEnabledSelector();
            catalog = _catalogById;
            selectedIds = selectedIdsSelector();
        }

        if (!enabled)
            return true;

        if (!FocusedAppResolver.TryGetFocusedAppInfo(out var app) || app == null)
            return false;

        foreach (var appId in selectedIds)
        {
            if (!catalog.TryGetValue(appId, out var entry) || !entry.Enabled)
                continue;

            if (IsMatch(entry, app))
                return true;
        }

        return false;
    }

    private static bool IsMatch(AppCatalogEntry entry, FocusedAppInfo app)
    {
        var entryName = FocusedAppResolver.NormalizeProcessName(entry.ProcessName);
        var appName = FocusedAppResolver.NormalizeProcessName(app.ProcessName);

        // 路径优先：若两边都有路径，则优先用路径精确匹配
        if (!string.IsNullOrWhiteSpace(entry.ProcessPath) &&
            !string.IsNullOrWhiteSpace(app.ProcessPath))
        {
            if (string.Equals(
                NormalizePath(entry.ProcessPath),
                NormalizePath(app.ProcessPath),
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // 回退到进程名匹配
        return !string.IsNullOrWhiteSpace(entryName) &&
               string.Equals(entryName, appName, StringComparison.OrdinalIgnoreCase);
    }

    private static AppCatalogEntry NormalizeEntry(AppCatalogEntry x)
    {
        return new AppCatalogEntry
        {
            Id = (x.Id ?? string.Empty).Trim(),
            Name = string.IsNullOrWhiteSpace(x.Name) ? (x.ProcessName ?? string.Empty).Trim() : x.Name.Trim(),
            ProcessName = FocusedAppResolver.NormalizeProcessName(x.ProcessName),
            ProcessPath = string.IsNullOrWhiteSpace(x.ProcessPath) ? null : x.ProcessPath.Trim(),
            Enabled = x.Enabled
        };
    }

    private static string NormalizePath(string? path)
    {
        return (path ?? string.Empty).Trim();
    }
}