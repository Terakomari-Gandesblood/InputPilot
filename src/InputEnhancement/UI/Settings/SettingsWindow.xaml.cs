using System.Windows;
using InputEnhancement.Core.Config;
using InputEnhancement.Core.LLM.Credentials;
using InputEnhancement.Core.LLM.Providers;

namespace InputEnhancement.UI.Settings;

public partial class SettingsWindow : Window
{
    private readonly LlmCredentialStoreService _credentialStore;
    private readonly LlmProviderCatalogService _providerCatalog;
    private readonly SettingsService _settings;

    public SettingsWindow(
        SettingsService settings,
        LlmProviderCatalogService providerCatalog,
        LlmCredentialStoreService credentialStore)
    {
        InitializeComponent();

        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
        _providerCatalog = providerCatalog ?? throw new ArgumentNullException(nameof(providerCatalog));

        DataContext = new SettingsViewModel(settings, providerCatalog, credentialStore);
    }

    private void ManageKeys_Click(object sender, RoutedEventArgs e)
    {
        var win = new KeyManagerWindow(_credentialStore, _providerCatalog)
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        win.ShowDialog();

        if (DataContext is SettingsViewModel vm)
        {
            vm.RefreshCredentialOptions(autoSelectForCurrentProvider: false);
            vm.RefreshCorrectionCredentialOptions(autoSelectForCurrentProvider: false);
            vm.RefreshTranslationCredentialOptions(autoSelectForCurrentProvider: false);
        }
    }

    private void ManageProviders_Click(object sender, RoutedEventArgs e)
    {
        var win = new ProviderManagerWindow(_providerCatalog)
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        win.ShowDialog();

        if (DataContext is SettingsViewModel vm)
            vm.RefreshProviderCatalogUi(autoSelectForCurrentProvider: true);
    }

    private void ManageAppWhitelist_Click(object sender, RoutedEventArgs e)
    {
        var win = new AppWhitelistWindow(_settings)
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        win.ShowDialog();

        if (DataContext is SettingsViewModel vm)
            vm.SyncFromSettings();
    }
}