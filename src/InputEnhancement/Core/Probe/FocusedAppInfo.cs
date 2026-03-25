namespace InputEnhancement.Core.Probe;

public sealed record FocusedAppInfo(
    int ProcessId,
    string ProcessName,
    string? ProcessPath,
    string DisplayName);