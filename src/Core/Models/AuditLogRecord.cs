namespace WinCarePro.Models;

/// <summary>
/// Immutable append-only audit log entry persisted in SQLite audit_logs.
/// </summary>
public sealed record AuditLogRecord(
    long Id,
    string TimestampUtc,
    string? CorrelationId,
    string Module,
    string Action,
    string? TargetSanitized,
    string PrivilegeMode,
    string Outcome,
    string? ErrorCode,
    string? DetailsJson
);
