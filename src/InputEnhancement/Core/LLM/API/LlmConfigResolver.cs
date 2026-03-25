using InputEnhancement.Core.Config;
using InputEnhancement.Core.LLM.Credentials;
using InputEnhancement.Core.LLM.Providers;

namespace InputEnhancement.Core.LLM;

/// <summary>
/// 解析 LLM 配置：
/// - Provider 默认项来自 ProviderCatalog
/// - Key 优先来自 CredentialStore
/// - 若未选 CredentialId，则 fallback 到 legacy ApiKey / ApiKeyEnvVar
/// </summary>
public sealed class LlmConfigResolver
{
    private readonly LlmProviderCatalogService _catalog;
    private readonly LlmCredentialStoreService _credentialStore;
    private readonly Func<string, string?> _getEnv;

    public LlmConfigResolver(
        LlmProviderCatalogService catalog,
        LlmCredentialStoreService credentialStore,
        Func<string, string?>? getEnv = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
        _getEnv = getEnv ?? Environment.GetEnvironmentVariable;
    }

    public LlmOptions ResolveCompletion(LlmSettings s)
    {
        if (s == null) throw new ArgumentNullException(nameof(s));

        var providerId = string.IsNullOrWhiteSpace(s.ProviderType)
            ? "OpenAICompatible"
            : s.ProviderType.Trim();

        var def = _catalog.TryGet(providerId) ?? _catalog.TryGet("OpenAICompatible");

        var baseUrlRaw = !string.IsNullOrWhiteSpace(s.BaseUrl)
            ? s.BaseUrl!.Trim()
            : (def?.BaseUrlDefault ?? "https://api.openai.com");

        var baseUrl = LlmUrlUtil.NormalizeBaseUrl(baseUrlRaw, stripTrailingV1: true);

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
            throw new LlmConfigException($"Invalid BaseUrl: '{baseUrlRaw}'.");

        var pathRaw = def?.ChatCompletionsPath ?? "/v1/chat/completions";
        var pathRel = LlmUrlUtil.NormalizePathToRelative(pathRaw, fallbackRelative: "v1/chat/completions");

        var model = !string.IsNullOrWhiteSpace(s.Model)
            ? s.Model.Trim()
            : (def?.DefaultModel ?? "gpt-4o-mini");

        var defaultEnvVar = !string.IsNullOrWhiteSpace(s.ApiKeyEnvVar)
            ? s.ApiKeyEnvVar.Trim()
            : (def?.DefaultApiKeyEnvVar ?? string.Empty);

        var apiKey = ResolveCompletionApiKey(s, defaultEnvVar);

        var baseAddress = LlmUrlUtil.EnsureTrailingSlash(baseUrl);

        var maxTokens = s.MaxTokens <= 0 ? 32 : s.MaxTokens;

        var temp = s.Temperature;
        if (temp < 0) temp = 0;
        if (temp > 2) temp = 2;

        var timeoutMs = s.TimeoutMs <= 0 ? 8000 : s.TimeoutMs;

        return new LlmOptions
        {
            ProviderId = providerId,
            BaseUrl = baseAddress,
            ChatCompletionsPath = pathRel,
            ApiKey = apiKey,
            Model = model,
            SystemPrompt = s.SystemPrompt ?? string.Empty,
            Temperature = temp,
            MaxTokens = maxTokens,
            Timeout = TimeSpan.FromMilliseconds(timeoutMs)
        };
    }

    public LlmOptions ResolveCorrection(LlmSettings llm, CorrectionSettings correction)
    {
        if (llm == null) throw new ArgumentNullException(nameof(llm));
        correction ??= new CorrectionSettings();

        var providerId = !string.IsNullOrWhiteSpace(correction.ProviderType)
            ? correction.ProviderType.Trim()
            : (!string.IsNullOrWhiteSpace(llm.ProviderType)
                ? llm.ProviderType.Trim()
                : "OpenAICompatible");

        var def = _catalog.TryGet(providerId) ?? _catalog.TryGet("OpenAICompatible");

        var baseUrlRaw = def?.BaseUrlDefault ?? "https://api.openai.com";
        var baseUrl = LlmUrlUtil.NormalizeBaseUrl(baseUrlRaw, stripTrailingV1: true);

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
            throw new LlmConfigException($"Invalid BaseUrl: '{baseUrlRaw}'.");

        var pathRaw = def?.ChatCompletionsPath ?? "/v1/chat/completions";
        var pathRel = LlmUrlUtil.NormalizePathToRelative(pathRaw, fallbackRelative: "v1/chat/completions");

        var model = !string.IsNullOrWhiteSpace(correction.Model)
            ? correction.Model.Trim()
            : (!string.IsNullOrWhiteSpace(llm.Model)
                ? llm.Model.Trim()
                : (def?.DefaultModel ?? "gpt-4o-mini"));

        var defaultEnvVar = !string.IsNullOrWhiteSpace(llm.ApiKeyEnvVar)
            ? llm.ApiKeyEnvVar.Trim()
            : (def?.DefaultApiKeyEnvVar ?? string.Empty);

        var apiKey = ResolveCorrectionApiKey(llm, correction, defaultEnvVar);

        var baseAddress = LlmUrlUtil.EnsureTrailingSlash(baseUrl);

        var maxTokens = correction.MaxTokens <= 0 ? 128 : correction.MaxTokens;

        var temp = correction.Temperature;
        if (temp < 0) temp = 0;
        if (temp > 2) temp = 2;

        var timeoutMs = correction.TimeoutMs <= 0 ? 12000 : correction.TimeoutMs;

        var prompt = string.IsNullOrWhiteSpace(correction.SystemPrompt)
            ? "你是一个文本纠错助手。请仅修正下面文本中的明显错别字、漏字、病句和标点问题，保持原意，不要扩写，不要解释，只输出修正后的文本。如果文本没有明显问题，原样输出。"
            : correction.SystemPrompt;

        return new LlmOptions
        {
            ProviderId = providerId,
            BaseUrl = baseAddress,
            ChatCompletionsPath = pathRel,
            ApiKey = apiKey,
            Model = model,
            SystemPrompt = prompt,
            Temperature = temp,
            MaxTokens = maxTokens,
            Timeout = TimeSpan.FromMilliseconds(timeoutMs)
        };
    }

    public LlmOptions ResolveTranslation(LlmSettings llm, TranslationSettings translation)
    {
        if (llm == null) throw new ArgumentNullException(nameof(llm));
        translation ??= new TranslationSettings();

        var providerId = !string.IsNullOrWhiteSpace(translation.ProviderType)
            ? translation.ProviderType.Trim()
            : (!string.IsNullOrWhiteSpace(llm.ProviderType)
                ? llm.ProviderType.Trim()
                : "OpenAICompatible");

        var def = _catalog.TryGet(providerId) ?? _catalog.TryGet("OpenAICompatible");

        var baseUrlRaw = def?.BaseUrlDefault ?? "https://api.openai.com";
        var baseUrl = LlmUrlUtil.NormalizeBaseUrl(baseUrlRaw, stripTrailingV1: true);

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
            throw new LlmConfigException($"Invalid BaseUrl: '{baseUrlRaw}'.");

        var pathRaw = def?.ChatCompletionsPath ?? "/v1/chat/completions";
        var pathRel = LlmUrlUtil.NormalizePathToRelative(pathRaw, fallbackRelative: "v1/chat/completions");

        var model = !string.IsNullOrWhiteSpace(translation.Model)
            ? translation.Model.Trim()
            : (!string.IsNullOrWhiteSpace(llm.Model)
                ? llm.Model.Trim()
                : (def?.DefaultModel ?? "gpt-4o-mini"));

        var defaultEnvVar = !string.IsNullOrWhiteSpace(llm.ApiKeyEnvVar)
            ? llm.ApiKeyEnvVar.Trim()
            : (def?.DefaultApiKeyEnvVar ?? string.Empty);

        var apiKey = ResolveTranslationApiKey(llm, translation, defaultEnvVar);

        var baseAddress = LlmUrlUtil.EnsureTrailingSlash(baseUrl);

        var maxTokens = translation.MaxTokens <= 0 ? 1024 : translation.MaxTokens;

        var temp = translation.Temperature;
        if (temp < 0) temp = 0;
        if (temp > 2) temp = 2;

        var timeoutMs = translation.TimeoutMs <= 0 ? 15000 : translation.TimeoutMs;

        return new LlmOptions
        {
            ProviderId = providerId,
            BaseUrl = baseAddress,
            ChatCompletionsPath = pathRel,
            ApiKey = apiKey,
            Model = model,
            SystemPrompt = BuildTranslationPrompt(translation),
            Temperature = temp,
            MaxTokens = maxTokens,
            Timeout = TimeSpan.FromMilliseconds(timeoutMs)
        };
    }

    private string ResolveCompletionApiKey(LlmSettings s, string defaultEnvVar)
    {
        string? credentialResolveError = null;

        // 1) 优先从独立 Credential Store 获取
        if (!string.IsNullOrWhiteSpace(s.CredentialId))
        {
            try
            {
                return _credentialStore.ResolveSecretOrThrow(s.CredentialId.Trim());
            }
            catch (Exception ex)
            {
                credentialResolveError = ex.Message;
                System.Diagnostics.Debug.WriteLine(
                    $"[LLM] Failed to resolve credential '{s.CredentialId}': {ex.Message}");
            }
        }

        // 2) legacy fallback：先明文字段
        if (!string.IsNullOrWhiteSpace(s.ApiKey))
            return s.ApiKey.Trim();

        // 3) legacy fallback：环境变量
        if (!string.IsNullOrWhiteSpace(defaultEnvVar))
        {
            var env = _getEnv(defaultEnvVar);
            if (!string.IsNullOrWhiteSpace(env))
                return env.Trim();
        }

        // 4) 所有来源都失败，再抛
        if (!string.IsNullOrWhiteSpace(s.CredentialId) && !string.IsNullOrWhiteSpace(credentialResolveError))
        {
            if (!string.IsNullOrWhiteSpace(defaultEnvVar))
            {
                throw new LlmConfigException(
                    $"Failed to resolve credential '{s.CredentialId}', and no fallback ApiKey / env var '{defaultEnvVar}' was available. Detail: {credentialResolveError}");
            }

            throw new LlmConfigException(
                $"Failed to resolve credential '{s.CredentialId}', and no fallback ApiKey / env var was available. Detail: {credentialResolveError}");
        }

        if (!string.IsNullOrWhiteSpace(defaultEnvVar))
        {
            throw new LlmConfigException(
                $"API Key is missing. Provide a valid credential, legacy ApiKey, or set environment variable '{defaultEnvVar}'.");
        }

        throw new LlmConfigException(
            "API Key is missing. Provide a valid credential or legacy ApiKey.");
    }

    private string ResolveCorrectionApiKey(LlmSettings llm, CorrectionSettings correction, string defaultEnvVar)
    {
        string? credentialResolveError = null;

        // 优先使用纠错自己的 CredentialId
        if (!string.IsNullOrWhiteSpace(correction.CredentialId))
        {
            try
            {
                return _credentialStore.ResolveSecretOrThrow(correction.CredentialId.Trim());
            }
            catch (Exception ex)
            {
                credentialResolveError = ex.Message;
                System.Diagnostics.Debug.WriteLine(
                    $"[LLM] Failed to resolve correction credential '{correction.CredentialId}': {ex.Message}");
            }
        }

        // 回退到补全主配置的解析逻辑
        if (string.IsNullOrWhiteSpace(correction.CredentialId))
            return ResolveCompletionApiKey(llm, defaultEnvVar);

        // 若纠错自己的 credential 指向失败，再尝试补全主配置作为回退
        try
        {
            return ResolveCompletionApiKey(llm, defaultEnvVar);
        }
        catch
        {
            // ignore
        }

        if (!string.IsNullOrWhiteSpace(defaultEnvVar))
        {
            throw new LlmConfigException(
                $"Failed to resolve correction credential '{correction.CredentialId}', and no fallback completion credential / ApiKey / env var '{defaultEnvVar}' was available. Detail: {credentialResolveError}");
        }

        throw new LlmConfigException(
            $"Failed to resolve correction credential '{correction.CredentialId}', and no fallback completion credential / ApiKey was available. Detail: {credentialResolveError}");
    }

    private string ResolveTranslationApiKey(LlmSettings llm, TranslationSettings translation, string defaultEnvVar)
    {
        string? credentialResolveError = null;

        if (!string.IsNullOrWhiteSpace(translation.CredentialId))
        {
            try
            {
                return _credentialStore.ResolveSecretOrThrow(translation.CredentialId.Trim());
            }
            catch (Exception ex)
            {
                credentialResolveError = ex.Message;
                System.Diagnostics.Debug.WriteLine(
                    $"[LLM] Failed to resolve translation credential '{translation.CredentialId}': {ex.Message}");
            }
        }

        if (string.IsNullOrWhiteSpace(translation.CredentialId))
            return ResolveCompletionApiKey(llm, defaultEnvVar);

        try
        {
            return ResolveCompletionApiKey(llm, defaultEnvVar);
        }
        catch
        {
            // ignore
        }

        if (!string.IsNullOrWhiteSpace(defaultEnvVar))
        {
            throw new LlmConfigException(
                $"Failed to resolve translation credential '{translation.CredentialId}', and no fallback completion credential / ApiKey / env var '{defaultEnvVar}' was available. Detail: {credentialResolveError}");
        }

        throw new LlmConfigException(
            $"Failed to resolve translation credential '{translation.CredentialId}', and no fallback completion credential / ApiKey was available. Detail: {credentialResolveError}");
    }

    private static string BuildTranslationPrompt(TranslationSettings translation)
    {
        var basePrompt = string.IsNullOrWhiteSpace(translation.SystemPrompt)
            ? "你是一个翻译助手。请只输出翻译结果，不要解释，不要添加引号、前缀或多余说明。"
            : translation.SystemPrompt.Trim();

        var targetLanguage = string.IsNullOrWhiteSpace(translation.TargetLanguage)
            ? "English"
            : translation.TargetLanguage.Trim();

        return $"{basePrompt} 翻译为{targetLanguage}。如果选中文本和目标语言一致，则默认在中文与英文之间进行互译。";
    }
}