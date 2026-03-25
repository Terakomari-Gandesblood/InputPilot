namespace InputEnhancement.Core.LLM;

/// <summary>
/// 面向用户展示的轻量错误对象：
/// - Title / Message：给气泡提示用
/// - Detail：给调试输出或未来日志面板用
/// - Fingerprint：用于去重节流
/// </summary>
public sealed record LlmUserError
{
    public LlmErrorKind Kind { get; init; } = LlmErrorKind.Unknown;

    public string Source { get; init; } = string.Empty;

    public string Title { get; init; } = "LLM Error";

    public string Message { get; init; } = "Unknown error.";

    public string Detail { get; init; } = string.Empty;

    public string Fingerprint { get; init; } = string.Empty;

    public DateTimeOffset OccurredAtUtc { get; init; } = DateTimeOffset.UtcNow;
}