namespace InputEnhancement.Core.LLM;

/// <summary>
/// 区分“用户主动取消”和“HTTP 超时取消”。
/// </summary>
public sealed class LlmTimeoutException : Exception
{
    public LlmTimeoutException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}