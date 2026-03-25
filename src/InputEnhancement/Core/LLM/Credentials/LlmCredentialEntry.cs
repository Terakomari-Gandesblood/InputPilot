namespace InputEnhancement.Core.LLM.Credentials;

/// <summary>
/// 单条凭据记录；真正的敏感值仅在 ApiKey 模式下加密保存。
/// </summary>
public sealed record LlmCredentialEntry
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    /// <summary> 用户自定义名称 </summary>
    public string Name { get; init; } = "New Credential";

    /// <summary>
    /// 可选 Provider 绑定
    /// </summary>
    public string? ProviderId { get; init; }

    public LlmCredentialSourceKind SourceKind { get; init; } = LlmCredentialSourceKind.ApiKey;

    /// <summary>
    /// ApiKey 模式下保存的密文
    /// </summary>
    public string? EncryptedSecret { get; init; }

    /// <summary>
    /// EnvironmentVariable 模式下保存的变量名
    /// </summary>
    public string? EnvVarName { get; init; }

    /// <summary>
    /// UI 脱敏显示
    /// </summary>
    public string MaskedDisplay { get; init; } = string.Empty;

    public bool Enabled { get; init; } = true;

    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}