# 04 — Internal Service Contracts & Error Code Taxonomy (`WinCare Pro v7.0.0`)

> **Phase:** Phase 0 (Docs-First) | **Topology:** In-Process `LOCAL_EMBEDDED` (4-Tier MVVM + `WeakReferenceMessenger`)  
> **Companion:** [src/Core/Models/OperationResult.cs](../src/Core/Models/OperationResult.cs) • [src/Core/Models/ErrorCodes.cs](../src/Core/Models/ErrorCodes.cs)

---

## 1. Canonical `OperationResult<T>` Contract

All fallible Engine and Infrastructure methods MUST return `OperationResult` or `OperationResult<T>` (never throw raw exceptions to ViewModels for expected OS/IO failures, and **NEVER** return hardcoded user-facing error prose from `Engines/` or `Core/`):

```csharp
// Existing canonical contract in src/Core/Models/OperationResult.cs:
// - OperationStatus Status (Success, PartialSuccess, Warning, Cancelled, Failed, RequiresElevation, RequiresRestart)
// - string? ErrorCode
// - string I18nKey => ErrorCodes.ToI18nKey(ErrorCode)
// - string? CorrelationId (auto-populated from CrashLogger.CurrentCorrelationId)
```

- **Rule:** `Engines/` and `Core/` populate `ErrorCode` (from `ErrorCodes`) and technical diagnostic `Details` (for `CrashLogger` / `audit_logs`).
- **Rule:** ViewModels and Views MUST resolve user-facing text exclusively via `TranslationManager.Instance.GetString(result.I18nKey)` (`vi-VN` <-> `en-US`).

---

## 2. Standardized `ERROR_CODES` Dictionary (1:1 i18n Mapping)

| Prefix | Canonical Constant (`ErrorCodes.cs`) | String Code | `TranslationManager` Key | Trigger Scenario |
| :--- | :--- | :--- | :--- | :--- |
| **`IO_*`** | `IoPathBlocked` | `IO_PATH_BLOCKED` | `Err_IoPathBlocked` | `SafePathGuard` blocked system/root/symlink path |
| **`IO_*`** | `IoFileLocked` | `IO_FILE_LOCKED` | `Err_IoFileLocked` | File in use by another process |
| **`IO_*`** | `IoDiskFull` | `IO_DISK_FULL` | `Err_IoDiskFull` | Insufficient disk space for backup/update |
| **`IO_*`** | `IoPathNotFound` *(v7.0.0)* | `IO_PATH_NOT_FOUND` | `Err_IoPathNotFound` | Drive hot-unplugged or target missing |
| **`OS_PERM_*`** | `OsPermElevationRequired` | `OS_PERM_ELEVATION_REQUIRED` | `Err_OsPermElevationRequired` | Privileged action attempted in `STANDARD_USER` |
| **`OS_PERM_*`** | `OsPermUacCancelled` | `OS_PERM_UAC_CANCELLED` | `Err_OsPermUacCancelled` | User declined UAC elevation prompt |
| **`REG_*`** | `RegKeyBlocked` | `REG_KEY_BLOCKED` | `Err_RegKeyBlocked` | `SafeRegistryGuard` blocked root/protected key |
| **`REG_*`** | `RegBackupFailed` | `REG_BACKUP_FAILED` | `Err_RegBackupFailed` | `RegistryBackupEngine` failed before mutation |
| **`SVC_*`** | `SvcProtected` | `SVC_PROTECTED` | `Err_SvcProtected` | `ServiceSafetyService` blocked protected service |
| **`DB_*`** | `DbLockTimeout` | `DB_LOCK_TIMEOUT` | `Err_DbLockTimeout` | SQLite WAL `busy_timeout` exceeded |
| **`DB_*`** | `DbMigrationFailed` | `DB_MIGRATION_FAILED` | `Err_DbMigrationFailed` | Schema migration failed (auto-restored `.db.bak`) |
| **`WINGET_*`** | `WingetUnavailable` *(v7.0.0)* | `WINGET_UNAVAILABLE` | `Err_WingetUnavailable` | `winget.exe` missing or corrupted |
| **`WINGET_*`** | `WingetExitNonZero` *(v7.0.0)* | `WINGET_EXIT_NONZERO` | `Err_WingetExitNonZero` | `winget` returned non-zero exit code |
| **`NET_*`** | `NetOffline` | `NET_OFFLINE` | `Err_NetOffline` | No active internet connectivity |
| **`NET_*`** | `NetTimeout` | `NET_TIMEOUT` | `Err_NetTimeout` | DNS/HTTP/SpeedTest request timed out |
| **`VALIDATION_*`** | `ValidationInvalidInput` | `VALIDATION_INVALID_INPUT` | `Err_ValidationInvalidInput` | `InputSanitizer` rejected unsafe/invalid input |
| **`INTERNAL_*`** | `InternalUnexpected` | `INTERNAL_UNEXPECTED` | `Err_InternalUnexpected` | Unhandled exception logged to `CrashLogger` |

---

## 3. Cross-ViewModel Messaging (`WeakReferenceMessenger`)

ViewModels MUST NOT hold direct references to other ViewModels or Views. Cross-module events use `WeakReferenceMessenger.Default` with strongly-typed messages (`NavigationRequestedMessage`, `ThemeChangedMessage`, `LanguageChangedMessage`, `OperationCompletedMessage`, `TelemetryTickMessage`), and every recipient MUST unregister on `Unloaded` / `Dispose()`.
