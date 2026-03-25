using System.Diagnostics;
using InputEnhancement.Core.LLM;

namespace InputEnhancement.Core.Diagnostics;

// 轻量错误上报服务
public sealed class ErrorReporterService
{
    private readonly Dictionary<string, DateTimeOffset> _lastNotifyAt = new();  // 去重缓存

    public TimeSpan DuplicateSuppressWindow { get; set; } = TimeSpan.FromSeconds(15);  // 同一个错误 15 秒内只提示一次

    public LlmUserError? LastError { get; private set; }  // 最近一次错误

    public event Action<LlmUserError>? ErrorReported;  // 错误事件

    public void Report(Exception ex, string source)
    {
        if (ex == null) return;

        // 用户主动取消任务不提示
        if (ex is OperationCanceledException)
            return;

        var error = LlmErrorMapper.Map(ex, source);
        Report(error);
    }

    public void Report(LlmUserError error)
    {
        LastError = error ?? throw new ArgumentNullException(nameof(error));

        if (!ShouldNotify(error))
            return;

        // LastError = error;
        ErrorReported?.Invoke(error);
    }

    private bool ShouldNotify(LlmUserError error)
    {
        var now = DateTimeOffset.UtcNow;
        var fp = error.Fingerprint ?? string.Empty;

        if (_lastNotifyAt.TryGetValue(fp, out var lastAt))
        {
            if (now - lastAt < DuplicateSuppressWindow)
                return false;
        }

        _lastNotifyAt[fp] = now;

        // 简单清理过期记录，避免字典无限增长
        var expired = _lastNotifyAt
            .Where(x => now - x.Value > TimeSpan.FromMinutes(10))
            .Select(x => x.Key)
            .ToArray();

        foreach (var key in expired)
            _lastNotifyAt.Remove(key);

        return true;
    }
}