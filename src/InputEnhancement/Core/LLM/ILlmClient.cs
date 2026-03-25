namespace InputEnhancement.Core.LLM;

public interface ILlmClient
{
    Task<string> ChatAsync(string userText, CancellationToken ct = default);
}