namespace WinCarePro.Core.Models;

/// <summary>
/// Messenger broadcast when user presses Ctrl+S to save settings on active page.
/// </summary>
public sealed record SaveSettingsRequestMessage();

/// <summary>
/// Messenger broadcast when user presses F5 to refresh the active module.
/// </summary>
public sealed record RefreshActivePageMessage();

/// <summary>
/// Messenger broadcast to update the compact shell background job indicator.
/// </summary>
public sealed record BackgroundJobStatusMessage(bool IsRunning, string Label, int ActiveCount = 0);

/// <summary>
/// Messenger broadcast when user presses Esc with no overlay open to cancel active background tasks.
/// </summary>
public sealed record CancelActiveOperationMessage();

/// <summary>
/// Messenger broadcast when user triggers a quick action from the Command Palette (Ctrl+K).
/// </summary>
public sealed record QuickActionRequestMessage(string ActionId);
