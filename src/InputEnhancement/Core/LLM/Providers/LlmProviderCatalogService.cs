using System.IO;
using System.Text.Json;

namespace InputEnhancement.Core.LLM.Providers;

// 维护系统支持的 LLM 服务提供商列表
public sealed class LlmProviderCatalogService
{
    public string ProvidersPath { get; }

    private readonly List<LlmProviderDefinition> _providers = new();

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public IReadOnlyList<LlmProviderDefinition> Providers => _providers;

    public event EventHandler? ProvidersChanged;

    public LlmProviderCatalogService(string providersPath)
    {
        ProvidersPath = providersPath ?? throw new ArgumentNullException(nameof(providersPath));

        EnsureFileExists();
        LoadMerged();
    }

    public LlmProviderDefinition? TryGet(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return _providers.FirstOrDefault(p => string.Equals(p.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public bool IsBuiltinProvider(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;

        return BuiltinDefaults().Any(x =>
            string.Equals(x.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public bool HasUserDefinition(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;

        var file = LoadUserFileOrEmpty();
        return file.Providers.Any(x =>
            string.Equals(x.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public bool HasEffectiveUserOverride(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;

        var builtin = BuiltinDefaults().FirstOrDefault(x =>
            string.Equals(x.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

        var user = LoadUserFileOrEmpty().Providers.FirstOrDefault(x =>
            string.Equals(x.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

        if (user == null) return false;
        if (builtin == null) return true; // 自定义 Provider 视为用户定义

        return !AreEquivalent(builtin, user);
    }

    public void UpsertUserProvider(LlmProviderDefinition definition)
    {
        if (definition == null) throw new ArgumentNullException(nameof(definition));

        var normalized = Normalize(definition);

        if (string.IsNullOrWhiteSpace(normalized.Id))
            throw new InvalidOperationException("Provider Id is empty.");

        if (string.IsNullOrWhiteSpace(normalized.DisplayName))
            throw new InvalidOperationException("DisplayName is empty.");

        if (string.IsNullOrWhiteSpace(normalized.BaseUrlDefault))
            throw new InvalidOperationException("BaseUrlDefault is empty.");

        if (!Uri.TryCreate(normalized.BaseUrlDefault, UriKind.Absolute, out _))
            throw new InvalidOperationException($"Invalid BaseUrlDefault: '{normalized.BaseUrlDefault}'.");

        var file = LoadUserFileOrEmpty();
        file.Providers.RemoveAll(x =>
            string.Equals(x.Id, normalized.Id, StringComparison.OrdinalIgnoreCase));

        var builtin = BuiltinDefaults().FirstOrDefault(x =>
            string.Equals(x.Id, normalized.Id, StringComparison.OrdinalIgnoreCase));

        // 如果是 builtin 且内容和内置完全一致，则不需要写 override
        if (builtin != null && AreEquivalent(builtin, normalized))
        {
            SaveUserFile(file);
            LoadMerged();
            ProvidersChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        file.Providers.Add(normalized);
        SaveUserFile(file);
        LoadMerged();
        ProvidersChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 删除用户定义项
    /// </summary>
    public bool DeleteUserDefinition(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;

        var file = LoadUserFileOrEmpty();
        int removed = file.Providers.RemoveAll(x =>
            string.Equals(x.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

        if (removed <= 0)
            return false;

        SaveUserFile(file);
        LoadMerged();
        ProvidersChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public static string GetDefaultProvidersPath()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "InputEnhancement"
        );
        return Path.Combine(dir, "providers.json");
    }

    private static List<LlmProviderDefinition> BuiltinDefaults() => new()
    {
        new LlmProviderDefinition
        {
            Id = "OpenAICompatible",
            DisplayName = "OpenAICompatible",
            BaseUrlDefault = "https://api.openai.com",
            ChatCompletionsPath = "/v1/chat/completions",
            DefaultModel = "gpt-4o-mini",
            DefaultApiKeyEnvVar = "OPENAI_API_KEY",
            Models = new[] { "gpt-4o-mini", "gpt-5.4" }
        },
        new LlmProviderDefinition
        {
            Id = "DeepSeek",
            DisplayName = "DeepSeek",
            BaseUrlDefault = "https://api.deepseek.com",
            ChatCompletionsPath = "/v1/chat/completions",
            DefaultModel = "deepseek-chat",
            DefaultApiKeyEnvVar = "DEEPSEEK_API_KEY",
            Models = new[] { "deepseek-chat", "deepseek-reasoner" }
        },
        new LlmProviderDefinition
        {
            Id = "Qwen",
            DisplayName = "Qwen (DashScope)",
            BaseUrlDefault = "https://dashscope.aliyuncs.com/compatible-mode",
            ChatCompletionsPath = "/v1/chat/completions",
            DefaultModel = "qwen-flash",
            DefaultApiKeyEnvVar = "DASHSCOPE_API_KEY",
            Models = new[] { "qwen-turbo", "qwen-plus", "qwen-max", "qwen-flash" }
        },
        new LlmProviderDefinition
        {
            Id = "Qianfan",
            DisplayName = "Baidu Qianfan",
            BaseUrlDefault = "https://qianfan.baidubce.com",
            ChatCompletionsPath = "/v2/chat/completions",
            DefaultModel = "ernie-4.5-turbo-32k",
            DefaultApiKeyEnvVar = "QIANFAN_API_KEY",
            Models = new[] { "ernie-4.5-turbo-32k", "ernie-4.5-turbo-128k", "ernie-4.5-turbo-128k-preview" }
        },
    };

    private void EnsureFileExists()
    {
        try
        {
            var dir = Path.GetDirectoryName(ProvidersPath) ?? ".";
            Directory.CreateDirectory(dir);

            if (File.Exists(ProvidersPath)) return;

            // 新版建议：仅保存用户定义 / override，默认空文件
            var file = new LlmProviderCatalogFile
            {
                Version = 1,
                Providers = new List<LlmProviderDefinition>()
            };

            File.WriteAllText(ProvidersPath, JsonSerializer.Serialize(file, _jsonOptions));
        }
        catch
        {
            // ignore
        }
    }

    private LlmProviderCatalogFile LoadUserFileOrEmpty()
    {
        try
        {
            if (!File.Exists(ProvidersPath))
            {
                return new LlmProviderCatalogFile
                {
                    Version = 1,
                    Providers = new List<LlmProviderDefinition>()
                };
            }

            var json = File.ReadAllText(ProvidersPath);
            var file = JsonSerializer.Deserialize<LlmProviderCatalogFile>(json, _jsonOptions);

            return file ?? new LlmProviderCatalogFile
            {
                Version = 1,
                Providers = new List<LlmProviderDefinition>()
            };
        }
        catch
        {
            return new LlmProviderCatalogFile
            {
                Version = 1,
                Providers = new List<LlmProviderDefinition>()
            };
        }
    }

    private void SaveUserFile(LlmProviderCatalogFile file)
    {
        var dir = Path.GetDirectoryName(ProvidersPath) ?? ".";
        Directory.CreateDirectory(dir);

        file = new LlmProviderCatalogFile
        {
            Version = 1,
            Providers = file.Providers
                .Where(x => !string.IsNullOrWhiteSpace(x.Id))
                .Select(Normalize)
                .OrderBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };

        File.WriteAllText(ProvidersPath, JsonSerializer.Serialize(file, _jsonOptions));
    }

    private void LoadMerged()
    {
        var builtin = BuiltinDefaults();
        var map = new Dictionary<string, LlmProviderDefinition>(StringComparer.OrdinalIgnoreCase);

        foreach (var b in builtin)
            map[b.Id] = Normalize(b);

        try
        {
            var file = LoadUserFileOrEmpty();
            if (file.Providers != null)
            {
                foreach (var u in file.Providers)
                {
                    if (string.IsNullOrWhiteSpace(u.Id)) continue;
                    map[u.Id.Trim()] = Normalize(u);
                }
            }
        }
        catch
        {
            // 使用 builtin
        }

        _providers.Clear();
        _providers.AddRange(map.Values.OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase));
    }

    private static LlmProviderDefinition Normalize(LlmProviderDefinition x)
    {
        return new LlmProviderDefinition
        {
            Id = (x.Id ?? string.Empty).Trim(),
            DisplayName = string.IsNullOrWhiteSpace(x.DisplayName) ? (x.Id ?? string.Empty).Trim() : x.DisplayName.Trim(),
            BaseUrlDefault = (x.BaseUrlDefault ?? string.Empty).Trim().TrimEnd('/'),
            ChatCompletionsPath = NormalizePath(x.ChatCompletionsPath),
            DefaultModel = (x.DefaultModel ?? string.Empty).Trim(),
            DefaultApiKeyEnvVar = (x.DefaultApiKeyEnvVar ?? string.Empty).Trim(),
            Models = NormalizeModels(x.Models)
        };
    }

    private static string NormalizePath(string? path)
    {
        var p = (path ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(p))
            return "/v1/chat/completions";

        if (!p.StartsWith("/"))
            p = "/" + p;

        return p;
    }

    private static string[] NormalizeModels(string[]? models)
    {
        if (models == null || models.Length == 0)
            return Array.Empty<string>();

        return models
            .Select(x => (x ?? string.Empty).Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool AreEquivalent(LlmProviderDefinition a, LlmProviderDefinition b)
    {
        var na = Normalize(a);
        var nb = Normalize(b);

        if (!string.Equals(na.Id, nb.Id, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(na.DisplayName, nb.DisplayName, StringComparison.Ordinal)) return false;
        if (!string.Equals(na.BaseUrlDefault, nb.BaseUrlDefault, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(na.ChatCompletionsPath, nb.ChatCompletionsPath, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(na.DefaultModel, nb.DefaultModel, StringComparison.Ordinal)) return false;
        if (!string.Equals(na.DefaultApiKeyEnvVar, nb.DefaultApiKeyEnvVar, StringComparison.OrdinalIgnoreCase)) return false;

        if (na.Models.Length != nb.Models.Length) return false;
        for (int i = 0; i < na.Models.Length; i++)
        {
            if (!string.Equals(na.Models[i], nb.Models[i], StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }
}