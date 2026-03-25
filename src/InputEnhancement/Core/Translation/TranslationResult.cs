namespace InputEnhancement.Core.Translation;

public sealed record TranslationRequest
{
    public string OriginalText { get; init; } = string.Empty;
}

public sealed record TranslationResult
{
    public string OriginalText { get; init; } = string.Empty;
    public string TranslatedText { get; init; } = string.Empty;
    public string TargetLanguage { get; init; } = string.Empty;
}