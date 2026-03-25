namespace InputEnhancement.Core.LLM;

public static class LlmUrlUtil
{
    // 标准化 BaseUrl
    public static string NormalizeBaseUrl(string raw, bool stripTrailingV1 = true)
    {
        raw = (raw ?? string.Empty).Trim();
        raw = raw.TrimEnd('/');

        if (stripTrailingV1 && raw.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            raw = raw[..^3].TrimEnd('/');

        return raw;
    }

    // 确保 BaseAddress 以 / 结尾。
    public static string EnsureTrailingSlash(string baseUrl)
    {
        var s = (baseUrl ?? string.Empty).Trim();
        return s.EndsWith("/") ? s : s + "/";
    }

    // 把API path 转换成相对路径
    public static string NormalizePathToRelative(string? path, string fallbackRelative)
    {
        var p = (path ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(p))
            p = fallbackRelative;

        while (p.StartsWith("/")) p = p[1..];

        return p;
    }
}