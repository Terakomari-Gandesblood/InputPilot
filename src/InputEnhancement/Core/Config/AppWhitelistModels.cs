namespace InputEnhancement.Core.Config;

public sealed record AppCatalogEntry
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    /// <summary> 给 UI 展示的名称</summary>
    public string Name { get; init; } = "New App";

    /// <summary> 进程名 </summary>
    public string ProcessName { get; init; } = string.Empty;

    /// <summary> 可执行文件完整路径</summary>
    public string? ProcessPath { get; init; }

    public bool Enabled { get; init; } = true;
}

public sealed record FeatureAppWhitelistSettings
{
    public bool Enabled { get; init; } = false;

    /// <summary>
    /// 选中的 AppCatalogEntry.Id 列表。
    /// </summary>
    public string[] AppIds { get; init; } = Array.Empty<string>();
}