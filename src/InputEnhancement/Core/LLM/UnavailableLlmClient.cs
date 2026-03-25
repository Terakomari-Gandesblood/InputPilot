namespace InputEnhancement.Core.LLM;

public sealed class UnavailableLlmClient : ILlmClient
{
    private readonly string _message;

    public UnavailableLlmClient(string? message = null)
    {
        _message = string.IsNullOrWhiteSpace(message)
            ? "LLM is not configured."
            : message.Trim();
    }

    public Task<string> ChatAsync(string userText, CancellationToken ct = default)
    {
        throw new LlmConfigException(_message);
    }
}