using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace InputEnhancement.Core.LLM.Credentials;

/// <summary>
/// 维护本地凭据库：
/// - ApiKey 以 DPAPI 加密后落盘
/// - EnvVar 只保存变量名
/// - 提供脱敏展示、校验与 CRUD
/// </summary>
public sealed class LlmCredentialStoreService
{
    private static readonly Regex EnvVarNameRegex =
        new("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

    private readonly ISecretProtector _protector;
    private readonly Func<string, string?> _getEnv;
    private readonly List<LlmCredentialEntry> _credentials = new();
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string StorePath { get; }

    public IReadOnlyList<LlmCredentialEntry> Credentials => _credentials;

    public event EventHandler? CredentialsChanged;

    public LlmCredentialStoreService(
        string storePath,
        ISecretProtector protector,
        Func<string, string?>? getEnv = null)
    {
        StorePath = storePath ?? throw new ArgumentNullException(nameof(storePath));
        _protector = protector ?? throw new ArgumentNullException(nameof(protector));
        _getEnv = getEnv ?? Environment.GetEnvironmentVariable;

        EnsureFileExists();
        Reload();
    }

    public static string GetDefaultStorePath()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "InputEnhancement");

        return Path.Combine(dir, "credentials.json");
    }

    public void Reload()
    {
        _credentials.Clear();

        try
        {
            if (!File.Exists(StorePath))
            {
                CredentialsChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            var json = File.ReadAllText(StorePath);
            var file = JsonSerializer.Deserialize<LlmCredentialCatalogFile>(json, _jsonOptions);

            if (file?.Credentials != null)
            {
                _credentials.AddRange(
                    file.Credentials
                        .Where(x => !string.IsNullOrWhiteSpace(x.Id))
                        .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase));
            }
        }
        catch
        {
            // 失败时保留空列表
        }
        finally
        {
            CredentialsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public LlmCredentialEntry? TryGet(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        return _credentials.FirstOrDefault(x =>
            string.Equals(x.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public bool IsValidEnvVarName(string? envVarName)
    {
        if (string.IsNullOrWhiteSpace(envVarName))
            return false;

        return EnvVarNameRegex.IsMatch(envVarName.Trim());
    }

    public bool IsEnvVarAvailable(string? envVarName)
    {
        if (!IsValidEnvVarName(envVarName))
            return false;

        var value = _getEnv(envVarName!.Trim());
        return !string.IsNullOrWhiteSpace(value);
    }

    public bool IsCredentialCurrentlyAvailable(LlmCredentialEntry entry)
    {
        if (entry == null) return false;
        if (!entry.Enabled) return false;

        return entry.SourceKind switch
        {
            LlmCredentialSourceKind.ApiKey => !string.IsNullOrWhiteSpace(entry.EncryptedSecret),
            LlmCredentialSourceKind.EnvironmentVariable => IsEnvVarAvailable(entry.EnvVarName),
            _ => false
        };
    }

    /// <summary>
    /// 根据 Provider 自动挑选一个最合适的 Credential。
    /// 优先级：
    /// 1. 当前 Provider 专属且当前可用
    /// 2. 当前 Provider 专属
    /// 3. 通用且当前可用
    /// 4. 通用
    /// 5. 没有则 null
    /// </summary>
    public string? FindBestCredentialIdForProvider(string? providerId)
    {
        providerId = NormalizeOptional(providerId);

        var providerBoundAvailable = _credentials
            .Where(x =>
                x.Enabled &&
                !string.IsNullOrWhiteSpace(x.ProviderId) &&
                string.Equals(x.ProviderId, providerId, StringComparison.OrdinalIgnoreCase) &&
                IsCredentialCurrentlyAvailable(x))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        if (providerBoundAvailable != null)
            return providerBoundAvailable.Id;

        var providerBoundAny = _credentials
            .Where(x =>
                x.Enabled &&
                !string.IsNullOrWhiteSpace(x.ProviderId) &&
                string.Equals(x.ProviderId, providerId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        if (providerBoundAny != null)
            return providerBoundAny.Id;

        var genericAvailable = _credentials
            .Where(x =>
                x.Enabled &&
                string.IsNullOrWhiteSpace(x.ProviderId) &&
                IsCredentialCurrentlyAvailable(x))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        if (genericAvailable != null)
            return genericAvailable.Id;

        var genericAny = _credentials
            .Where(x =>
                x.Enabled &&
                string.IsNullOrWhiteSpace(x.ProviderId))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        return genericAny?.Id;
    }

    public string ResolveSecretOrThrow(string credentialId)
    {
        var entry = TryGet(credentialId)
            ?? throw new InvalidOperationException($"Credential '{credentialId}' not found.");

        return ResolveSecretOrThrow(entry);
    }

    public string ResolveSecretOrThrow(LlmCredentialEntry entry)
    {
        if (entry == null) throw new ArgumentNullException(nameof(entry));
        if (!entry.Enabled) throw new InvalidOperationException($"Credential '{entry.Name}' is disabled.");

        switch (entry.SourceKind)
        {
            case LlmCredentialSourceKind.ApiKey:
                {
                    if (string.IsNullOrWhiteSpace(entry.EncryptedSecret))
                        throw new InvalidOperationException($"Credential '{entry.Name}' has no encrypted secret.");

                    var plain = _protector.Unprotect(entry.EncryptedSecret);
                    if (string.IsNullOrWhiteSpace(plain))
                        throw new InvalidOperationException($"Credential '{entry.Name}' decrypted to empty.");

                    return plain.Trim();
                }

            case LlmCredentialSourceKind.EnvironmentVariable:
                {
                    if (string.IsNullOrWhiteSpace(entry.EnvVarName))
                        throw new InvalidOperationException($"Credential '{entry.Name}' has no env var name.");

                    var value = _getEnv(entry.EnvVarName.Trim());
                    if (string.IsNullOrWhiteSpace(value))
                        throw new InvalidOperationException(
                            $"Environment variable '{entry.EnvVarName}' is missing for credential '{entry.Name}'.");

                    return value.Trim();
                }

            default:
                throw new InvalidOperationException($"Unsupported credential source kind: {entry.SourceKind}.");
        }
    }

    public string UpsertApiKey(
        string? id,
        string name,
        string? providerId,
        string? apiKey,
        bool keepExistingSecretWhenEmpty = true,
        bool enabled = true)
    {
        name = NormalizeRequiredName(name);
        providerId = NormalizeOptional(providerId);

        var existing = TryGet(id);
        string encryptedSecret;
        string maskedDisplay;

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            if (existing != null && keepExistingSecretWhenEmpty && !string.IsNullOrWhiteSpace(existing.EncryptedSecret))
            {
                encryptedSecret = existing.EncryptedSecret!;

                maskedDisplay = !string.IsNullOrWhiteSpace(existing.MaskedDisplay)
                    ? existing.MaskedDisplay
                    : "****";
            }
            else
            {
                throw new InvalidOperationException("ApiKey is empty.");
            }
        }
        else
        {
            var trimmedKey = apiKey.Trim();
            encryptedSecret = _protector.Protect(trimmedKey);
            maskedDisplay = BuildApiKeyMaskedDisplay(trimmedKey);
        }

        var now = DateTimeOffset.UtcNow;
        var entry = new LlmCredentialEntry
        {
            Id = existing?.Id ?? Guid.NewGuid().ToString("N"),
            Name = name,
            ProviderId = providerId,
            SourceKind = LlmCredentialSourceKind.ApiKey,
            EncryptedSecret = encryptedSecret,
            EnvVarName = null,
            MaskedDisplay = maskedDisplay,
            Enabled = enabled,
            CreatedAtUtc = existing?.CreatedAtUtc ?? now,
            UpdatedAtUtc = now
        };

        UpsertInternal(entry);
        return entry.Id;
    }

    public string UpsertEnvironmentVariable(
    string? id,
    string name,
    string? providerId,
    string envVarName,
    bool enabled = true)
    {
        name = NormalizeRequiredName(name);
        providerId = NormalizeOptional(providerId);
        envVarName = (envVarName ?? string.Empty).Trim();

        if (!IsValidEnvVarName(envVarName))
            throw new InvalidOperationException("Invalid environment variable name.");

        var existing = TryGet(id);
        var now = DateTimeOffset.UtcNow;

        var entry = new LlmCredentialEntry
        {
            Id = existing?.Id ?? Guid.NewGuid().ToString("N"),
            Name = name,
            ProviderId = providerId,
            SourceKind = LlmCredentialSourceKind.EnvironmentVariable,
            EncryptedSecret = null,
            EnvVarName = envVarName,
            MaskedDisplay = $"Env: {envVarName}",
            Enabled = enabled,
            CreatedAtUtc = existing?.CreatedAtUtc ?? now,
            UpdatedAtUtc = now
        };

        UpsertInternal(entry);
        return entry.Id;
    }

    public bool Delete(string id)
    {
        var entry = TryGet(id);
        if (entry == null) return false;

        _credentials.Remove(entry);
        Save();
        CredentialsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void UpsertInternal(LlmCredentialEntry entry)
    {
        var existing = TryGet(entry.Id);
        if (existing != null)
            _credentials.Remove(existing);

        _credentials.Add(entry);
        _credentials.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));

        Save();
        CredentialsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void EnsureFileExists()
    {
        try
        {
            var dir = Path.GetDirectoryName(StorePath) ?? ".";
            Directory.CreateDirectory(dir);

            if (File.Exists(StorePath)) return;

            var file = new LlmCredentialCatalogFile
            {
                Version = 1,
                Credentials = new List<LlmCredentialEntry>()
            };

            File.WriteAllText(StorePath, JsonSerializer.Serialize(file, _jsonOptions));
        }
        catch
        {
            // ignore
        }
    }

    private void Save()
    {
        var dir = Path.GetDirectoryName(StorePath) ?? ".";
        Directory.CreateDirectory(dir);

        var file = new LlmCredentialCatalogFile
        {
            Version = 1,
            Credentials = _credentials.ToList()
        };

        File.WriteAllText(StorePath, JsonSerializer.Serialize(file, _jsonOptions));
    }

    private static string NormalizeRequiredName(string name)
    {
        name = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Credential name is empty.");

        return name;
    }

    private static string? NormalizeOptional(string? value)
    {
        value = (value ?? string.Empty).Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string BuildApiKeyMaskedDisplay(string? apiKey)
    {
        var s = (apiKey ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(s))
            return "****";

        if (s.Length <= 4)
            return "****";

        var suffix = s[^4..];
        return $"****{suffix}";
    }
}