namespace InputEnhancement.Core.LLM;

public sealed class LlmConfigException : Exception
{
    public LlmConfigException(string message) : base(message) { }
}