namespace InputEnhancement.Core.Correction;

public sealed record TextEdit
{
    /// <summary> 基于“原文本元素序号”的起始位置 </summary>
    public int Start { get; init; }

    /// <summary> 原文中被替换的文本元素数量 </summary>
    public int Length { get; init; }

    public string OriginalText { get; init; } = string.Empty;

    public string ReplacementText { get; init; } = string.Empty;
}