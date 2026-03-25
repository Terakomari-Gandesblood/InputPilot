using InputEnhancement.Core.LLM;

namespace InputEnhancement.Core.Translation;

public sealed class TranslationService
{
    private readonly ILlmClient _llm;
    private readonly ILlmResponseParser _parser;

    public TranslationService(ILlmClient llm, ILlmResponseParser parser)
    {
        _llm = llm ?? throw new ArgumentNullException(nameof(llm));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    public async Task<TranslationResult> TranslateAsync(
        string input,
        string targetLanguage,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new ArgumentException("Translation input is empty.", nameof(input));

        var raw = await _llm.ChatAsync(input, ct).ConfigureAwait(false);
        var translated = _parser.ExtractText(raw);

        if (string.IsNullOrWhiteSpace(translated))
            throw new InvalidOperationException("Translation response parse failed.");

        return new TranslationResult
        {
            OriginalText = input,
            TranslatedText = translated.Trim(),
            TargetLanguage = targetLanguage ?? string.Empty
        };
    }
}