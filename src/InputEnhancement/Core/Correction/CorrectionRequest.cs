namespace InputEnhancement.Core.Correction;

public sealed record CorrectionRequest
{
    public string OriginalText { get; init; } = string.Empty;
}