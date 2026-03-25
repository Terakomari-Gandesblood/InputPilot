using System.Drawing;
using System.IO;
using System.Windows.Threading;
using InputEnhancement.Core.Config;

namespace InputEnhancement.UI.Tray;

using WinForms = System.Windows.Forms;

public sealed class TrayService : IDisposable
{
    private const string AppDisplayName = "输入增强";
    private const string AppDisplayNameOn = "输入增强（已启用）";
    private const string AppDisplayNameOff = "输入增强（已关闭）";

    private readonly SettingsService _settings;
    private readonly Dispatcher _dispatcher;

    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ToolStripMenuItem _enabledItem;
    private readonly WinForms.ToolStripMenuItem _completionItem;
    private readonly WinForms.ToolStripMenuItem _correctionItem;
    private readonly WinForms.ToolStripMenuItem _translationItem;
    private readonly WinForms.ToolStripMenuItem _settingsItem;
    private readonly WinForms.ToolStripMenuItem _exitItem;

    private bool _suppressEnabledCheckedChanged;
    private bool _suppressFeatureCheckedChanged;
    private bool _disposed;

    public TrayService(
        SettingsService settings,
        Action showSettings,
        Action exitApp,
        Icon? icon = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _dispatcher = System.Windows.Application.Current.Dispatcher;

        _enabledItem = CreateCheckMenuItem("启用", OnEnabledCheckedChanged);
        _completionItem = CreateCheckMenuItem("补全", OnCompletionCheckedChanged);
        _correctionItem = CreateCheckMenuItem("纠错", OnCorrectionCheckedChanged);
        _translationItem = CreateCheckMenuItem("翻译", OnTranslationCheckedChanged);

        _settingsItem = CreateActionMenuItem("设置", () => SafeUi(showSettings));
        _exitItem = CreateActionMenuItem("退出", () => SafeUi(exitApp));

        var menu = BuildContextMenu();

        _notifyIcon = new WinForms.NotifyIcon
        {
            Visible = true,
            ContextMenuStrip = menu,
            Icon = icon ?? LoadTrayIconFromResource(),
            Text = AppDisplayName
        };

        _notifyIcon.DoubleClick += (_, __) => SafeUi(showSettings);

        SyncFromSettings(_settings.Current);
        _settings.SettingsChanged += OnSettingsChanged;
    }

    // =========================
    // 菜单创建
    // =========================

    private WinForms.ContextMenuStrip BuildContextMenu()
    {
        var menu = new WinForms.ContextMenuStrip();

        menu.Items.Add(_enabledItem);
        menu.Items.Add(_completionItem);
        menu.Items.Add(_correctionItem);
        menu.Items.Add(_translationItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_settingsItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_exitItem);

        return menu;
    }

    private static WinForms.ToolStripMenuItem CreateCheckMenuItem(
        string text,
        EventHandler onCheckedChanged)
    {
        var item = new WinForms.ToolStripMenuItem(text)
        {
            CheckOnClick = true
        };

        item.CheckedChanged += onCheckedChanged;
        return item;
    }

    private static WinForms.ToolStripMenuItem CreateActionMenuItem(
        string text,
        Action onClick)
    {
        var item = new WinForms.ToolStripMenuItem(text);
        item.Click += (_, __) => onClick();
        return item;
    }

    // =========================
    // 菜单事件
    // =========================

    private void OnEnabledCheckedChanged(object? sender, EventArgs e)
    {
        if (_suppressEnabledCheckedChanged) return;
        ToggleEnabled(_enabledItem.Checked);
    }

    private void OnCompletionCheckedChanged(object? sender, EventArgs e)
    {
        if (_suppressFeatureCheckedChanged) return;
        ToggleCompletion(_completionItem.Checked);
    }

    private void OnCorrectionCheckedChanged(object? sender, EventArgs e)
    {
        if (_suppressFeatureCheckedChanged) return;
        ToggleCorrection(_correctionItem.Checked);
    }

    private void OnTranslationCheckedChanged(object? sender, EventArgs e)
    {
        if (_suppressFeatureCheckedChanged) return;
        ToggleTranslation(_translationItem.Checked);
    }

    private void OnSettingsChanged(object? sender, AppSettings settings)
    {
        SafeUi(() => SyncFromSettings(settings));
    }

    // =========================
    // 界面状态同步
    // =========================

    private void SyncFromSettings(AppSettings settings)
    {
        _suppressEnabledCheckedChanged = true;
        _suppressFeatureCheckedChanged = true;

        try
        {
            _enabledItem.Checked = settings.General.Enabled;
            _completionItem.Checked = settings.Completion.Enabled;
            _correctionItem.Checked = settings.Correction.Enabled;
            _translationItem.Checked = settings.Translation.Enabled;

            _notifyIcon.Text = settings.General.Enabled
                ? AppDisplayNameOn
                : AppDisplayNameOff;
        }
        finally
        {
            _suppressEnabledCheckedChanged = false;
            _suppressFeatureCheckedChanged = false;
        }
    }

    // =========================
    // 设置写回
    // =========================

    private void ToggleEnabled(bool enabled)
    {
        var current = _settings.Current;

        var next = current with
        {
            General = current.General with
            {
                Enabled = enabled
            }
        };

        _settings.Update(next, save: true);
    }

    private void ToggleCompletion(bool enabled)
    {
        var current = _settings.Current;

        var next = current with
        {
            Completion = current.Completion with
            {
                Enabled = enabled
            }
        };

        _settings.Update(next, save: true);
    }

    private void ToggleCorrection(bool enabled)
    {
        var current = _settings.Current;

        var next = current with
        {
            Correction = current.Correction with
            {
                Enabled = enabled
            }
        };

        _settings.Update(next, save: true);
    }

    private void ToggleTranslation(bool enabled)
    {
        var current = _settings.Current;

        var next = current with
        {
            Translation = current.Translation with
            {
                Enabled = enabled
            }
        };

        _settings.Update(next, save: true);
    }

    // =========================
    // 托盘提示
    // =========================

    public void ShowBalloon(
        string title,
        string text,
        WinForms.ToolTipIcon icon = WinForms.ToolTipIcon.Info,
        int timeoutMs = 3000)
    {
        if (_disposed) return;

        title = TrimForBalloon(title, 63);
        text = TrimForBalloon(text, 255);

        try
        {
            _notifyIcon.BalloonTipTitle = title;
            _notifyIcon.BalloonTipText = text;
            _notifyIcon.BalloonTipIcon = icon;
            _notifyIcon.ShowBalloonTip(Math.Clamp(timeoutMs, 1000, 10000));
        }
        catch
        {
            // ignore
        }
    }

    private static string TrimForBalloon(string? text, int maxChars)
    {
        text = (text ?? string.Empty)
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Trim();

        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        if (text.Length <= maxChars)
            return text;

        return text[..maxChars] + "...";
    }

    // =========================
    // UI线程安全
    // =========================

    private void SafeUi(Action action)
    {
        if (_disposed) return;

        if (_dispatcher.CheckAccess())
            action();
        else
            _dispatcher.Invoke(action);
    }

    // =========================
    // 资源加载
    // =========================

    private static Icon LoadTrayIconFromResource()
    {
        var uri = new Uri("/Assets/pencil.ico", UriKind.Relative);

        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(uri);
            if (streamInfo?.Stream is null)
                return System.Drawing.SystemIcons.Application;

            using var sourceStream = streamInfo.Stream;
            using var memoryStream = new MemoryStream();
            sourceStream.CopyTo(memoryStream);
            memoryStream.Position = 0;

            return new Icon(memoryStream);
        }
        catch
        {
            return System.Drawing.SystemIcons.Application;
        }
    }

    // =========================
    // 释放
    // =========================

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _settings.SettingsChanged -= OnSettingsChanged;

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}