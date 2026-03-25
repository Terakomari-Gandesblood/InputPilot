using InputEnhancement.Core.Probe;

namespace InputEnhancement.Core.Completion;

public sealed class CompletionService
{
    private readonly ICompletionProvider _provider;

    public CompletionService(ICompletionProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public Task<CompletionResult?> CompleteAsync(ProbeResult probe, CancellationToken ct)
    {
        return _provider.CompleteAsync(probe, ct);
    }
}