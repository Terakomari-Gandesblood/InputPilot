namespace InputEnhancement.Core.LLM.Credentials;

public sealed record LlmCredentialCatalogFile
{
    public int Version { get; init; } = 1;
    public List<LlmCredentialEntry> Credentials { get; init; } = new();
}