using System.Windows;
using System.Windows.Controls;
using InputEnhancement.Core.LLM.Credentials;
using InputEnhancement.Core.LLM.Providers;

namespace InputEnhancement.UI.Settings;

public partial class KeyManagerWindow : Window
{
    private readonly LlmCredentialStoreService _store;
    private readonly LlmProviderCatalogService _providerCatalog;

    private string? _editingId;

    private sealed record ProviderOption(string? Id, string DisplayText);
    private sealed record CredentialListItem(string Id, string DisplayText, LlmCredentialEntry Entry);

    public KeyManagerWindow(
        LlmCredentialStoreService store,
        LlmProviderCatalogService providerCatalog)
    {
        InitializeComponent();

        _store = store ?? throw new ArgumentNullException(nameof(store));
        _providerCatalog = providerCatalog ?? throw new ArgumentNullException(nameof(providerCatalog));

        SourceKindComboBox.ItemsSource = Enum.GetValues(typeof(LlmCredentialSourceKind));
        SourceKindComboBox.SelectedItem = LlmCredentialSourceKind.ApiKey;

        ProviderComboBox.ItemsSource = BuildProviderOptions();
        ProviderComboBox.SelectedIndex = 0;

        RefreshList();
        ClearEditor();
        UpdateEditorBySourceKind();
    }

    private List<ProviderOption> BuildProviderOptions()
    {
        var list = new List<ProviderOption>
        {
            new(null, "(Any / No binding)")
        };

        list.AddRange(_providerCatalog.Providers
            .OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .Select(p => new ProviderOption(p.Id, p.DisplayName)));

        return list;
    }

    private void RefreshList()
    {
        _store.Reload();

        CredentialList.ItemsSource = _store.Credentials
            .Select(c =>
            {
                var providerText = string.IsNullOrWhiteSpace(c.ProviderId) ? "Any" : c.ProviderId;
                var sourceText = c.SourceKind == LlmCredentialSourceKind.ApiKey ? "ApiKey" : "Env";
                var availText = _store.IsCredentialCurrentlyAvailable(c) ? "OK" : "Unavailable";

                return new CredentialListItem(
                    c.Id,
                    $"{c.Name} · {providerText} · {sourceText} · {c.MaskedDisplay} · {availText}",
                    c);
            })
            .ToList();
    }

    private void ClearEditor()
    {
        _editingId = null;
        NameTextBox.Text = string.Empty;
        ProviderComboBox.SelectedIndex = 0;
        SourceKindComboBox.SelectedItem = LlmCredentialSourceKind.ApiKey;
        ApiKeyPasswordBox.Password = string.Empty;
        EnvVarTextBox.Text = string.Empty;
        EnabledCheckBox.IsChecked = true;
        PreviewTextBlock.Text = "(new entry)";
        StatusTextBlock.Text = "Ready.";
        UpdateEditorBySourceKind();
    }

    private void FillEditor(LlmCredentialEntry entry)
    {
        _editingId = entry.Id;
        NameTextBox.Text = entry.Name ?? string.Empty;

        var providerOptions = ProviderComboBox.ItemsSource as IEnumerable<ProviderOption>;
        var providerOption = providerOptions?.FirstOrDefault(x =>
            string.Equals(x.Id, entry.ProviderId, StringComparison.OrdinalIgnoreCase));

        ProviderComboBox.SelectedItem = providerOption ?? providerOptions?.FirstOrDefault();

        SourceKindComboBox.SelectedItem = entry.SourceKind;
        ApiKeyPasswordBox.Password = string.Empty;
        EnvVarTextBox.Text = entry.EnvVarName ?? string.Empty;
        EnabledCheckBox.IsChecked = entry.Enabled;
        PreviewTextBlock.Text = entry.MaskedDisplay;
        StatusTextBlock.Text = $"Editing: {entry.Name}";
        UpdateEditorBySourceKind();
    }

    private void UpdateEditorBySourceKind()
    {
        var kind = CurrentSourceKind();

        ApiKeyPanel.Visibility = kind == LlmCredentialSourceKind.ApiKey
            ? Visibility.Visible
            : Visibility.Collapsed;

        EnvVarPanel.Visibility = kind == LlmCredentialSourceKind.EnvironmentVariable
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private LlmCredentialSourceKind CurrentSourceKind()
    {
        return SourceKindComboBox.SelectedItem is LlmCredentialSourceKind kind
            ? kind
            : LlmCredentialSourceKind.ApiKey;
    }

    private string? CurrentProviderId()
    {
        if (ProviderComboBox.SelectedItem is ProviderOption opt)
            return string.IsNullOrWhiteSpace(opt.Id) ? null : opt.Id;

        return null;
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        CredentialList.SelectedItem = null;
        ClearEditor();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshList();
        StatusTextBlock.Text = "Refreshed.";
    }

    private void CredentialList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CredentialList.SelectedItem is not CredentialListItem item)
            return;

        FillEditor(item.Entry);
    }

    private void SourceKindComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateEditorBySourceKind();
    }

    private void ValidateEnv_Click(object sender, RoutedEventArgs e)
    {
        var envVar = (EnvVarTextBox.Text ?? string.Empty).Trim();

        if (!_store.IsValidEnvVarName(envVar))
        {
            StatusTextBlock.Text = "Invalid environment variable name.";
            return;
        }

        if (_store.IsEnvVarAvailable(envVar))
        {
            StatusTextBlock.Text = $"Environment variable '{envVar}' is available.";
        }
        else
        {
            StatusTextBlock.Text = $"Environment variable '{envVar}' is not available in current process.";
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var name = (NameTextBox.Text ?? string.Empty).Trim();
            var providerId = CurrentProviderId();
            var enabled = EnabledCheckBox.IsChecked == true;
            var kind = CurrentSourceKind();

            if (kind == LlmCredentialSourceKind.ApiKey)
            {
                _store.UpsertApiKey(
                    id: _editingId,
                    name: name,
                    providerId: providerId,
                    apiKey: ApiKeyPasswordBox.Password,
                    keepExistingSecretWhenEmpty: true,
                    enabled: enabled);
            }
            else
            {
                var envVar = (EnvVarTextBox.Text ?? string.Empty).Trim();

                _store.UpsertEnvironmentVariable(
                    id: _editingId,
                    name: name,
                    providerId: providerId,
                    envVarName: envVar,
                    enabled: enabled);
            }

            // 保存成功后刷新列表
            RefreshList();
            CredentialList.SelectedItem = null;
            ClearEditor();
            StatusTextBlock.Text = "Saved.";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = ex.Message;
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (CredentialList.SelectedItem is not CredentialListItem item)
        {
            StatusTextBlock.Text = "Select an entry first.";
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            $"Delete credential '{item.Entry.Name}' ?",
            "Confirm Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
            return;

        if (_store.Delete(item.Entry.Id))
        {
            RefreshList();
            ClearEditor();
            StatusTextBlock.Text = "Deleted.";
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}