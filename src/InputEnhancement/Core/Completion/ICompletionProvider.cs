using InputEnhancement.Core.Probe;

namespace InputEnhancement.Core.Completion;

public interface ICompletionProvider
{
    Task<CompletionResult?> CompleteAsync(ProbeResult probe, CancellationToken ct);
}