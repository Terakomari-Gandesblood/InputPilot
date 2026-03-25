using System.Windows;
using System.Windows.Controls;
using InputEnhancement.Core.Config;

namespace InputEnhancement.UI.Settings;

public partial class AppWhitelistWindow : Window
{
    private readonly SettingsService _settings;

    private AppSettings _draft;
    private string? _editingId;
    private bool _isInitializing;

    private sealed record AppListItem(
        string Id,
        string DisplayText,
        AppCatalogEntry Entry,
        bool IncludedInCompletion,
        bool IncludedInCorrection,
        bool IncludedInTranslation);

    public AppWhitelistWindow(SettingsService settings)
    {
        _isInitializing = true;
        InitializeComponent();
        _isInitializing = false;

        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _draft = _settings.Current;

        RefreshList();
        ClearEditor();
    }

    private void RefreshList()
    {
        _settings.Reload(saveIfRecovered: false);
        _draft = _settings.Current;
        RebuildListFromDraft((AppList.SelectedItem as AppListItem)?.Id ?? _editingId);
    }

    private void RebuildListFromDraft(string? selectedId = null)
    {
        var completionSelected = new HashSet<string>(
            _draft.Probe.CompletionAppWhitelist.AppIds ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);

        var correctionSelected = new HashSet<string>(
            _draft.Probe.CorrectionAppWhitelist.AppIds ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);

        var translationSelected = new HashSet<string>(
            _draft.Probe.TranslationAppWhitelist.AppIds ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);

        var items = (_draft.Probe.AppCatalog ?? Array.Empty<AppCatalogEntry>())
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x =>
            {
                bool inCompletion = completionSelected.Contains(x.Id);
                bool inCorrection = correctionSelected.Contains(x.Id);
                bool inTranslation = translationSelected.Contains(x.Id);

                return new AppListItem(
                    x.Id,
                    $"{x.Name} ({x.ProcessName})",
                    x,
                    inCompletion,
                    inCorrection,
                    inTranslation);
            })
            .ToList();

        AppList.ItemsSource = items;

        if (!string.IsNullOrWhiteSpace(selectedId))
        {
            var selected = items.FirstOrDefault(x =>
                string.Equals(x.Id, selectedId, StringComparison.OrdinalIgnoreCase));

            if (selected != null)
                AppList.SelectedItem = selected;
        }
    }

    private void ClearEditor()
    {
        _editingId = null;


        NameTextBox.Text = string.Empty;
        ProcessNameTextBox.Text = string.Empty;
        ProcessPathTextBox.Text = string.Empty;
        EntryEnabledCheckBox.IsChecked = true;
        IncludedInCompletionWhitelistCheckBox.IsChecked = true;
        IncludedInCorrectionWhitelistCheckBox.IsChecked = true;
        IncludedInTranslationWhitelistCheckBox.IsChecked = true;


        StatusTextBlock.Text = "Ready.";
    }

    private void FillEditor(AppListItem item)
    {
        _editingId = item.Id;


        NameTextBox.Text = item.Entry.Name ?? string.Empty;
        ProcessNameTextBox.Text = item.Entry.ProcessName ?? string.Empty;
        ProcessPathTextBox.Text = item.Entry.ProcessPath ?? string.Empty;
        EntryEnabledCheckBox.IsChecked = item.Entry.Enabled;
        IncludedInCompletionWhitelistCheckBox.IsChecked = item.IncludedInCompletion;
        IncludedInCorrectionWhitelistCheckBox.IsChecked = item.IncludedInCorrection;
        IncludedInTranslationWhitelistCheckBox.IsChecked = item.IncludedInTranslation;
        


        StatusTextBlock.Text = $"Editing: {item.Entry.Name}";
    }

    private void AppList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AppList.SelectedItem is not AppListItem item)
            return;

        FillEditor(item);
    }

    private void AddFromRunningApps_Click(object sender, RoutedEventArgs e)
    {
        var picker = new RunningAppsPickerWindow
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var result = picker.ShowDialog();
        if (result != true || picker.SelectedApp == null)
            return;

        var picked = picker.SelectedApp;

        var existing = FindExistingEntry(
            _draft.Probe.AppCatalog ?? Array.Empty<AppCatalogEntry>(),
            picked.ProcessName,
            picked.ProcessPath);

        if (existing != null)
        {
            _editingId = existing.Id;

            var completionIds = new HashSet<string>(
                _draft.Probe.CompletionAppWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            var correctionIds = new HashSet<string>(
                _draft.Probe.CorrectionAppWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            var translationIds = new HashSet<string>(
                _draft.Probe.TranslationAppWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            var item = new AppListItem(
                existing.Id,
                $"{existing.Name} ({existing.ProcessName})",
                existing,
                completionIds.Contains(existing.Id),
                correctionIds.Contains(existing.Id),
                translationIds.Contains(existing.Id));

            FillEditor(item);
            StatusTextBlock.Text = "Found existing app entry; loaded into editor.";
            return;
        }

        _editingId = null;


        NameTextBox.Text = picked.DisplayName;
        ProcessNameTextBox.Text = picked.ProcessName;
        ProcessPathTextBox.Text = picked.ProcessPath ?? string.Empty;
        EntryEnabledCheckBox.IsChecked = true;
        IncludedInCompletionWhitelistCheckBox.IsChecked = true;
        IncludedInCorrectionWhitelistCheckBox.IsChecked = true;
        IncludedInTranslationWhitelistCheckBox.IsChecked = true;

        StatusTextBlock.Text = "Imported from running apps; click Save Entry to add.";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var id = string.IsNullOrWhiteSpace(_editingId)
                ? Guid.NewGuid().ToString("N")
                : _editingId!;

            var name = (NameTextBox.Text ?? string.Empty).Trim();
            var processName = NormalizeProcessName(ProcessNameTextBox.Text);
            var processPath = NormalizeOptional(ProcessPathTextBox.Text);
            var enabled = EntryEnabledCheckBox.IsChecked == true;

            bool includeCompletion = IncludedInCompletionWhitelistCheckBox.IsChecked == true;
            bool includeCorrection = IncludedInCorrectionWhitelistCheckBox.IsChecked == true;
            bool includeTranslation = IncludedInTranslationWhitelistCheckBox.IsChecked == true;

            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("Display Name is required.");

            if (string.IsNullOrWhiteSpace(processName))
                throw new InvalidOperationException("Process Name is required.");

            var entry = new AppCatalogEntry
            {
                Id = id,
                Name = name,
                ProcessName = processName,
                ProcessPath = processPath,
                Enabled = enabled
            };

            var catalog = (_draft.Probe.AppCatalog ?? Array.Empty<AppCatalogEntry>()).ToList();

            var completionIds = new HashSet<string>(
                _draft.Probe.CompletionAppWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            var correctionIds = new HashSet<string>(
                _draft.Probe.CorrectionAppWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            var translationIds = new HashSet<string>(
                _draft.Probe.TranslationAppWhitelist.AppIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            var old = catalog.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            if (old != null)
                catalog.Remove(old);

            catalog.Add(entry);

            if (includeCompletion) completionIds.Add(id);
            else completionIds.Remove(id);

            if (includeCorrection) correctionIds.Add(id);
            else correctionIds.Remove(id);

            if (includeTranslation) translationIds.Add(id);
            else translationIds.Remove(id);

            _draft = _draft with
            {
                Probe = _draft.Probe with
                {
                    AppCatalog = catalog
                        .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                        .ToArray(),

                    CompletionAppWhitelist = _draft.Probe.CompletionAppWhitelist with
                    {
                        AppIds = completionIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
                    },

                    CorrectionAppWhitelist = _draft.Probe.CorrectionAppWhitelist with
                    {
                        AppIds = correctionIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
                    },

                    TranslationAppWhitelist = _draft.Probe.TranslationAppWhitelist with
                    {
                        AppIds = translationIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
                    },
                }
            };

            _settings.Update(_draft, save: true);
            RebuildListFromDraft(id);

            StatusTextBlock.Text = "Saved.";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = ex.Message;
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (AppList.SelectedItem is not AppListItem item)
        {
            StatusTextBlock.Text = "Select an app first.";
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            $"Delete app '{item.Entry.Name}' from shared catalog?",
            "Confirm Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
            return;

        var catalog = (_draft.Probe.AppCatalog ?? Array.Empty<AppCatalogEntry>())
            .Where(x => !string.Equals(x.Id, item.Id, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var completionIds = (_draft.Probe.CompletionAppWhitelist.AppIds ?? Array.Empty<string>())
            .Where(x => !string.Equals(x, item.Id, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var correctionIds = (_draft.Probe.CorrectionAppWhitelist.AppIds ?? Array.Empty<string>())
            .Where(x => !string.Equals(x, item.Id, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var translationIds = (_draft.Probe.TranslationAppWhitelist.AppIds ?? Array.Empty<string>())
            .Where(x => !string.Equals(x, item.Id, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        _draft = _draft with
        {
            Probe = _draft.Probe with
            {
                AppCatalog = catalog,
                CompletionAppWhitelist = _draft.Probe.CompletionAppWhitelist with
                {
                    AppIds = completionIds
                },
                CorrectionAppWhitelist = _draft.Probe.CorrectionAppWhitelist with
                {
                    AppIds = correctionIds
                },
                TranslationAppWhitelist = _draft.Probe.TranslationAppWhitelist with
                {
                    AppIds = translationIds
                }
            }
        };

        _settings.Update(_draft, save: true);
        RebuildListFromDraft();
        ClearEditor();
        StatusTextBlock.Text = "Deleted.";
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshList();
        StatusTextBlock.Text = "Refreshed.";
    }

    private void CompletionListCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
            return;

        if (sender is not System.Windows.Controls.CheckBox cb || cb.DataContext is not AppListItem item)
            return;

        bool isChecked = cb.IsChecked == true;

        UpdateListWhitelistMembership(
            item.Id,
            includeCompletion: isChecked,
            includeCorrection: null,
            includeTranslation: null);

        StatusTextBlock.Text = "Updated completion whitelist membership.";
    }

    private void CorrectionListCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
            return;

        if (sender is not System.Windows.Controls.CheckBox cb || cb.DataContext is not AppListItem item)
            return;

        bool isChecked = cb.IsChecked == true;

        UpdateListWhitelistMembership(
            item.Id,
            includeCompletion: null,
            includeCorrection: isChecked,
            includeTranslation: null);

        StatusTextBlock.Text = "Updated correction whitelist membership.";
    }

    private void TranslationListCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
            return;

        if (sender is not System.Windows.Controls.CheckBox cb || cb.DataContext is not AppListItem item)
            return;

        bool isChecked = cb.IsChecked == true;

        UpdateListWhitelistMembership(
            item.Id,
            includeCompletion: null,
            includeCorrection: null,
            includeTranslation: isChecked);

        StatusTextBlock.Text = "Updated translation whitelist membership.";
    }

    private void UpdateListWhitelistMembership(
    string appId,
    bool? includeCompletion,
    bool? includeCorrection,
    bool? includeTranslation)
    {
        var completionIds = new HashSet<string>(
            _draft.Probe.CompletionAppWhitelist.AppIds ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);

        var correctionIds = new HashSet<string>(
            _draft.Probe.CorrectionAppWhitelist.AppIds ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);

        var translationIds = new HashSet<string>(
            _draft.Probe.TranslationAppWhitelist.AppIds ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);

        bool currentCompletion = completionIds.Contains(appId);
        bool currentCorrection = correctionIds.Contains(appId);
        bool currentTranslation = translationIds.Contains(appId);

        bool nextCompletion = includeCompletion ?? currentCompletion;
        bool nextCorrection = includeCorrection ?? currentCorrection;
        bool nextTranslation = includeTranslation ?? currentTranslation;

        if (nextCompletion) completionIds.Add(appId);
        else completionIds.Remove(appId);

        if (nextCorrection) correctionIds.Add(appId);
        else correctionIds.Remove(appId);

        if (nextTranslation) translationIds.Add(appId);
        else translationIds.Remove(appId);

        _draft = _draft with
        {
            Probe = _draft.Probe with
            {
                CompletionAppWhitelist = _draft.Probe.CompletionAppWhitelist with
                {
                    AppIds = completionIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
                },
                CorrectionAppWhitelist = _draft.Probe.CorrectionAppWhitelist with
                {
                    AppIds = correctionIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
                },
                TranslationAppWhitelist = _draft.Probe.TranslationAppWhitelist with
                {
                    AppIds = translationIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
                }
            }
        };

        _settings.Update(_draft, save: true);
        RebuildListFromDraft(appId);

        if (string.Equals(_editingId, appId, StringComparison.OrdinalIgnoreCase))
        {
            IncludedInCompletionWhitelistCheckBox.IsChecked = nextCompletion;
            IncludedInCorrectionWhitelistCheckBox.IsChecked = nextCorrection;
            IncludedInTranslationWhitelistCheckBox.IsChecked = nextTranslation;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private static AppCatalogEntry? FindExistingEntry(
        IEnumerable<AppCatalogEntry> entries,
        string processName,
        string? processPath)
    {
        var normalizedName = NormalizeProcessName(processName);
        var normalizedPath = NormalizeOptional(processPath);

        return entries.FirstOrDefault(x =>
            (!string.IsNullOrWhiteSpace(normalizedPath) &&
             !string.IsNullOrWhiteSpace(x.ProcessPath) &&
             string.Equals(x.ProcessPath.Trim(), normalizedPath, StringComparison.OrdinalIgnoreCase))
            ||
            string.Equals(NormalizeProcessName(x.ProcessName), normalizedName, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeProcessName(string? processName)
    {
        var s = (processName ?? string.Empty).Trim();

        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            s = s[..^4];

        return s;
    }

    private static string? NormalizeOptional(string? s)
    {
        s = (s ?? string.Empty).Trim();
        return string.IsNullOrWhiteSpace(s) ? null : s;
    }
}