namespace InputEnhancement.Core.LLM;

// LLM API 网关请求参数
public sealed class LlmOptions
{
    public string ProviderId { get; init; } = "OpenAICompatible";

    public string BaseUrl { get; init; } = "https://api.openai.com";

    public string ChatCompletionsPath { get; init; } = "v1/chat/completions";

    public string ApiKey { get; init; } = string.Empty;

    public string Model { get; init; } = "gpt-4o-mini";

    public string SystemPrompt { get; init; } = "你是一个输入补全助手。请根据下面的文本进行自然续写。只输出补全内容，不要重复原文。";

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(8);

    public double Temperature { get; init; } = 0.2;

    public int MaxTokens { get; init; } = 64;
}