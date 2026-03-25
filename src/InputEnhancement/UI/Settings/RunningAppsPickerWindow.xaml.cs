using System.Diagnostics;
using System.Windows;

namespace InputEnhancement.UI.Settings;

public partial class RunningAppsPickerWindow : Window
{
    public sealed record RunningAppItem(
        string DisplayName,
        string ProcessName,
        string? ProcessPath,
        string DisplayText);

    public RunningAppItem? SelectedApp { get; private set; }

    public RunningAppsPickerWindow()
    {
        InitializeComponent();
        LoadApps();
    }

    private void LoadApps()
    {
        var currentPid = Environment.ProcessId;

        var map = new Dictionary<string, RunningAppItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == currentPid)
                    continue;

                if (p.MainWindowHandle == IntPtr.Zero)
                    continue;

                if (string.IsNullOrWhiteSpace(p.MainWindowTitle))
                    continue;

                var processName = NormalizeProcessName(p.ProcessName);
                if (string.IsNullOrWhiteSpace(processName))
                    continue;

                string? processPath = null;
                string displayName = processName;

                try
                {
                    processPath = p.MainModule?.FileName;

                    if (!string.IsNullOrWhiteSpace(processPath))
                    {
                        try
                        {
                            var fvi = FileVersionInfo.GetVersionInfo(processPath);
                            if (!string.IsNullOrWhiteSpace(fvi.FileDescription))
                                displayName = fvi.FileDescription!;
                        }
                        catch
                        {
                            // ignore
                        }
                    }
                }
                catch
                {
                    // ignore
                }

                var key = !string.IsNullOrWhiteSpace(processPath)
                    ? processPath
                    : processName;

                if (map.ContainsKey(key))
                    continue;

                map[key] = new RunningAppItem(
                    DisplayName: displayName,
                    ProcessName: processName,
                    ProcessPath: processPath,
                    DisplayText: string.IsNullOrWhiteSpace(processPath)
                        ? $"{displayName} ({processName})"
                        : $"{displayName} ({processName}) — {processPath}");
            }
            catch
            {
                // ignore broken process rows
            }
            finally
            {
                p.Dispose();
            }
        }

        AppsList.ItemsSource = map.Values
            .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void Select_Click(object sender, RoutedEventArgs e)
    {
        if (AppsList.SelectedItem is not RunningAppItem item)
            return;

        SelectedApp = item;
        DialogResult = true;
        Close();
    }

    private void AppsList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        Select_Click(sender, e);
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private static string NormalizeProcessName(string? processName)
    {
        var s = (processName ?? string.Empty).Trim();

        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            s = s[..^4];

        return s;
    }
}