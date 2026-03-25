namespace InputEnhancement.Core.LLM.Providers;

// 大模型服务商配置
public sealed record LlmProviderCatalogFile
{
    public int Version { get; init; } = 1;
    public List<LlmProviderDefinition> Providers { get; init; } = new();
}