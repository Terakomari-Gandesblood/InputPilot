using InputEnhancement.Core.LLM;

namespace InputEnhancement.Core.Correction;

public sealed class CorrectionService
{
    private readonly ILlmClient _llm;
    private readonly ILlmResponseParser _parser;

    public CorrectionService(ILlmClient llm, ILlmResponseParser parser)
    {
        _llm = llm ?? throw new ArgumentNullException(nameof(llm));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    public async Task<CorrectionResult> CorrectAsync(string input, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new ArgumentException("Correction input is empty.", nameof(input));

        var raw = await _llm.ChatAsync(input, ct).ConfigureAwait(false);

        var corrected = _parser.ExtractText(raw);
        if (string.IsNullOrWhiteSpace(corrected))
            throw new InvalidOperationException("Correction response parse failed.");

        // 不Trim，避免把用户选区首尾的空白/换行误当成额外编辑
        var edits = CorrectionDiffBuilder.Build(input, corrected);
        bool hasChanges = edits.Count > 0;

        return new CorrectionResult
        {
            OriginalText = input,
            CorrectedText = corrected,
            HasChanges = hasChanges,
            Edits = edits
        };
    }

    private static string NormalizeForCompare(string s)
    {
        return (s ?? string.Empty)
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Trim();
    }
}