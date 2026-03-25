namespace InputEnhancement.Core.Config;

public sealed record AppSettings
{
    public int Version { get; init; } = 1;

    public GeneralSettings General { get; init; } = new();
    public CompletionSettings Completion { get; init; } = new();
    public ProbeSettings Probe { get; init; } = new();
    public LlmSettings Llm { get; init; } = new();
    public CorrectionSettings Correction { get; init; } = new();
    public TranslationSettings Translation { get; init; } = new();
    public FloatingPanelSettings FloatingPanel { get; init; } = new();
}

public sealed record GeneralSettings
{
    public bool StartMinimizedToTray { get; init; } = true;

    public bool Enabled { get; init; } = true;

    public bool StartWithWindows { get; init; } = false;

    public string Language { get; init; } = "zh-CN";
}

public sealed record CompletionSettings
{
    public bool Enabled { get; init; } = false;

    public int ContextMinChars { get; init; } = 5;
    public int ContextMaxChars { get; init; } = 500;
    public int IdleThresholdMs { get; init; } = 1000;

    public string AcceptKey { get; init; } = "Tab";
    public string CancelKey { get; init; } = "Esc";

    /// <summary>补全文本的插入方式。</summary>
    public string InsertMode { get; init; } = InsertModeNames.Auto;

    /// <summary>Auto 模式下的用户规则，优先级高于内置规则。</summary>
    public InsertModeRule[] InsertModeAutoRules { get; init; } = Array.Empty<InsertModeRule>();

    /// <summary>剪贴板插入后的恢复策略。</summary>
    public string ClipboardRestoreMode { get; init; } = ClipboardRestoreModeNames.TextOnly;

    /// <summary>Clipboard 模式下粘贴后的额外等待时间。</summary>
    public int ClipboardPasteSettleDelayMs { get; init; } = 300;
}

public sealed record ProbeSettings
{
    /// <summary>共享应用目录。</summary>
    public AppCatalogEntry[] AppCatalog { get; init; } = Array.Empty<AppCatalogEntry>();

    /// <summary>补全白名单设置。</summary>
    public FeatureAppWhitelistSettings CompletionAppWhitelist { get; init; } = new();

    /// <summary>纠错白名单设置。</summary>
    public FeatureAppWhitelistSettings CorrectionAppWhitelist { get; init; } = new();

    /// <summary>翻译白名单设置。</summary>
    public FeatureAppWhitelistSettings TranslationAppWhitelist { get; init; } = new();
}

public sealed record LlmSettings
{
    public string ProviderType { get; init; } = "DeepSeek";

    /// <summary>当前选中的凭据 ID。</summary>
    public string? CredentialId { get; init; }

    /// <summary> API Key。</summary>
    public string? ApiKey { get; init; }

    /// <summary> 环境变量名。</summary>
    public string ApiKeyEnvVar { get; init; } = "DEEPSEEK_API_KEY";

    public string? BaseUrl { get; init; }
    public string Model { get; init; } = "deepseek-chat";

    public string SystemPrompt { get; init; } =
        "你是一个输入补全助手。请根据下面的文本进行自然续写。只输出补全内容，不要重复原文";

    public double Temperature { get; init; } = 0.2;
    public int MaxTokens { get; init; } = 256;
    public int TimeoutMs { get; init; } = 12000;
}

public sealed record CorrectionSettings
{
    public bool Enabled { get; init; } = true;

    /// <summary>手动触发纠错的快捷键。</summary>
    public string TriggerKey { get; init; } = "F2";

    public bool SuppressTriggerKey { get; init; } = true;

    public string CycleKey { get; init; } = "`";

    public string? ProviderType { get; init; }

    public string? CredentialId { get; init; }

    public string? Model { get; init; }

    public string SystemPrompt { get; init; } =
        "你是一个文本纠错助手。请仅修正下面文本中的明显错别字、漏字、病句和标点问题，疑似拼音文本则猜测中文。保持原意，不要扩写，不要解释，只输出修正后的文本。如果文本没有明显问题，原样输出";

    public double Temperature { get; init; } = 0.0;
    public int MaxTokens { get; init; } = 1024;
    public int TimeoutMs { get; init; } = 12000;
}


public sealed record FloatingPanelSettings
{
    public string Mode { get; init; } = "FollowCaret";

    /// <summary>跟随模式失败时是否退回固定位置。</summary>
    public bool FallbackToFixed { get; init; } = false;

    /// <summary>是否限制窗口不超出工作区。</summary>
    public bool ClampToWorkArea { get; init; } = true;

    public double FixedLeft { get; init; } = 20;
    public double FixedTop { get; init; } = 20;

    /// <summary>固定模式下是否使用固定尺寸。</summary>
    public bool FixedSizeEnabled { get; init; } = false;

    public double FixedWidth { get; init; } = 520;
    public double FixedHeight { get; init; } = 220;

    /// <summary>跟随模式下相对锚点的偏移量。</summary>
    public double OffsetX { get; init; } = 12;
    public double OffsetY { get; init; } = 18;

    /// <summary>自适应模式下的最大宽高。</summary>
    public double MaxWidth { get; init; } = 700;
    public double MaxHeight { get; init; } = 320;

    public double FontSize { get; init; } = 12;
    public double CornerRadius { get; init; } = 10;
    public double Padding { get; init; } = 10;
    public double BackgroundOpacity { get; init; } = 0.66;
}

public sealed record TranslationSettings
{
    public bool Enabled { get; init; } = true;

    /// <summary>手动触发翻译的快捷键。</summary>
    public string TriggerKey { get; init; } = "F4";

    public bool SuppressTriggerKey { get; init; } = true;

    /// <summary>目标语言。</summary>
    public string TargetLanguage { get; init; } = "English";

    /// <summary>翻译使用的 Provider；为空时回退补全 ProviderType。</summary>
    public string? ProviderType { get; init; }

    /// <summary>翻译使用的凭据 ID；为空时回退补全 CredentialId / legacy key。</summary>
    public string? CredentialId { get; init; }

    /// <summary>翻译模型；为空时回退补全 Model。</summary>
    public string? Model { get; init; }

    public string SystemPrompt { get; init; } =
        "你是一个翻译助手。请只输出翻译结果，不要解释，不要添加引号、前缀或多余说明。若源语言与目标语言相同默认中英互译，无翻译建议（如代码等）输出原文";

    public double Temperature { get; init; } = 0.2;
    public int MaxTokens { get; init; } = 1024;
    public int TimeoutMs { get; init; } = 12000;
}

public sealed record InsertModeRule
{
    /// <summary>进程名匹配。</summary>
    public string ProcessName { get; init; } = string.Empty;

    /// <summary>进程路径包含匹配。</summary>
    public string? ProcessPathContains { get; init; }

    /// <summary>命中后的插入模式。</summary>
    public string Mode { get; init; } = InsertModeNames.Clipboard;
}