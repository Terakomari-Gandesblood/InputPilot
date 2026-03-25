using System.Diagnostics;
using System.Windows.Automation;

namespace InputEnhancement.Core.Probe;

/// <summary>
/// 获取当前获得焦点的应用进程信息
/// </summary>
public static class FocusedAppResolver
{
    public static bool TryGetFocusedAppInfo(out FocusedAppInfo? info)
    {
        info = null;

        try
        {
            var el = AutomationElement.FocusedElement;
            if (el == null)
                return false;

            var pidObj = el.GetCurrentPropertyValue(AutomationElement.ProcessIdProperty, true);
            if (pidObj is not int pid || pid <= 0)
                return false;

            using var process = Process.GetProcessById(pid);

            var processName = NormalizeProcessName(process.ProcessName);
            string? processPath = null;
            string displayName = processName;

            try
            {
                processPath = process.MainModule?.FileName;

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
                // 某些进程读 MainModule 可能失败，忽略
            }

            info = new FocusedAppInfo(
                ProcessId: pid,
                ProcessName: processName,
                ProcessPath: processPath,
                DisplayName: displayName);

            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string NormalizeProcessName(string? processName)
    {
        var s = (processName ?? string.Empty).Trim();

        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            s = s[..^4];

        return s;
    }
}