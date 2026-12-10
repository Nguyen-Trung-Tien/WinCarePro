using System.Collections.Generic;

namespace WinCarePro.Core.Models;

/// <summary>
/// Single source of truth for deterministic error codes across WinCare Pro Core and Engines.
/// Every code maps 1:1 to a localized TranslationManager key (Err_*).
/// </summary>
public static class ErrorCodes
{
    public const string IoPathBlocked = "IO_PATH_BLOCKED";
    public const string IoFileLocked = "IO_FILE_LOCKED";
    public const string IoDiskFull = "IO_DISK_FULL";
    public const string IoPathNotFound = "IO_PATH_NOT_FOUND";
    public const string OsPermElevationRequired = "OS_PERM_ELEVATION_REQUIRED";
    public const string OsPermUacCancelled = "OS_PERM_UAC_CANCELLED";
    public const string RegKeyBlocked = "REG_KEY_BLOCKED";
    public const string RegBackupFailed = "REG_BACKUP_FAILED";
    public const string SvcProtected = "SVC_PROTECTED";
    public const string DbLockTimeout = "DB_LOCK_TIMEOUT";
    public const string DbMigrationFailed = "DB_MIGRATION_FAILED";
    public const string WingetUnavailable = "WINGET_UNAVAILABLE";
    public const string WingetExitNonZero = "WINGET_EXIT_NON_ZERO";
    public const string ValidationInvalidInput = "VALIDATION_INVALID_INPUT";
    public const string NetOffline = "NET_OFFLINE";
    public const string NetTimeout = "NET_TIMEOUT";
    public const string SecSignatureInvalid = "SEC_SIGNATURE_INVALID";
    public const string OpCancelled = "OP_CANCELLED";
    public const string ConflictMaintenanceBusy = "CONFLICT_MAINTENANCE_BUSY";
    public const string SmartUnsupported = "SMART_UNSUPPORTED";
    public const string InternalUnexpected = "INTERNAL_UNEXPECTED";

    private static readonly IReadOnlyDictionary<string, string> I18nKeyMap = new Dictionary<string, string>(System.StringComparer.Ordinal)
    {
        [IoPathBlocked] = "Err_IoPathBlocked",
        [IoFileLocked] = "Err_IoFileLocked",
        [IoDiskFull] = "Err_IoDiskFull",
        [IoPathNotFound] = "Err_IoPathNotFound",
        [OsPermElevationRequired] = "Err_OsPermElevationRequired",
        [OsPermUacCancelled] = "Err_OsPermUacCancelled",
        [RegKeyBlocked] = "Err_RegKeyBlocked",
        [RegBackupFailed] = "Err_RegBackupFailed",
        [SvcProtected] = "Err_SvcProtected",
        [DbLockTimeout] = "Err_DbLockTimeout",
        [DbMigrationFailed] = "Err_DbMigrationFailed",
        [WingetUnavailable] = "Err_WingetUnavailable",
        [WingetExitNonZero] = "Err_WingetExitNonZero",
        [ValidationInvalidInput] = "Err_ValidationInvalidInput",
        [NetOffline] = "Err_NetOffline",
        [NetTimeout] = "Err_NetTimeout",
        [SecSignatureInvalid] = "Err_SecSignatureInvalid",
        [OpCancelled] = "Err_OpCancelled",
        [ConflictMaintenanceBusy] = "Err_ConflictMaintenanceBusy",
        [SmartUnsupported] = "Err_SmartUnsupported",
        [InternalUnexpected] = "Err_InternalUnexpected",
    };

    /// <summary>
    /// All canonical error codes defined in the dictionary.
    /// </summary>
    public static IEnumerable<string> All => I18nKeyMap.Keys;

    /// <summary>
    /// Returns true if the supplied code is a registered canonical error code.
    /// </summary>
    public static bool IsKnownCode(string? errorCode)
        => !string.IsNullOrWhiteSpace(errorCode) && I18nKeyMap.ContainsKey(errorCode);

    /// <summary>
    /// Resolves a canonical error code to its TranslationManager i18n key.
    /// </summary>
    public static string ToI18nKey(string? errorCode)
    {
        if (!string.IsNullOrWhiteSpace(errorCode) && I18nKeyMap.TryGetValue(errorCode, out string? key))
        {
            return key;
        }
        return "Err_InternalUnexpected";
    }
}
