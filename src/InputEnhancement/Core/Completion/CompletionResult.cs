namespace InputEnhancement.Core.Completion;

public sealed class CompletionResult
{
    public string GhostText { get; init; } = string.Empty;

    public string CommitText { get; init; } = string.Empty;

    public string Source { get; init; } = "llm";
}