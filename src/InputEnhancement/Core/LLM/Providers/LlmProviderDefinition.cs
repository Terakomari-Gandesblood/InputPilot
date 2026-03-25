namespace InputEnhancement.Core.LLM.Providers;

// 服务商定义
public sealed record LlmProviderDefinition
{
    public string Id { get; init; } = "OpenAICompatible";

    public string DisplayName { get; init; } = "OpenAICompatible";

    public string BaseUrlDefault { get; init; } = "https://api.openai.com";

    public string ChatCompletionsPath { get; init; } = "/v1/chat/completions";

    public string DefaultModel { get; init; } = "gpt-4o-mini";

    public string DefaultApiKeyEnvVar { get; init; } = "OPENAI_API_KEY";

    public string[] Models { get; init; } = Array.Empty<string>();
}