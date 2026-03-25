using InputEnhancement.Core.LLM;
using InputEnhancement.Core.Probe;

namespace InputEnhancement.Core.Completion;

/// <summary>
/// LLM-based completion provider
/// </summary>
public sealed class LlmCompletionProvider : ICompletionProvider
{
    private readonly ILlmClient _llm;
    private readonly ILlmResponseParser _parser;

    /// <summary>
    /// 从 ProbeResult 中取哪段文本作为 userText：
    /// </summary>
    public Func<ProbeResult, string?> UserTextSelector { get; init; } =
        probe => probe.PreCaretText ?? probe.FullTextTail;

    public LlmCompletionProvider(ILlmClient llm, ILlmResponseParser parser)
    {
        _llm = llm ?? throw new ArgumentNullException(nameof(llm));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    public async Task<CompletionResult?> CompleteAsync(ProbeResult probe, CancellationToken ct)
    {
        if (probe == null) throw new ArgumentNullException(nameof(probe));

        // 沿用 probe 的判断
        if (!probe.ShouldAttend)
            return null;

        var userText = UserTextSelector(probe);
        if (string.IsNullOrWhiteSpace(userText))
            return null;

        // 调用 LLM
        var raw = await _llm.ChatAsync(userText, ct).ConfigureAwait(false);

        // 解析 raw JSON -> completion text
        var completion = _parser.ExtractText(raw);

        if (string.IsNullOrWhiteSpace(completion))
            return null;

        return new CompletionResult
        {
            GhostText = completion,
            CommitText = completion,
            Source = "llm"
        };
    }
}