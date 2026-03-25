using InputEnhancement.Core.Config;
using InputEnhancement.Core.LLM;      
using InputEnhancement.Core.LLM.Credentials;
using InputEnhancement.Core.LLM.Providers;
using InputEnhancement.Platform.Win32;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace InputEnhancement.UI.Settings;

public sealed class SettingsViewModel : INotifyPropertyChanged, INotifyDataErrorInfo
{
    private AppSettings _draft;
    private readonly SettingsService _settings;
    private readonly LlmProviderCatalogService _providerCatalog;
    private readonly LlmCredentialStoreService _credentialStore;
    private readonly Dictionary<string, List<string>> _errors = new();
    private IReadOnlyList<CredentialOptionItem> _credentialOptions = Array.Empty<CredentialOptionItem>();
    private readonly StartupLaunchService _startupLaunchService = new();

    public IReadOnlyList<CredentialOptionItem> CredentialOptions => _credentialOptions;

    public bool FloatingPanelLivePreviewEnabled { get; set; } = true;

    private IReadOnlyList<string> _modelOptions = Array.Empty<string>();
    public IReadOnlyList<string> ModelOptions => _modelOptions;

    private IReadOnlyList<CredentialOptionItem> _translationCredentialOptions = Array.Empty<CredentialOptionItem>();
    public IReadOnlyList<CredentialOptionItem> TranslationCredentialOptions => _translationCredentialOptions;

    private IReadOnlyList<string> _translationModelOptions = Array.Empty<string>();
    public IReadOnlyList<string> TranslationModelOptions => _translationModelOptions;

    public IReadOnlyList<string> TranslationTriggerKeyOptions { get; } = new[] { "F4", "F7", "F8", "F9", "F10" };
    public IReadOnlyList<string> TranslationTargetLanguageOptions { get; } =
        new[] { "English", "中文", "日本語", "한국어", "Français", "Deutsch" };

    public SettingsViewModel(
        SettingsService settings, 
        LlmProviderCatalogService providerCatalog, 
        LlmCredentialStoreService credentialStore)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _providerCatalog = providerCatalog ?? throw new ArgumentNullException(nameof(providerCatalog));
        _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));

        _draft = _settings.Current;

        var actualStartupEnabled = _startupLaunchService.IsEnabled();
        if (_draft.General.StartWithWindows != actualStartupEnabled)
        {
            _draft = _draft with
            {
                General = _draft.General with
                {
                    StartWithWindows = actualStartupEnabled
                }
            };
        }

        SaveCommand = new RelayCommand(_ => Save(), _ => !HasErrors);
        ReloadCommand = new RelayCommand(_ => Reload());

        RefreshProviderOptions();

        RefreshModelOptions();
        RefreshCredentialOptions(autoSelectForCurrentProvider: false);

        RefreshCorrectionModelOptions();
        RefreshCorrectionCredentialOptions(autoSelectForCurrentProvider: false);

        RefreshTranslationModelOptions();
        RefreshTranslationCredentialOptions(autoSelectForCurrentProvider: false);


        _credentialStore.CredentialsChanged += OnCredentialsChanged;
        _providerCatalog.ProvidersChanged += OnProvidersChanged;

        Message = "Loaded.";
    }
    private void OnCredentialsChanged(object? sender, EventArgs e)
    {
        RefreshCredentialOptions(autoSelectForCurrentProvider: false);
        RefreshCorrectionCredentialOptions(autoSelectForCurrentProvider: false);
    }

    private void OnProvidersChanged(object? sender, EventArgs e)
    {
        RefreshProviderCatalogUi(autoSelectForCurrentProvider: false);
    }

    // 绑定用：Settings path
    public string SettingsPath => _settings.SettingsPath;

    public string Message { get; private set; } = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void RaiseAll() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    // ===== Validation (INotifyDataErrorInfo) =====

    public bool HasErrors => _errors.Count > 0;

    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    public IEnumerable GetErrors(string? propertyName)
    {
        if (string.IsNullOrEmpty(propertyName)) return Array.Empty<string>();
        return _errors.TryGetValue(propertyName, out var list) ? list : Array.Empty<string>();
    }

    private void SetError(string propertyName, string? error)
    {
        if (string.IsNullOrEmpty(propertyName)) return;

        if (string.IsNullOrEmpty(error))
        {
            if (_errors.Remove(propertyName))
            {
                ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propertyName));
                Raise(nameof(HasErrors));
                RaiseCanExec();
            }
            return;
        }

        _errors[propertyName] = new List<string> { error };
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propertyName));
        Raise(nameof(HasErrors));
        RaiseCanExec();
    }

    private void RaiseCanExec() => (SaveCommand as RelayCommand)?.RaiseCanExecuteChanged();

    // ===== UI options =====

    public IReadOnlyList<string> AcceptKeyOptions { get; } = new[] { "Tab", "F2", "Enter" };
    public IReadOnlyList<string> CancelKeyOptions { get; } = new[] { "Esc", "F1" };
    public IReadOnlyList<string> FloatingPanelModeOptions { get; } = new[] { "Fixed", "FollowCaret" };
    public IReadOnlyList<string> CorrectionTriggerKeyOptions { get; } = new[] { "F2", "F6", "F8", "F10" };
    public IReadOnlyList<string> CorrectionCycleKeyOptions { get; } = new[] { "`", "F6" };

    private IReadOnlyList<string> _providerTypeOptions = Array.Empty<string>();
    public IReadOnlyList<string> ProviderTypeOptions => _providerTypeOptions;

    private IReadOnlyList<CredentialOptionItem> _correctionCredentialOptions = Array.Empty<CredentialOptionItem>();
    public IReadOnlyList<CredentialOptionItem> CorrectionCredentialOptions => _correctionCredentialOptions;

    private IReadOnlyList<string> _correctionModelOptions = Array.Empty<string>();
    public IReadOnlyList<string> CorrectionModelOptions => _correctionModelOptions;

    public IReadOnlyList<string> InsertModeOptions { get; } = InsertModeNames.All;

    public IReadOnlyList<string> ClipboardRestoreModeOptions { get; } = ClipboardRestoreModeNames.All;

    // ===== General =====

    public bool Enabled
    {
        get => _draft.General.Enabled;
        set => ApplyEnabled(value, saveToDisk: true);
    }

    private void ApplyEnabled(bool enabled, bool saveToDisk)
    {
        _draft = _draft with { General = _draft.General with { Enabled = enabled } };
        Raise(nameof(Enabled));

        // 点击即生效
        _settings.Update(_draft, save: saveToDisk);

        Message = enabled ? "Enabled." : "Disabled.";
        Raise(nameof(Message));
    }

    public bool StartWithWindows
    {
        get => _draft.General.StartWithWindows;
        set => ApplyStartWithWindows(value, saveToDisk: true);
    }

    private void ApplyStartWithWindows(bool enabled, bool saveToDisk)
    {
        _startupLaunchService.SetEnabled(enabled);

        _draft = _draft with
        {
            General = _draft.General with
            {
                StartWithWindows = enabled
            }
        };

        Raise(nameof(StartWithWindows));

        _settings.Update(_draft, save: saveToDisk);

        Message = enabled ? "Start with Windows enabled." : "Start with Windows disabled.";
        Raise(nameof(Message));
    }

    public IReadOnlyList<string> LanguageOptions { get; } = new[] { "zh-CN", "en-US" };

    public string Language
    {
        get => _draft.General.Language;
        set => ApplyLanguage(value, saveToDisk: true);
    }

    private void ApplyLanguage(string language, bool saveToDisk)
    {
        var normalized = string.Equals(language, "en-US", StringComparison.OrdinalIgnoreCase)
            ? "en-US"
            : "zh-CN";

        _draft = _draft with
        {
            General = _draft.General with
            {
                Language = normalized
            }
        };

        Raise(nameof(Language));

        _settings.Update(_draft, save: saveToDisk);

        Message = normalized == "en-US" ? "Language changed." : "语言已切换。";
        Raise(nameof(Message));
    }

    // ===== Completion =====

    public string IdleThresholdMsText
    {
        get => _draft.Completion.IdleThresholdMs.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(IdleThresholdMsText),
            raw: value,
            min: 0,
            max: 60_000,
            apply: v => _draft = _draft with { Completion = _draft.Completion with { IdleThresholdMs = v } }
        );
    }

    public bool CompletionEnabled
    {
        get => _draft.Completion.Enabled;
        set => ApplyCompletionEnabled(value, saveToDisk: true);
    }

    private void ApplyCompletionEnabled(bool enabled, bool saveToDisk)
    {
        _draft = _draft with
        {
            Completion = _draft.Completion with
            {
                Enabled = enabled
            }
        };

        Raise(nameof(CompletionEnabled));

        _settings.Update(_draft, save: saveToDisk);

        Message = enabled ? "Completion enabled." : "Completion disabled.";
        Raise(nameof(Message));
    }

    public bool TranslationEnabled
    {
        get => _draft.Translation.Enabled;
        set
        {
            _draft = _draft with { Translation = _draft.Translation with { Enabled = value } };
            Raise();
        }
    }

    public string TranslationTriggerKey
    {
        get => _draft.Translation.TriggerKey;
        set
        {
            _draft = _draft with { Translation = _draft.Translation with { TriggerKey = value } };
            Raise();
        }
    }

    public bool TranslationSuppressTriggerKey
    {
        get => _draft.Translation.SuppressTriggerKey;
        set
        {
            _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    SuppressTriggerKey = value
                }
            };
            Raise();
        }
    }

    public string TranslationTargetLanguage
    {
        get => _draft.Translation.TargetLanguage;
        set
        {
            _draft = _draft with { Translation = _draft.Translation with { TargetLanguage = value } };
            Raise();
        }
    }

    public string TranslationProviderType
    {
        get => !string.IsNullOrWhiteSpace(_draft.Translation.ProviderType)
            ? _draft.Translation.ProviderType!
            : (_draft.Llm.ProviderType ?? string.Empty);
        set
        {
            var newId = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            var oldEffectiveId = !string.IsNullOrWhiteSpace(_draft.Translation.ProviderType)
                ? _draft.Translation.ProviderType!
                : (_draft.Llm.ProviderType ?? string.Empty);

            var newEffectiveId = newId ?? (_draft.Llm.ProviderType ?? string.Empty);

            if (string.Equals(oldEffectiveId, newEffectiveId, StringComparison.OrdinalIgnoreCase))
                return;

            _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    ProviderType = newId
                }
            };

            ApplyTranslationProviderDefaults(oldEffectiveId, newEffectiveId);
            RefreshTranslationModelOptions();
            RefreshTranslationCredentialOptions(autoSelectForCurrentProvider: true);

            Raise();
            Raise(nameof(TranslationModel));
            Raise(nameof(TranslationModelOptions));
            Raise(nameof(TranslationCredentialOptions));
            Raise(nameof(SelectedTranslationCredentialId));
        }
    }

    public string? SelectedTranslationCredentialId
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_draft.Translation.CredentialId))
                return _draft.Translation.CredentialId;

            return string.IsNullOrWhiteSpace(_draft.Llm.CredentialId)
                ? string.Empty
                : _draft.Llm.CredentialId;
        }
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    CredentialId = normalized
                }
            };

            Raise();
        }
    }

    public string? TranslationModel
    {
        get => !string.IsNullOrWhiteSpace(_draft.Translation.Model)
            ? _draft.Translation.Model
            : _draft.Llm.Model;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    Model = normalized
                }
            };

            Raise();
        }
    }

    public string TranslationTemperatureText
    {
        get => _draft.Translation.Temperature.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(TranslationTemperatureText),
            raw: value,
            min: 0.0,
            max: 2.0,
            apply: v => _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    Temperature = v
                }
            });
    }

    public string TranslationMaxTokensText
    {
        get => _draft.Translation.MaxTokens.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(TranslationMaxTokensText),
            raw: value,
            min: 1,
            max: 32768,
            apply: v => _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    MaxTokens = v
                }
            });
    }

    public string TranslationTimeoutMsText
    {
        get => _draft.Translation.TimeoutMs.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(TranslationTimeoutMsText),
            raw: value,
            min: 100,
            max: 300000,
            apply: v => _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    TimeoutMs = v
                }
            });
    }

    public string TranslationSystemPrompt
    {
        get => _draft.Translation.SystemPrompt;
        set
        {
            _draft = _draft with { Translation = _draft.Translation with { SystemPrompt = value } };
            Raise();
        }
    }



    public string ContextMaxCharsText
    {
        get => _draft.Completion.ContextMaxChars.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(ContextMaxCharsText),
            raw: value,
            min: 1,
            max: 10_000,
            apply: v => _draft = _draft with { Completion = _draft.Completion with { ContextMaxChars = v } }
        );
    }

    public string ContextMinCharsText
    {
        get => _draft.Completion.ContextMinChars.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(ContextMinCharsText),
            raw: value,
            min: 0,
            max: 10_000,
            apply: v => _draft = _draft with { Completion = _draft.Completion with { ContextMinChars = v } }
        );
    }

    public string InsertMode
    {
        get => _draft.Completion.InsertMode;
        set
        {
            var normalized = InsertModeNames.Normalize(value);

            _draft = _draft with
            {
                Completion = _draft.Completion with
                {
                    InsertMode = normalized
                }
            };

            Raise();
        }
    }

    private void RefreshTranslationModelOptions()
    {
        var id = !string.IsNullOrWhiteSpace(_draft.Translation.ProviderType)
            ? _draft.Translation.ProviderType!
            : (_draft.Llm.ProviderType ?? string.Empty);

        var def = _providerCatalog.TryGet(id);
        var list = def?.Models ?? Array.Empty<string>();
        _translationModelOptions = list.Length == 0 ? Array.Empty<string>() : list.ToArray();
    }

    public void RefreshTranslationCredentialOptions(bool autoSelectForCurrentProvider)
    {
        var currentProvider = !string.IsNullOrWhiteSpace(_draft.Translation.ProviderType)
            ? _draft.Translation.ProviderType!
            : (_draft.Llm.ProviderType ?? string.Empty);

        var currentSelectedId = !string.IsNullOrWhiteSpace(_draft.Translation.CredentialId)
            ? _draft.Translation.CredentialId!
            : (_draft.Llm.CredentialId ?? string.Empty);

        var list = new List<CredentialOptionItem>
    {
        new("", "(Follow completion)", null, true)
    };

        foreach (var c in _credentialStore.Credentials)
        {
            bool providerMatch =
                string.IsNullOrWhiteSpace(c.ProviderId) ||
                string.Equals(c.ProviderId, currentProvider, StringComparison.OrdinalIgnoreCase);

            if (!providerMatch) continue;

            var providerText = string.IsNullOrWhiteSpace(c.ProviderId) ? "Any" : c.ProviderId;
            var available = _credentialStore.IsCredentialCurrentlyAvailable(c);
            var suffix = available ? "" : " [Unavailable]";

            list.Add(new CredentialOptionItem(
                c.Id,
                $"{c.Name} · {providerText} · {c.MaskedDisplay}{suffix}",
                c.ProviderId,
                available));
        }

        _translationCredentialOptions = list;
        Raise(nameof(TranslationCredentialOptions));

        bool currentStillExists = _translationCredentialOptions.Any(x =>
            string.Equals(x.Id, currentSelectedId, StringComparison.OrdinalIgnoreCase));

        if (autoSelectForCurrentProvider)
        {
            bool currentIsCompatible =
                !string.IsNullOrWhiteSpace(currentSelectedId) &&
                IsCredentialCompatibleWithProvider(currentSelectedId, currentProvider);

            if (currentStillExists && currentIsCompatible)
            {
                Raise(nameof(SelectedTranslationCredentialId));
                return;
            }

            var bestId = _credentialStore.FindBestCredentialIdForProvider(currentProvider);

            bool bestExists = !string.IsNullOrWhiteSpace(bestId) &&
                              _translationCredentialOptions.Any(x =>
                                  string.Equals(x.Id, bestId, StringComparison.OrdinalIgnoreCase));

            _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    CredentialId = bestExists ? bestId : null
                }
            };

            Raise(nameof(SelectedTranslationCredentialId));
            return;
        }

        if (!currentStillExists)
        {
            _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    CredentialId = null
                }
            };
            Raise(nameof(SelectedTranslationCredentialId));
        }
    }

    private void ApplyTranslationProviderDefaults(string oldProviderId, string newProviderId)
    {
        var oldDef = _providerCatalog.TryGet(oldProviderId);
        var newDef = _providerCatalog.TryGet(newProviderId);
        if (newDef == null) return;

        var curModel = _draft.Translation.Model ?? string.Empty;
        var oldModel = oldDef?.DefaultModel ?? string.Empty;
        var newModel = newDef.DefaultModel ?? string.Empty;

        if (string.IsNullOrWhiteSpace(curModel) ||
            string.Equals(curModel.Trim(), oldModel, StringComparison.OrdinalIgnoreCase))
        {
            _draft = _draft with
            {
                Translation = _draft.Translation with
                {
                    Model = newModel
                }
            };
        }
    }

    public string ClipboardRestoreMode
    {
        get => _draft.Completion.ClipboardRestoreMode;
        set
        {
            var normalized = ClipboardRestoreModeNames.Normalize(value);

            _draft = _draft with
            {
                Completion = _draft.Completion with
                {
                    ClipboardRestoreMode = normalized
                }
            };

            Raise();
        }
    }

    public string ClipboardPasteSettleDelayMsText
    {
        get => _draft.Completion.ClipboardPasteSettleDelayMs.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(ClipboardPasteSettleDelayMsText),
            raw: value,
            min: 0,
            max: 5000,
            apply: v => _draft = _draft with
            {
                Completion = _draft.Completion with
                {
                    ClipboardPasteSettleDelayMs = v
                }
            }
        );
    }

    public bool EnableCompletionAppWhitelist
    {
        get => _draft.Probe.CompletionAppWhitelist.Enabled;
        set
        {
            _draft = _draft with
            {
                Probe = _draft.Probe with
                {
                    CompletionAppWhitelist = _draft.Probe.CompletionAppWhitelist with
                    {
                        Enabled = value
                    }
                }
            };

            Raise();
        }
    }

    public bool EnableCorrectionAppWhitelist
    {
        get => _draft.Probe.CorrectionAppWhitelist.Enabled;
        set
        {
            _draft = _draft with
            {
                Probe = _draft.Probe with
                {
                    CorrectionAppWhitelist = _draft.Probe.CorrectionAppWhitelist with
                    {
                        Enabled = value
                    }
                }
            };

            Raise();
        }
    }

    public bool EnableTranslationAppWhitelist
    {
        get => _draft.Probe.TranslationAppWhitelist.Enabled;
        set
        {
            _draft = _draft with
            {
                Probe = _draft.Probe with
                {
                    TranslationAppWhitelist = _draft.Probe.TranslationAppWhitelist with
                    {
                        Enabled = value
                    }
                }
            };

            Raise();
        }
    }

    public string AcceptKey
    {
        get => _draft.Completion.AcceptKey;
        set
        {
            _draft = _draft with { Completion = _draft.Completion with { AcceptKey = value } };
            Raise();
        }
    }

    public string CancelKey
    {
        get => _draft.Completion.CancelKey;
        set
        {
            _draft = _draft with { Completion = _draft.Completion with { CancelKey = value } };
            Raise();
        }
    }

    // ===== LLM =====

    public string ProviderType
    {
        get => _draft.Llm.ProviderType;
        set
        {
            var oldId = _draft.Llm.ProviderType ?? string.Empty;
            var newId = value ?? string.Empty;

            if (string.Equals(oldId, newId, StringComparison.OrdinalIgnoreCase))
                return;

            _draft = _draft with { Llm = _draft.Llm with { ProviderType = newId } };

            ApplyProviderDefaults(oldId, newId);
            RefreshModelOptions();
            RefreshCredentialOptions(autoSelectForCurrentProvider: true);

            Raise();
            Raise(nameof(BaseUrl));
            Raise(nameof(Model));
            Raise(nameof(ModelOptions));
            Raise(nameof(CredentialOptions));
            Raise(nameof(SelectedCredentialId));

            if (string.IsNullOrWhiteSpace(_draft.Correction.ProviderType))
            {
                RefreshCorrectionModelOptions();
                RefreshCorrectionCredentialOptions(autoSelectForCurrentProvider: false);

                Raise(nameof(CorrectionProviderType));
                Raise(nameof(CorrectionModel));
                Raise(nameof(CorrectionModelOptions));
                Raise(nameof(CorrectionCredentialOptions));
                Raise(nameof(SelectedCorrectionCredentialId));
            }
        }
    }

    public string? SelectedCredentialId
    {
        get => _draft.Llm.CredentialId;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            _draft = _draft with { Llm = _draft.Llm with { CredentialId = normalized } };
            Raise();

            if (string.IsNullOrWhiteSpace(_draft.Correction.CredentialId))
            {
                Raise(nameof(SelectedCorrectionCredentialId));
            }
        }
    }

    public string? BaseUrl
    {
        get => _draft.Llm.BaseUrl;
        set
        {
            // 第一阶段建议：允许为空（表示使用 provider 默认）
            _draft = _draft with { Llm = _draft.Llm with { BaseUrl = value } };
            Raise();
        }
    }

    public string Model
    {
        get => _draft.Llm.Model;
        set
        {
            _draft = _draft with { Llm = _draft.Llm with { Model = value } };
            Raise();

            if (string.IsNullOrWhiteSpace(_draft.Correction.Model))
            {
                Raise(nameof(CorrectionModel));
            }
        }
    }

    public string? ApiKey
    {
        get => _draft.Llm.ApiKey;
        set
        {
            _draft = _draft with { Llm = _draft.Llm with { ApiKey = value } };
            Raise();
        }
    }

    public string ApiKeyEnvVar
    {
        get => _draft.Llm.ApiKeyEnvVar;
        set
        {
            _draft = _draft with { Llm = _draft.Llm with { ApiKeyEnvVar = value } };
            Raise();
        }
    }

    public string TemperatureText
    {
        get => _draft.Llm.Temperature.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(TemperatureText),
            raw: value,
            min: 0.0,
            max: 2.0,
            apply: v => _draft = _draft with { Llm = _draft.Llm with { Temperature = v } }
        );
    }

    public string MaxTokensText
    {
        get => _draft.Llm.MaxTokens.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(MaxTokensText),
            raw: value,
            min: 1,
            max: 32_768,
            apply: v => _draft = _draft with { Llm = _draft.Llm with { MaxTokens = v } }
        );
    }

    public string TimeoutMsText
    {
        get => _draft.Llm.TimeoutMs.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(TimeoutMsText),
            raw: value,
            min: 100,
            max: 300_000,
            apply: v => _draft = _draft with { Llm = _draft.Llm with { TimeoutMs = v } }
        );
    }

    public string SystemPrompt
    {
        get => _draft.Llm.SystemPrompt;
        set
        {
            _draft = _draft with { Llm = _draft.Llm with { SystemPrompt = value } };
            Raise();
        }
    }

    public bool CorrectionEnabled
    {
        get => _draft.Correction.Enabled;
        set => ApplyCorrectionEnabled(value, saveToDisk: true);
    }

    private void ApplyCorrectionEnabled(bool enabled, bool saveToDisk)
    {
        _draft = _draft with
        {
            Correction = _draft.Correction with
            {
                Enabled = enabled
            }
        };

        Raise(nameof(CorrectionEnabled));

        _settings.Update(_draft, save: saveToDisk);

        Message = enabled ? "Correction enabled." : "Correction disabled.";
        Raise(nameof(Message));
    }

    public string CorrectionTriggerKey
    {
        get => _draft.Correction.TriggerKey;
        set
        {
            _draft = _draft with { Correction = _draft.Correction with { TriggerKey = value } };
            Raise();
        }
    }

    public bool CorrectionSuppressTriggerKey
    {
        get => _draft.Correction.SuppressTriggerKey;
        set
        {
            _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    SuppressTriggerKey = value
                }
            };
            Raise();
        }
    }

    public string CorrectionProviderType
    {
        get => !string.IsNullOrWhiteSpace(_draft.Correction.ProviderType)
            ? _draft.Correction.ProviderType!
            : (_draft.Llm.ProviderType ?? string.Empty);

        set
        {
            var newId = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            var oldEffectiveId = !string.IsNullOrWhiteSpace(_draft.Correction.ProviderType)
                ? _draft.Correction.ProviderType!
                : (_draft.Llm.ProviderType ?? string.Empty);

            var newEffectiveId = newId ?? (_draft.Llm.ProviderType ?? string.Empty);

            if (string.Equals(oldEffectiveId, newEffectiveId, StringComparison.OrdinalIgnoreCase))
                return;

            _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    ProviderType = newId
                }
            };

            ApplyCorrectionProviderDefaults(oldEffectiveId, newEffectiveId);
            RefreshCorrectionModelOptions();
            RefreshCorrectionCredentialOptions(autoSelectForCurrentProvider: true);

            Raise();
            Raise(nameof(CorrectionModel));
            Raise(nameof(CorrectionModelOptions));
            Raise(nameof(CorrectionCredentialOptions));
            Raise(nameof(SelectedCorrectionCredentialId));
        }
    }

    public string? SelectedCorrectionCredentialId
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_draft.Correction.CredentialId))
                return _draft.Correction.CredentialId;

            return string.IsNullOrWhiteSpace(_draft.Llm.CredentialId)
                ? string.Empty
                : _draft.Llm.CredentialId;
        }
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            // 选到“跟随补全 / fallback”时，内部存 null，保持联动
            if (string.IsNullOrWhiteSpace(normalized))
                normalized = null;

            _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    CredentialId = normalized
                }
            };

            Raise();
        }
    }

    public string CorrectionCycleKey
    {
        get => _draft.Correction.CycleKey;
        set
        {
            _draft = _draft with { Correction = _draft.Correction with { CycleKey = value } };
            Raise();
        }
    }

    public string? CorrectionModel
    {
        get => !string.IsNullOrWhiteSpace(_draft.Correction.Model)
            ? _draft.Correction.Model
            : _draft.Llm.Model;

        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    Model = normalized
                }
            };

            Raise();
        }
    }

    public string CorrectionTemperatureText
    {
        get => _draft.Correction.Temperature.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(CorrectionTemperatureText),
            raw: value,
            min: 0.0,
            max: 2.0,
            apply: v => _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    Temperature = v
                }
            });
    }

    public string CorrectionMaxTokensText
    {
        get => _draft.Correction.MaxTokens.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(CorrectionMaxTokensText),
            raw: value,
            min: 1,
            max: 32768,
            apply: v => _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    MaxTokens = v
                }
            });
    }

    public string CorrectionTimeoutMsText
    {
        get => _draft.Correction.TimeoutMs.ToString(CultureInfo.InvariantCulture);
        set => SetInt(
            propertyName: nameof(CorrectionTimeoutMsText),
            raw: value,
            min: 100,
            max: 300000,
            apply: v => _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    TimeoutMs = v
                }
            });
    }

    public string CorrectionSystemPrompt
    {
        get => _draft.Correction.SystemPrompt;
        set
        {
            _draft = _draft with { Correction = _draft.Correction with { SystemPrompt = value } };
            Raise();
        }
    }

    // ===== Overlay =====

    public string FloatingPanelMode
    {
        get => _draft.FloatingPanel.Mode;
        set
        {
            var normalized = string.Equals(value, "FollowCaret", StringComparison.OrdinalIgnoreCase)
                ? "FollowCaret"
                : "Fixed";

            bool fixedSizeEnabled = normalized == "Fixed";

            _draft = _draft with
            {
                FloatingPanel = _draft.FloatingPanel with
                {
                    Mode = normalized,
                    FixedSizeEnabled = fixedSizeEnabled
                }
            };

            Raise();
            Raise(nameof(FloatingPanelFixedSizeEnabled));

            LivePreviewFloatingPanel();
        }
    }

    public bool FloatingPanelFallbackToFixed
    {
        get => _draft.FloatingPanel .FallbackToFixed;
        set
        {
            _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { FallbackToFixed = value } };
            Raise();
            LivePreviewFloatingPanel();
        }
    }

    public string FloatingPanelFixedLeftText
    {
        get => _draft.FloatingPanel .FixedLeft.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelFixedLeftText),
            raw: value,
            min: -10_000,
            max: 10_000,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { FixedLeft = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelFixedTopText
    {
        get => _draft.FloatingPanel .FixedTop.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelFixedTopText),
            raw: value,
            min: -10_000,
            max: 10_000,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { FixedTop = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public bool FloatingPanelFixedSizeEnabled
    {
        get => _draft.FloatingPanel .FixedSizeEnabled;
        set
        {
            _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { FixedSizeEnabled = value } };
            Raise();
            LivePreviewFloatingPanel();
        }
    }

    public string FloatingPanelFixedWidthText
    {
        get => _draft.FloatingPanel .FixedWidth.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelFixedWidthText),
            raw: value,
            min: 50,
            max: 5000,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { FixedWidth = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelFixedHeightText
    {
        get => _draft.FloatingPanel .FixedHeight.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelFixedHeightText),
            raw: value,
            min: 30,
            max: 5000,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { FixedHeight = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelOffsetXText
    {
        get => _draft.FloatingPanel .OffsetX.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelOffsetXText),
            raw: value,
            min: -2000,
            max: 2000,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { OffsetX = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelOffsetYText
    {
        get => _draft.FloatingPanel .OffsetY.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelOffsetYText),
            raw: value,
            min: -2000,
            max: 2000,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { OffsetY = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelMaxWidthText
    {
        get => _draft.FloatingPanel .MaxWidth.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelMaxWidthText),
            raw: value,
            min: 100,
            max: 8000,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { MaxWidth = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelMaxHeightText
    {
        get => _draft.FloatingPanel .MaxHeight.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelMaxHeightText),
            raw: value,
            min: 60,
            max: 8000,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { MaxHeight = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelFontSizeText
    {
        get => _draft.FloatingPanel .FontSize.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelFontSizeText),
            raw: value,
            min: 8,
            max: 72,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { FontSize = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelCornerRadiusText
    {
        get => _draft.FloatingPanel .CornerRadius.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelCornerRadiusText),
            raw: value,
            min: 0,
            max: 64,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { CornerRadius = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    public string FloatingPanelBackgroundOpacityText
    {
        get => _draft.FloatingPanel .BackgroundOpacity.ToString(CultureInfo.InvariantCulture);
        set => SetDouble(
            propertyName: nameof(FloatingPanelBackgroundOpacityText),
            raw: value,
            min: 0,
            max: 1,
            apply: v => _draft = _draft with { FloatingPanel  = _draft.FloatingPanel  with { BackgroundOpacity = v } },
            afterApply: LivePreviewFloatingPanel
        );
    }

    private void LivePreviewFloatingPanel()
    {
        if (!FloatingPanelLivePreviewEnabled) return;
        if (HasFloatingPanelNumericErrors()) return;

        // Overlay 的实时预览：只更新内存，不落盘，避免频繁写文件
        _settings.Update(_draft, save: false);
    }

    private bool HasFloatingPanelNumericErrors()
    {
        return _errors.ContainsKey(nameof(FloatingPanelFixedLeftText))
            || _errors.ContainsKey(nameof(FloatingPanelFixedTopText))
            || _errors.ContainsKey(nameof(FloatingPanelFixedWidthText))
            || _errors.ContainsKey(nameof(FloatingPanelFixedHeightText))
            || _errors.ContainsKey(nameof(FloatingPanelOffsetXText))
            || _errors.ContainsKey(nameof(FloatingPanelOffsetYText))
            || _errors.ContainsKey(nameof(FloatingPanelMaxWidthText))
            || _errors.ContainsKey(nameof(FloatingPanelMaxHeightText))
            || _errors.ContainsKey(nameof(FloatingPanelFontSizeText))
            || _errors.ContainsKey(nameof(FloatingPanelCornerRadiusText))
            || _errors.ContainsKey(nameof(FloatingPanelBackgroundOpacityText));
    }

    // ===== Commands =====

    public ICommand SaveCommand { get; }
    public ICommand ReloadCommand { get; }

    private void Save()
    {
        if (HasErrors)
        {
            Message = "请先修正校验错误再保存";
            Raise(nameof(Message));
            return;
        }

        _settings.Update(_draft, save: true);
        Message = "Saved.";
        Raise(nameof(Message));
    }

    private void Reload()
    {
        _settings.Reload(saveIfRecovered: false);
        _draft = _settings.Current;

        var actualStartupEnabled = _startupLaunchService.IsEnabled();
        if (_draft.General.StartWithWindows != actualStartupEnabled)
        {
            _draft = _draft with
            {
                General = _draft.General with
                {
                    StartWithWindows = actualStartupEnabled
                }
            };
        }

        _errors.Clear();
        RefreshModelOptions();
        RefreshCredentialOptions(autoSelectForCurrentProvider: false);
        RefreshCorrectionModelOptions();
        RefreshCorrectionCredentialOptions(autoSelectForCurrentProvider: false);
        RefreshTranslationModelOptions();
        RefreshTranslationCredentialOptions(autoSelectForCurrentProvider: false);
        RaiseAll();

        Message = "Reloaded.";
        Raise(nameof(Message));
        Raise(nameof(HasErrors));
        RaiseCanExec();
    }

    // ===== Helpers =====

    private void SetInt(string propertyName, string raw, int min, int max, Action<int> apply, Action? afterApply = null)
    {
        raw ??= string.Empty;

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            SetError(propertyName, "Invalid integer.");
            Raise(propertyName);
            return;
        }

        if (v < min || v > max)
        {
            SetError(propertyName, $"Range: {min} ~ {max}.");
            Raise(propertyName);
            return;
        }

        SetError(propertyName, null);
        apply(v);
        Raise(propertyName);
        afterApply?.Invoke();
    }

    private void SetDouble(string propertyName, string raw, double min, double max, Action<double> apply, Action? afterApply = null)
    {
        raw ??= string.Empty;

        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
        {
            SetError(propertyName, "Invalid number.");
            Raise(propertyName);
            return;
        }

        if (v < min || v > max)
        {
            SetError(propertyName, $"Range: {min} ~ {max}.");
            Raise(propertyName);
            return;
        }

        SetError(propertyName, null);
        apply(v);
        Raise(propertyName);
        afterApply?.Invoke();
    }

    private void RefreshModelOptions()
    {
        var id = _draft.Llm.ProviderType ?? string.Empty;
        var def = _providerCatalog.TryGet(id);
        var list = def?.Models ?? Array.Empty<string>();
        _modelOptions = list.Length == 0 ? Array.Empty<string>() : list.ToArray();
    }

    private void RefreshProviderOptions()
    {
        _providerTypeOptions = _providerCatalog.Providers
            .Select(p => p.Id)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var current = _draft.Llm.ProviderType ?? string.Empty;
        bool exists = _providerTypeOptions.Any(x =>
            string.Equals(x, current, StringComparison.OrdinalIgnoreCase));

        if (!exists)
        {
            var fallback = _providerCatalog.TryGet("OpenAICompatible")?.Id
                           ?? _providerTypeOptions.FirstOrDefault()
                           ?? "OpenAICompatible";

            var oldId = _draft.Llm.ProviderType ?? string.Empty;
            _draft = _draft with { Llm = _draft.Llm with { ProviderType = fallback } };
            ApplyProviderDefaults(oldId, fallback);
            Raise(nameof(ProviderType));
        }

        Raise(nameof(ProviderTypeOptions));
    }

    public void RefreshProviderCatalogUi(bool autoSelectForCurrentProvider)
    {
        RefreshProviderOptions();
        RefreshModelOptions();
        RefreshCredentialOptions(autoSelectForCurrentProvider);

        RefreshCorrectionModelOptions();
        RefreshCorrectionCredentialOptions(autoSelectForCurrentProvider);

        RefreshTranslationModelOptions();
        RefreshTranslationCredentialOptions(autoSelectForCurrentProvider: false);

        Raise(nameof(ModelOptions));
        Raise(nameof(CredentialOptions));
        Raise(nameof(SelectedCredentialId));
        Raise(nameof(BaseUrl));
        Raise(nameof(Model));

        Raise(nameof(CorrectionProviderType));
        Raise(nameof(CorrectionModel));
        Raise(nameof(CorrectionModelOptions));
        Raise(nameof(CorrectionCredentialOptions));
        Raise(nameof(SelectedCorrectionCredentialId));
    }

    private void ApplyProviderDefaults(string oldProviderId, string newProviderId)
    {
        var oldDef = _providerCatalog.TryGet(oldProviderId);
        var newDef = _providerCatalog.TryGet(newProviderId);
        if (newDef == null) return;

        // BaseUrl：若为空，或仍等于“旧默认”，则切换为“新默认”
        // 这里做 Normalize（去尾部 / 和可选 /v1），避免用户在输入框里手动填了 /v1 造成重复拼接。
        {
            var cur = _draft.Llm.BaseUrl;
            var curNorm = string.IsNullOrWhiteSpace(cur) ? "" : LlmUrlUtil.NormalizeBaseUrl(cur!, stripTrailingV1: true);

            var oldNorm = oldDef == null ? "" : LlmUrlUtil.NormalizeBaseUrl(oldDef.BaseUrlDefault, stripTrailingV1: true);
            var newNorm = LlmUrlUtil.NormalizeBaseUrl(newDef.BaseUrlDefault, stripTrailingV1: true);

            if (string.IsNullOrWhiteSpace(curNorm) ||
                string.Equals(curNorm, oldNorm, StringComparison.OrdinalIgnoreCase))
            {
                _draft = _draft with { Llm = _draft.Llm with { BaseUrl = newNorm } };
            }
        }

        // EnvVar：若为空，或仍等于旧默认，则切换到新默认
        {
            var cur = _draft.Llm.ApiKeyEnvVar ?? "";
            var oldV = oldDef?.DefaultApiKeyEnvVar ?? "";
            var newV = newDef.DefaultApiKeyEnvVar ?? "";

            if (string.IsNullOrWhiteSpace(cur) ||
                string.Equals(cur.Trim(), oldV, StringComparison.OrdinalIgnoreCase))
            {
                _draft = _draft with { Llm = _draft.Llm with { ApiKeyEnvVar = newV } };
            }
        }

        // Model：若为空，或仍等于旧默认，则切换到新默认
        {
            var cur = _draft.Llm.Model ?? "";
            var oldM = oldDef?.DefaultModel ?? "";
            var newM = newDef.DefaultModel ?? "";

            if (string.IsNullOrWhiteSpace(cur) ||
                string.Equals(cur.Trim(), oldM, StringComparison.OrdinalIgnoreCase))
            {
                _draft = _draft with { Llm = _draft.Llm with { Model = newM } };
            }
        }
    }
    public void RefreshCredentialOptions(bool autoSelectForCurrentProvider)
    {
        var currentProvider = _draft.Llm.ProviderType ?? string.Empty;
        var currentSelectedId = _draft.Llm.CredentialId ?? string.Empty;

        var list = new List<CredentialOptionItem>
    {
        new("", "(None / legacy fallback)", null, true)
    };

        foreach (var c in _credentialStore.Credentials)
        {
            bool providerMatch =
            string.IsNullOrWhiteSpace(c.ProviderId) ||
            string.Equals(c.ProviderId, currentProvider, StringComparison.OrdinalIgnoreCase);

            if (!providerMatch) continue;

            var providerText = string.IsNullOrWhiteSpace(c.ProviderId) ? "Any" : c.ProviderId;
            var available = _credentialStore.IsCredentialCurrentlyAvailable(c);
            var suffix = available ? "" : " [Unavailable]";

            list.Add(new CredentialOptionItem(
                c.Id,
                $"{c.Name} · {providerText} · {c.MaskedDisplay}{suffix}",
                c.ProviderId,
                available));
        }

        _credentialOptions = list;
        Raise(nameof(CredentialOptions));

        bool currentStillExists = _credentialOptions.Any(x =>
            string.Equals(x.Id, currentSelectedId, StringComparison.OrdinalIgnoreCase));

        if (autoSelectForCurrentProvider)
        {
            bool currentIsCompatible =
                !string.IsNullOrWhiteSpace(currentSelectedId) &&
                IsCredentialCompatibleWithProvider(currentSelectedId, currentProvider);

            if (currentStillExists && currentIsCompatible)
            {
                Raise(nameof(SelectedCredentialId));
                return;
            }

            var bestId = _credentialStore.FindBestCredentialIdForProvider(currentProvider);

            bool bestExists = !string.IsNullOrWhiteSpace(bestId) &&
                              _credentialOptions.Any(x =>
                                  string.Equals(x.Id, bestId, StringComparison.OrdinalIgnoreCase));

            _draft = _draft with
            {
                Llm = _draft.Llm with
                {
                    CredentialId = bestExists ? bestId : null
                }
            };

            Raise(nameof(SelectedCredentialId));

            return;
        }

        if (!currentStillExists)
        {
            _draft = _draft with { Llm = _draft.Llm with { CredentialId = null } };
            Raise(nameof(SelectedCredentialId));
        }
    }

    private bool IsCredentialCompatibleWithProvider(string? credentialId, string? providerId)
    {
        var entry = _credentialStore.TryGet(credentialId);
        if (entry == null || !entry.Enabled)
            return false;

        // 通用 key
        if (string.IsNullOrWhiteSpace(entry.ProviderId))
            return true;

        // 绑定到当前 provider
        return string.Equals(
            entry.ProviderId,
            providerId ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
    }

    public void SyncFromSettings()
    {
        _settings.Reload(saveIfRecovered: false);
        _draft = _settings.Current;

        var actualStartupEnabled = _startupLaunchService.IsEnabled();
        if (_draft.General.StartWithWindows != actualStartupEnabled)
        {
            _draft = _draft with
            {
                General = _draft.General with
                {
                    StartWithWindows = actualStartupEnabled
                }
            };
        }

        _errors.Clear();
        RefreshProviderOptions();
        RefreshModelOptions();
        RefreshCredentialOptions(autoSelectForCurrentProvider: false);
        RefreshCorrectionModelOptions();
        RefreshCorrectionCredentialOptions(autoSelectForCurrentProvider: false);


        RaiseAll();
        Raise(nameof(Message));
        Raise(nameof(HasErrors));
        RaiseCanExec();
    }

    private void RefreshCorrectionModelOptions()
    {
        var id = !string.IsNullOrWhiteSpace(_draft.Correction.ProviderType)
            ? _draft.Correction.ProviderType!
            : (_draft.Llm.ProviderType ?? string.Empty);

        var def = _providerCatalog.TryGet(id);
        var list = def?.Models ?? Array.Empty<string>();
        _correctionModelOptions = list.Length == 0 ? Array.Empty<string>() : list.ToArray();
    }

    public void RefreshCorrectionCredentialOptions(bool autoSelectForCurrentProvider)
    {
        var currentProvider = string.IsNullOrWhiteSpace(_draft.Correction.ProviderType)
            ? (_draft.Llm.ProviderType ?? string.Empty)
            : _draft.Correction.ProviderType!;

        var currentSelectedId = !string.IsNullOrWhiteSpace(_draft.Correction.CredentialId)
            ? _draft.Correction.CredentialId!
            : (_draft.Llm.CredentialId ?? string.Empty);

        var list = new List<CredentialOptionItem>
    {
        new("", "(Follow completion)", null, true)
    };

        foreach (var c in _credentialStore.Credentials)
        {
            bool providerMatch =
                string.IsNullOrWhiteSpace(c.ProviderId) ||
                string.Equals(c.ProviderId, currentProvider, StringComparison.OrdinalIgnoreCase);

            if (!providerMatch) continue;

            var providerText = string.IsNullOrWhiteSpace(c.ProviderId) ? "Any" : c.ProviderId;
            var available = _credentialStore.IsCredentialCurrentlyAvailable(c);
            var suffix = available ? "" : " [Unavailable]";

            list.Add(new CredentialOptionItem(
                c.Id,
                $"{c.Name} · {providerText} · {c.MaskedDisplay}{suffix}",
                c.ProviderId,
                available));
        }

        _correctionCredentialOptions = list;
        Raise(nameof(CorrectionCredentialOptions));

        bool currentStillExists = _correctionCredentialOptions.Any(x =>
            string.Equals(x.Id, currentSelectedId, StringComparison.OrdinalIgnoreCase));

        if (autoSelectForCurrentProvider)
        {
            bool currentIsCompatible =
                !string.IsNullOrWhiteSpace(currentSelectedId) &&
                IsCredentialCompatibleWithProvider(currentSelectedId, currentProvider);

            if (currentStillExists && currentIsCompatible)
            {
                Raise(nameof(SelectedCorrectionCredentialId));
                return;
            }

            var bestId = _credentialStore.FindBestCredentialIdForProvider(currentProvider);

            bool bestExists = !string.IsNullOrWhiteSpace(bestId) &&
                              _correctionCredentialOptions.Any(x =>
                                  string.Equals(x.Id, bestId, StringComparison.OrdinalIgnoreCase));

            _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    CredentialId = bestExists ? bestId : null
                }
            };

            Raise(nameof(SelectedCorrectionCredentialId));
            return;
        }

        if (!currentStillExists)
        {
            _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    CredentialId = null
                }
            };
            Raise(nameof(SelectedCorrectionCredentialId));
        }
    }

    private void ApplyCorrectionProviderDefaults(string oldProviderId, string newProviderId)
    {
        var oldDef = _providerCatalog.TryGet(oldProviderId);
        var newDef = _providerCatalog.TryGet(newProviderId);
        if (newDef == null) return;

        var curModel = _draft.Correction.Model ?? string.Empty;
        var oldModel = oldDef?.DefaultModel ?? string.Empty;
        var newModel = newDef.DefaultModel ?? string.Empty;

        if (string.IsNullOrWhiteSpace(curModel) ||
            string.Equals(curModel.Trim(), oldModel, StringComparison.OrdinalIgnoreCase))
        {
            _draft = _draft with
            {
                Correction = _draft.Correction with
                {
                    Model = newModel
                }
            };
        }
    }

}

internal sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _exec;
    private readonly Func<object?, bool>? _can;

    public RelayCommand(Action<object?> exec, Func<object?, bool>? can = null)
    {
        _exec = exec ?? throw new ArgumentNullException(nameof(exec));
        _can = can;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _can?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _exec(parameter);

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}