namespace InputEnhancement.Core.Correction;

public sealed record CorrectionResult
{
    public string OriginalText { get; init; } = string.Empty;

    public string CorrectedText { get; init; } = string.Empty;

    public bool HasChanges { get; init; }

    public IReadOnlyList<TextEdit> Edits { get; init; } = Array.Empty<TextEdit>();

    public int ChangeCount => Edits.Count;
}