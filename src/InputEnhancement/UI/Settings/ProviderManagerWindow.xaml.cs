using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using InputEnhancement.Core.LLM.Providers;

namespace InputEnhancement.UI.Settings;

public partial class ProviderManagerWindow : Window
{
    private readonly LlmProviderCatalogService _catalog;

    private string? _editingId;

    private sealed record ProviderListItem(
        string Id,
        string DisplayText,
        LlmProviderDefinition Definition,
        bool IsBuiltin,
        bool HasOverride);

    public ProviderManagerWindow(LlmProviderCatalogService catalog)
    {
        InitializeComponent();

        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

        RefreshList();
        ClearEditor();
    }

    private void RefreshList()
    {
        ProviderList.ItemsSource = _catalog.Providers
            .Select(p =>
            {
                bool isBuiltin = _catalog.IsBuiltinProvider(p.Id);
                bool hasOverride = _catalog.HasEffectiveUserOverride(p.Id);

                string source = isBuiltin
                    ? (hasOverride ? "Builtin + Override" : "Builtin")
                    : "Custom";

                return new ProviderListItem(
                    p.Id,
                    $"{p.DisplayName} ({p.Id}) · {source}",
                    p,
                    isBuiltin,
                    hasOverride);
            })
            .OrderBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void ClearEditor()
    {
        _editingId = null;

        IdTextBox.IsEnabled = true;
        IdTextBox.Text = string.Empty;
        DisplayNameTextBox.Text = string.Empty;
        BaseUrlTextBox.Text = string.Empty;
        PathTextBox.Text = "/v1/chat/completions";
        DefaultModelTextBox.Text = string.Empty;
        DefaultEnvVarTextBox.Text = string.Empty;
        ModelsTextBox.Text = string.Empty;

        SourceTextBlock.Text = "New custom provider";
        DeleteOrResetButton.Content = "Delete / Reset";
        StatusTextBlock.Text = "Ready.";
    }

    private void FillEditor(ProviderListItem item)
    {
        _editingId = item.Id;

        IdTextBox.Text = item.Definition.Id;
        IdTextBox.IsEnabled = false; // 编辑时不允许改 Id，避免复杂的 rename 逻辑

        DisplayNameTextBox.Text = item.Definition.DisplayName ?? string.Empty;
        BaseUrlTextBox.Text = item.Definition.BaseUrlDefault ?? string.Empty;
        PathTextBox.Text = item.Definition.ChatCompletionsPath ?? string.Empty;
        DefaultModelTextBox.Text = item.Definition.DefaultModel ?? string.Empty;
        DefaultEnvVarTextBox.Text = item.Definition.DefaultApiKeyEnvVar ?? string.Empty;
        ModelsTextBox.Text = string.Join(Environment.NewLine, item.Definition.Models ?? Array.Empty<string>());

        if (item.IsBuiltin)
        {
            SourceTextBlock.Text = item.HasOverride ? "Builtin + user override" : "Builtin";
            DeleteOrResetButton.Content = item.HasOverride ? "Reset Override" : "Delete / Reset";
        }
        else
        {
            SourceTextBlock.Text = "Custom provider";
            DeleteOrResetButton.Content = "Delete";
        }

        StatusTextBlock.Text = $"Editing: {item.Definition.DisplayName}";
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        ProviderList.SelectedItem = null;
        ClearEditor();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshList();
        StatusTextBlock.Text = "Refreshed.";
    }

    private void ProviderList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProviderList.SelectedItem is not ProviderListItem item)
            return;

        FillEditor(item);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var id = (_editingId ?? IdTextBox.Text ?? string.Empty).Trim();
            var def = new LlmProviderDefinition
            {
                Id = id,
                DisplayName = (DisplayNameTextBox.Text ?? string.Empty).Trim(),
                BaseUrlDefault = (BaseUrlTextBox.Text ?? string.Empty).Trim(),
                ChatCompletionsPath = (PathTextBox.Text ?? string.Empty).Trim(),
                DefaultModel = (DefaultModelTextBox.Text ?? string.Empty).Trim(),
                DefaultApiKeyEnvVar = (DefaultEnvVarTextBox.Text ?? string.Empty).Trim(),
                Models = ParseModels(ModelsTextBox.Text)
            };

            ValidateDefinition(def);

            _catalog.UpsertUserProvider(def);

            RefreshList();

            var items = ProviderList.ItemsSource as IEnumerable<ProviderListItem>;
            var selected = items?.FirstOrDefault(x =>
                string.Equals(x.Id, def.Id, StringComparison.OrdinalIgnoreCase));

            if (selected != null)
                ProviderList.SelectedItem = selected;

            StatusTextBlock.Text = "Saved.";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = ex.Message;
        }
    }

    private void DeleteOrReset_Click(object sender, RoutedEventArgs e)
    {
        if (ProviderList.SelectedItem is not ProviderListItem item)
        {
            StatusTextBlock.Text = "Select a provider first.";
            return;
        }

        bool isBuiltin = item.IsBuiltin;
        bool hasOverride = item.HasOverride;

        if (isBuiltin && !hasOverride)
        {
            StatusTextBlock.Text = "Builtin provider without override cannot be deleted.";
            return;
        }

        var actionText = isBuiltin ? "reset override for" : "delete";
        var confirm = System.Windows.MessageBox.Show(
            $"Do you want to {actionText} provider '{item.Definition.DisplayName}'?",
            "Confirm",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
            return;

        if (_catalog.DeleteUserDefinition(item.Id))
        {
            RefreshList();
            ProviderList.SelectedItem = null;
            ClearEditor();
            StatusTextBlock.Text = isBuiltin ? "Override reset." : "Deleted.";
        }
        else
        {
            StatusTextBlock.Text = "No user definition found to delete/reset.";
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private static string[] ParseModels(string? raw)
    {
        raw ??= string.Empty;

        return raw
            .Split(new[] { '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void ValidateDefinition(LlmProviderDefinition def)
    {
        if (string.IsNullOrWhiteSpace(def.Id))
            throw new InvalidOperationException("Id is required.");

        if (!Regex.IsMatch(def.Id, "^[A-Za-z][A-Za-z0-9_-]*$"))
            throw new InvalidOperationException("Id must start with a letter and contain only letters, digits, '_' or '-'.");

        if (string.IsNullOrWhiteSpace(def.DisplayName))
            throw new InvalidOperationException("Display Name is required.");

        if (string.IsNullOrWhiteSpace(def.BaseUrlDefault))
            throw new InvalidOperationException("BaseUrl Default is required.");

        if (!Uri.TryCreate(def.BaseUrlDefault.Trim(), UriKind.Absolute, out _))
            throw new InvalidOperationException("BaseUrl Default must be an absolute URL.");

        if (string.IsNullOrWhiteSpace(def.ChatCompletionsPath))
            throw new InvalidOperationException("Chat Path is required.");

        if (!def.ChatCompletionsPath.StartsWith("/"))
            throw new InvalidOperationException("Chat Path must start with '/'.");

        if (string.IsNullOrWhiteSpace(def.DefaultModel))
            throw new InvalidOperationException("Default Model is required.");
    }
}