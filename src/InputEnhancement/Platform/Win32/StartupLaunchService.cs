using Microsoft.Win32;
using System.Diagnostics;

namespace InputEnhancement.Platform.Win32;

public sealed class StartupLaunchService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRunValueName = "InputPilot";

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        var value = key?.GetValue(AppRunValueName) as string;
        return !string.IsNullOrWhiteSpace(value);
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
            ?? throw new InvalidOperationException("Failed to open startup registry key.");

        if (enabled)
        {
            var exePath = GetExecutablePath();
            var command = Quote(exePath);

            key.SetValue(AppRunValueName, command, RegistryValueKind.String);
        }
        else
        {
            if (key.GetValue(AppRunValueName) != null)
                key.DeleteValue(AppRunValueName, throwOnMissingValue: false);
        }
    }

    public void SyncFromSetting(bool enabled)
    {
        var actual = IsEnabled();
        if (actual == enabled)
            return;

        SetEnabled(enabled);
    }

    public bool TryReadCommand(out string command)
    {
        command = string.Empty;

        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        var value = key?.GetValue(AppRunValueName) as string;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        command = value;
        return true;
    }

    private static string GetExecutablePath()
    {
        var path = Environment.ProcessPath;

        if (!string.IsNullOrWhiteSpace(path))
            return path;

        using var process = Process.GetCurrentProcess();
        var fallback = process.MainModule?.FileName;

        if (!string.IsNullOrWhiteSpace(fallback))
            return fallback;

        throw new InvalidOperationException("Failed to determine executable path.");
    }

    private static string Quote(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        return path.StartsWith('"') && path.EndsWith('"')
            ? path
            : $"\"{path}\"";
    }
}