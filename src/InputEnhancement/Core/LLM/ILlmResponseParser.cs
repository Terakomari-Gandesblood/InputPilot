namespace InputEnhancement.Core.LLM;

public interface ILlmResponseParser
{
    string? ExtractText(string raw);
}