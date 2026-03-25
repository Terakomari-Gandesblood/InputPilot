namespace InputEnhancement.UI.Settings;

public sealed record CredentialOptionItem(
    string Id, string DisplayText, string? ProviderId, bool IsAvailable
    );