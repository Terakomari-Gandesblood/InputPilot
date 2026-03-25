using System.Net.Http;
using System.Text.Json;

namespace InputEnhancement.Core.LLM;

public static class LlmErrorMapper
{
    public static LlmUserError Map(Exception ex, string source)
    {
        ex = Unwrap(ex);

        return ex switch
        {
            LlmConfigException cfg => Create(
                kind: LlmErrorKind.Config,
                source: source,
                title: "LLM configuration error",
                message: "请检查 Provider / Key / BaseUrl / Model 配置。",
                detail: cfg.Message),

            LlmTimeoutException timeout => Create(
                kind: LlmErrorKind.Timeout,
                source: source,
                title: "LLM request timed out",
                message: "请求超时，请稍后重试或增大 Timeout。",
                detail: timeout.Message),

            LlmHttpException http => MapHttp(http, source),

            HttpRequestException net => Create(
                kind: LlmErrorKind.Network,
                source: source,
                title: "LLM network error",
                message: "网络请求失败，请检查网络或服务地址。",
                detail: net.Message),

            _ => Create(
                kind: LlmErrorKind.Unknown,
                source: source,
                title: "LLM request failed",
                message: BuildUnknownMessage(ex),
                detail: ex.ToString())
        };
    }

    private static LlmUserError MapHttp(LlmHttpException ex, string source)
    {
        var bodySnippet = ExtractBodySnippet(ex.ResponseBody);

        return ex.StatusCode switch
        {
            400 => Create(
                kind: LlmErrorKind.InvalidRequest,
                source: source,
                title: "LLM request invalid",
                message: "请求格式错误，请检查 Provider 配置、接口路径或模型名。",
                detail: BuildDetail(ex, bodySnippet)),

            401 => Create(
                kind: LlmErrorKind.Authentication,
                source: source,
                title: "LLM authentication failed",
                message: "API Key 无效或缺失，请检查当前 Credential。",
                detail: BuildDetail(ex, bodySnippet)),

            403 => Create(
                kind: LlmErrorKind.Permission,
                source: source,
                title: "LLM permission denied",
                message: "当前 Key 无权限访问该模型或接口。",
                detail: BuildDetail(ex, bodySnippet)),

            404 => Create(
                kind: LlmErrorKind.EndpointNotFound,
                source: source,
                title: "LLM endpoint not found",
                message: "接口地址无效，请检查 BaseUrl / Path / Model。",
                detail: BuildDetail(ex, bodySnippet)),

            429 => Create(
                kind: LlmErrorKind.RateLimited,
                source: source,
                title: "LLM rate limited",
                message: "请求过于频繁或额度受限，请稍后再试。",
                detail: BuildDetail(ex, bodySnippet)),

            >= 500 and <= 599 => Create(
                kind: LlmErrorKind.Server,
                source: source,
                title: "LLM server error",
                message: "服务端暂时不可用，请稍后再试。",
                detail: BuildDetail(ex, bodySnippet)),

            _ => Create(
                kind: LlmErrorKind.Unknown,
                source: source,
                title: $"LLM HTTP {ex.StatusCode}",
                message: string.IsNullOrWhiteSpace(bodySnippet)
                    ? "请求失败，请检查当前配置或服务状态。"
                    : bodySnippet,
                detail: BuildDetail(ex, bodySnippet))
        };
    }

    private static Exception Unwrap(Exception ex)
    {
        while (ex is AggregateException agg && agg.InnerExceptions.Count == 1)
            ex = agg.InnerExceptions[0];

        return ex;
    }

    private static string BuildUnknownMessage(Exception ex)
    {
        var msg = (ex.Message ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(msg))
            return "发生未知错误。";

        return Truncate(msg, 180);
    }

    private static string BuildDetail(LlmHttpException ex, string bodySnippet)
    {
        if (string.IsNullOrWhiteSpace(bodySnippet))
            return ex.Message;

        return $"{ex.Message} | body: {bodySnippet}";
    }

    private static LlmUserError Create(
    LlmErrorKind kind,
    string? source,
    string? title,
    string? message,
    string? detail)
    {
        var safeSource = source?.Trim() ?? string.Empty;
        var safeTitle = string.IsNullOrWhiteSpace(title) ? "LLM Error" : title.Trim();
        var safeMessage = Truncate((message ?? string.Empty).Trim(), 220);
        var safeDetail = detail?.Trim() ?? string.Empty;

        return new LlmUserError
        {
            Kind = kind,
            Source = safeSource,
            Title = safeTitle,
            Message = safeMessage,
            Detail = safeDetail,
            Fingerprint = BuildFingerprint(kind, safeSource, safeTitle, safeMessage),
            OccurredAtUtc = DateTimeOffset.UtcNow
        };
    }

    private static string BuildFingerprint(
        LlmErrorKind kind,
        string source,
        string title,
        string message)
    {
        return $"{kind}|{source}|{title}|{message}";
    }

    private static string ExtractBodySnippet(string? responseBody)
    {
        var raw = (responseBody ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        // 优先尝试从常见 JSON 结构里抽 message
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;

            if (TryReadMessage(root, out var msg) && !string.IsNullOrWhiteSpace(msg))
                return Truncate(CollapseWhitespace(msg), 180);
        }
        catch
        {
            // ignore，走纯文本降级
        }

        return Truncate(CollapseWhitespace(raw), 180);
    }

    private static bool TryReadMessage(JsonElement root, out string? msg)
    {
        msg = null;

        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.String)
                {
                    msg = error.GetString();
                    return true;
                }

                if (error.ValueKind == JsonValueKind.Object &&
                    error.TryGetProperty("message", out var errMsg) &&
                    errMsg.ValueKind == JsonValueKind.String)
                {
                    msg = errMsg.GetString();
                    return true;
                }
            }

            if (root.TryGetProperty("message", out var message) &&
                message.ValueKind == JsonValueKind.String)
            {
                msg = message.GetString();
                return true;
            }
        }

        return false;
    }

    private static string CollapseWhitespace(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return string.Empty;

        return s
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Replace("\t", " ")
            .Trim();
    }

    private static string Truncate(string s, int maxChars)
    {
        if (string.IsNullOrWhiteSpace(s))
            return string.Empty;

        if (s.Length <= maxChars)
            return s;

        return s[..maxChars] + "...";
    }
}