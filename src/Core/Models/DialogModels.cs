using System;

namespace WinCarePro.Core.Models;

public sealed record ConfirmModalOptions(
    string Title,
    string Message,
    string ConfirmText = "Confirm",
    string CancelText = "Cancel",
    bool IsDanger = false,
    string? BackupStatusText = null);

public sealed record ProgressModalOptions(
    string Title,
    string InitialStatus = "Processing...",
    bool IsIndeterminate = false,
    bool AllowCancel = true,
    bool BlockLightDismiss = true);

public sealed record DialogProgressUpdate(
    double Percent,
    string StatusText,
    string? DetailText = null);

public sealed record AlertModalOptions(
    string Title,
    string Message,
    string? ErrorCode = null,
    string? CorrelationId = null,
    string? RetryButtonText = null,
    bool? ShowRunAsAdminButton = null);

public enum AlertModalResult
{
    Closed,
    Retry,
    RunAsAdmin
}

public sealed record SuccessModalOptions(
    string Title,
    string Message,
    int? ItemsCount = null,
    long? ReclaimedBytes = null,
    TimeSpan? Duration = null,
    string? DetailLog = null);

public enum ToastSeverity
{
    Info,
    Success,
    Warning,
    Error
}

public sealed record ToastNotificationMessage(
    string Title,
    string Message,
    ToastSeverity Severity = ToastSeverity.Success,
    int DurationMs = 3500);
