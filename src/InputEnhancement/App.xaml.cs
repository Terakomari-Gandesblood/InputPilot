using InputEnhancement.Core.Completion;
using InputEnhancement.Core.Config;
using InputEnhancement.Core.Correction;
using InputEnhancement.Core.Diagnostics;
using InputEnhancement.Core.LLM;
using InputEnhancement.Core.LLM.Credentials;
using InputEnhancement.Core.LLM.Providers;
using InputEnhancement.Core.Probe;
using InputEnhancement.Core.Translation;
using InputEnhancement.Platform.Win32;
using InputEnhancement.UI.Correction;
using InputEnhancement.UI.Localization;
using InputEnhancement.UI.Completion;
using InputEnhancement.UI.Runtime;
using InputEnhancement.UI.Tray;
using System.IO;
using System.Text;
using System.Windows;

namespace InputEnhancement;

public partial class App : System.Windows.Application
{
    internal static bool IsExiting { get; private set; }

    private Mutex? _singleInstanceMutex;

    private SettingsService? _settings;
    private CompletionService? _completionService;
    private InputAssistController? _controller;

    private CompletionWindow? _completionWindow;
    private UI.Settings.SettingsWindow? _settingsWindow;
    private TrayService? _tray;
    private LlmClientHost? _completionHost;

    private LlmProviderCatalogService? _providerCatalog;
    private LlmCredentialStoreService? _credentialStore;
    private LlmConfigResolver? _llmResolver;
    private ErrorReporterService? _errorReporter;
    private AppWhitelistService? _appWhitelistService;

    private CorrectionService? _correctionService;
    private LlmClientHost? _correctionHost;

    private CompletionCoordinator? _completionCoordinator;
    private CorrectionCoordinator? _correctionCoordinator;
    private CorrectionWindow? _correctionWindow;

    private TranslationService? _translationService;
    private LlmClientHost? _translationHost;
    private TranslationCoordinator? _translationCoordinator;
    private UI.Translation.TranslationWindow? _translationWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            var exText = args.ExceptionObject?.ToString() ?? "Unknown exception";
            ShowStartupError("AppDomain.CurrentDomain.UnhandledException", exText);
        };

        DispatcherUnhandledException += (_, args) =>
        {
            ShowStartupError("Application.DispatcherUnhandledException", args.Exception.ToString());
            Shutdown(-1);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            ShowStartupError("TaskScheduler.UnobservedTaskException", args.Exception.ToString());
            args.SetObserved();
        };

        try
        {
            bool createdNew;
            _singleInstanceMutex = new Mutex(
                initiallyOwned: true,
                name: @"Local\InputEnhancement_SingleInstance",
                createdNew: out createdNew);

            if (!createdNew)
            {
                System.Windows.MessageBox.Show(
                    "InputPilot已经在运行。",
                    "提示",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                Shutdown();
                return;
            }

            base.OnStartup(e);

            _settings = new SettingsService();
            var s = _settings.Current;

            var startupLaunchService = new StartupLaunchService();
            startupLaunchService.SyncFromSetting(s.General.StartWithWindows);

            Loc.Instance.SetLanguage(s.General.Language);

            _providerCatalog = new LlmProviderCatalogService(
                LlmProviderCatalogService.GetDefaultProvidersPath());

            _credentialStore = new LlmCredentialStoreService(
                LlmCredentialStoreService.GetDefaultStorePath(),
                new DpapiSecretProtector());

            _llmResolver = new LlmConfigResolver(_providerCatalog, _credentialStore);
            _errorReporter = new ErrorReporterService();

            _completionHost = new LlmClientHost();
            _correctionHost = new LlmClientHost();
            _translationHost = new LlmClientHost();
            
            ILlmResponseParser responseParser = new OpenAIChatResponseParser();

            var completionProvider = new LlmCompletionProvider(_completionHost, responseParser);

            _completionService = new CompletionService(completionProvider);
            _correctionService = new CorrectionService(_correctionHost, responseParser);
            _translationService = new TranslationService(_translationHost, responseParser);

            _appWhitelistService = new AppWhitelistService();

            _completionCoordinator = new CompletionCoordinator(
                _completionService,
                _appWhitelistService,
                _errorReporter);

            _correctionCoordinator = new CorrectionCoordinator(
                _correctionService,
                _errorReporter,
                _appWhitelistService);

            _translationCoordinator = new TranslationCoordinator(
                _translationService,
                _errorReporter,
                _appWhitelistService);

            _controller = new InputAssistController(
                completionCoordinator: _completionCoordinator,
                correctionCoordinator: _correctionCoordinator,
                translationCoordinator: _translationCoordinator,
                keyboard: new Win32InputHookActivity(),
                injector: new TextInjector());

            _completionWindow = new CompletionWindow();
            _correctionWindow = new CorrectionWindow();
            _translationWindow = new UI.Translation.TranslationWindow();

            _controller.AttachCompletionView(_completionWindow);
            _controller.AttachCorrectionView(_correctionWindow);
            _controller.AttachTranslationView(_translationWindow);

            // 窗口自身样式/尺寸设置
            _completionWindow.ApplyFloatingPanelSettings(s.FloatingPanel);
            _translationWindow.ApplyFloatingPanelSettings(s.FloatingPanel);
            // 如果 CorrectionWindow 以后也支持 ApplyFloatingPanelSettings，这里也一起调

            // presenter / controller 运行时设置
            _controller.ApplyFloatingPanelSettings(s.FloatingPanel);
            _controller.ApplySettings(s);

            _controller.Start();

            _tray = new TrayService(
                settings: _settings,
                showSettings: ShowSettingsWindow,
                exitApp: ExitFromTray);

            _errorReporter.ErrorReported += error =>
            {
                _tray?.ShowBalloon(error.Title, error.Message);
            };

            _settings.SettingsChanged += (_, ns) =>
            {
                Loc.Instance.SetLanguage(ns.General.Language);
                _completionWindow.ApplyFloatingPanelSettings(ns.FloatingPanel);
                _translationWindow?.ApplyFloatingPanelSettings(ns.FloatingPanel);
                _controller.ApplyFloatingPanelSettings(ns.FloatingPanel);
                _controller.ApplySettings(ns);
                TryRebuildLlmClients(ns, showWarning: true);
            };

            _credentialStore.CredentialsChanged += (_, _) =>
            {
                HandleCredentialStoreChanged();
            };

            TryRebuildLlmClients(s, showWarning: false);

            ShowSettingsWindow();
        }
        catch (Exception ex)
        {
            ShowStartupError("OnStartup", ex.ToString());
            Shutdown(-1);
        }
    }

    private static void ShowStartupError(string stage, string detail)
    {
        try
        {
            var message = new StringBuilder()
                .AppendLine("程序启动失败。")
                .AppendLine()
                .AppendLine($"阶段: {stage}")
                .AppendLine()
                .AppendLine(detail)
                .ToString();

            System.Windows.MessageBox.Show(
                message,
                "InputPilot 启动异常",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            var logPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "startup-error.log");

            File.WriteAllText(logPath, message, Encoding.UTF8);
        }
        catch
        {
            System.Windows.MessageBox.Show(
                "程序启动失败，且写入日志也失败了。",
                "InputPilot 启动异常",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void HandleCredentialStoreChanged()
    {
        if (_settings == null || _credentialStore == null)
            return;

        var current = _settings.Current;

        bool changed = false;

        string? nextCompletionCredentialId = current.Llm.CredentialId;
        if (!string.IsNullOrWhiteSpace(current.Llm.CredentialId))
        {
            var existing = _credentialStore.TryGet(current.Llm.CredentialId);
            if (existing == null)
            {
                nextCompletionCredentialId =
                    _credentialStore.FindBestCredentialIdForProvider(current.Llm.ProviderType);

                changed = !string.Equals(
                    current.Llm.CredentialId,
                    nextCompletionCredentialId,
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        string? nextCorrectionCredentialId = current.Correction.CredentialId;
        if (!string.IsNullOrWhiteSpace(current.Correction.CredentialId))
        {
            var existing = _credentialStore.TryGet(current.Correction.CredentialId);
            if (existing == null)
            {
                var correctionProvider = string.IsNullOrWhiteSpace(current.Correction.ProviderType)
                    ? current.Llm.ProviderType
                    : current.Correction.ProviderType;

                nextCorrectionCredentialId =
                    _credentialStore.FindBestCredentialIdForProvider(correctionProvider);

                changed = changed || !string.Equals(
                    current.Correction.CredentialId,
                    nextCorrectionCredentialId,
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        string? nextTranslationCredentialId = current.Translation.CredentialId;
        if (!string.IsNullOrWhiteSpace(current.Translation.CredentialId))
        {
            var existing = _credentialStore.TryGet(current.Translation.CredentialId);
            if (existing == null)
            {
                var translationProvider = string.IsNullOrWhiteSpace(current.Translation.ProviderType)
                    ? current.Llm.ProviderType
                    : current.Translation.ProviderType;

                nextTranslationCredentialId =
                    _credentialStore.FindBestCredentialIdForProvider(translationProvider);

                changed = changed || !string.Equals(
                    current.Translation.CredentialId,
                    nextTranslationCredentialId,
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        if (changed)
        {
            var updated = current with
            {
                Llm = current.Llm with
                {
                    CredentialId = nextCompletionCredentialId
                },
                Correction = current.Correction with
                {
                    CredentialId = nextCorrectionCredentialId
                },
                Translation = current.Translation with
                {
                    CredentialId = nextTranslationCredentialId
                }
            };

            _settings.Update(updated, save: true);
            return;
        }

        TryRebuildLlmClients(current, showWarning: false);
    }

    private void TryRebuildLlmClients(AppSettings ns, bool showWarning)
    {
        if (_llmResolver == null || _completionHost == null || _correctionHost == null)
            return;

        try
        {
            var completionOptions = _llmResolver.ResolveCompletion(ns.Llm);
            _completionHost.Update(completionOptions);
        }
        catch (Exception ex)
        {
            _completionHost.SetUnavailable(ex);

            if (showWarning)
                _errorReporter?.Report(ex, source: "Completion LLM configuration");
        }

        try
        {
            var correctionOptions = _llmResolver.ResolveCorrection(ns.Llm, ns.Correction);
            _correctionHost.Update(correctionOptions);
        }
        catch (Exception ex)
        {
            _correctionHost.SetUnavailable(ex);

            if (showWarning)
                _errorReporter?.Report(ex, source: "Correction LLM configuration");
        }

        try
        {
            var translationOptions = _llmResolver.ResolveTranslation(ns.Llm, ns.Translation);
            _translationHost?.Update(translationOptions);
        }
        catch (Exception ex)
        {
            _translationHost?.SetUnavailable(ex);

            if (showWarning)
                _errorReporter?.Report(ex, source: "Translation LLM configuration");
        }
    }

    private void ShowSettingsWindow()
    {
        if (_settings == null || _providerCatalog == null || _credentialStore == null)
            return;

        if (_settingsWindow == null)
        {
            _settingsWindow = new UI.Settings.SettingsWindow(
                _settings,
                _providerCatalog,
                _credentialStore);

            _settingsWindow.Closing += (_, args) =>
            {
                if (IsExiting) return;
                args.Cancel = true;
                _settingsWindow.Hide();
            };
        }

        if (!_settingsWindow.IsVisible)
            _settingsWindow.Show();

        _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void ExitFromTray()
    {
        IsExiting = true;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _tray = null;

        _controller?.Dispose();
        _controller = null;

        _completionHost?.Dispose();
        _completionHost = null;

        _correctionHost?.Dispose();
        _correctionHost = null;

        _translationHost?.Dispose();
        _translationHost = null;

        base.OnExit(e);
    }
}