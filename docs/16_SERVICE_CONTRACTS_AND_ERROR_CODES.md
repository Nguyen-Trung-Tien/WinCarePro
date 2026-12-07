# 04 — Internal Service Contract, IPC & Error Codes

> **Phase 0 Artifact** | **Architecture:** In-Process `LOCAL_EMBEDDED` + `OperationResult<T>` + `WeakReferenceMessenger`

---

## 1. Canonical Result Contract (`OperationResult` & `OperationResult<T>`)

Because WinCare Pro uses `LOCAL_EMBEDDED` topology (no separate Electron/Node or HTTP server), the UI-to-Core boundary is the **ViewModel -> Engine** interface returning `OperationResult` / `OperationResult<T>` ([OperationResult.cs](../src/Core/Models/OperationResult.cs)):

```csharp
// Existing v6.1.0 OperationResult (src/Core/Models/OperationResult.cs)
public class OperationResult
{
    public OperationStatus Status { get; set; } = OperationStatus.Success; // Success, PartialSuccess, Warning, Cancelled, Failed, RequiresElevation, RequiresRestart
    public bool IsSuccess => Status == OperationStatus.Success || Status == OperationStatus.PartialSuccess;
    public bool IsFailure => !IsSuccess;
    public string Message { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string? ErrorCode { get; set; }        // Maps 1:1 to TranslationManager i18n key
    public Exception? Exception { get; set; }
    public List<string> Warnings { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public TimeSpan Duration { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
    // Phase 2 Addition: public string? CorrelationId { get; set; }
}
```

**Rule:** Engines MUST NOT return hardcoded user-facing Vietnamese/English error sentences for UI display. Engines return a deterministic `ErrorCode` (plus optional technical `details`/`correlationId` for `CrashLogger`), and the ViewModel/UI resolves the localized message via `TranslationManager`.

---

## 2. Standardized `ERROR_CODES` Dictionary (Engine -> i18n Mapping)

| Prefix / Code | Category | Example Cause | UI i18n Key (`TranslationManager`) |
| :--- | :--- | :--- | :--- |
| `IO_PATH_BLOCKED` | File / Guard | `SafePathGuard.IsSafeToDelete` rejected path | `Err_IoPathBlocked` |
| `IO_FILE_LOCKED` | File I/O | File in use by another process (`SHARING_VIOLATION`) | `Err_IoFileLocked` |
| `IO_DISK_FULL` | File I/O | Insufficient disk space during backup/update | `Err_IoDiskFull` |
| `OS_PERM_ELEVATION_REQUIRED` | Privilege | Admin/UAC required for SFC/DISM/HKLM | `Err_OsPermElevationRequired` |
| `OS_PERM_UAC_CANCELLED` | Privilege | User declined UAC prompt (`1223`) | `Err_OsPermUacCancelled` |
| `REG_KEY_BLOCKED` | Registry | `SafeRegistryGuard` blocked root/shallow key | `Err_RegKeyBlocked` |
| `REG_BACKUP_FAILED` | Registry | Pre-mutation `.reg` backup failed (abort edit) | `Err_RegBackupFailed` |
| `SVC_PROTECTED` | Service | `ServiceSafetyService` shielded core OS service | `Err_SvcProtected` |
| `DB_LOCK_TIMEOUT` | SQLite WAL | `busy_timeout=5000` exceeded | `Err_DbLockTimeout` |
| `DB_MIGRATION_FAILED` | SQLite WAL | Schema migration error (auto-restored `.bak`) | `Err_DbMigrationFailed` |
| `VALIDATION_INVALID_INPUT` | Input | `InputSanitizer` rejected malformed host/path/arg | `Err_ValidationInvalidInput` |
| `NET_OFFLINE` | Network | No active internet route for benchmark/update | `Err_NetOffline` |
| `NET_TIMEOUT` | Network | DNS/HTTP probe timed out | `Err_NetTimeout` |
| `SEC_SIGNATURE_INVALID` | Security | `UpdateSecurityValidator` hash/signature mismatch | `Err_SecSignatureInvalid` |
| `OP_CANCELLED` | Lifecycle | Cooperative `CancellationToken` triggered by user | `Err_OpCancelled` |
| `INTERNAL_UNEXPECTED` | Fallback | Unhandled fault logged to `CrashLogger` | `Err_InternalUnexpected` |

---

## 3. Application Engines & Messaging Inventory

### Core Engines (`src/Engines/`)
- **Diagnostics:** `SystemEngine` (SFC/DISM/WU reset), `SystemSnapshotService` (health diff & snapshots)
- **Monitoring:** `NetworkEngine` (DNS/DoH, speedtest, TCP/IP reset), `ProcessService` (process list, working-set trim)
- **Optimization:** `JunkCleanerEngine` (scan & safe purge)
- **Repair:** `RegistryBackupEngine` (backup/restore), `HardwareDriverEngine` (specs & `pnputil` backup), `UninstallEngine` (app inventory & leftover sweep), `SmartFixService` (orchestrator), `SoftwareUpdaterEngine` (update scan & verified install), `UndoManagerService` (rollback)

### Cross-ViewModel Messaging (`WeakReferenceMessenger`)
- **Theme Changed:** Broadcasts `ThemeChangedMessage` -> `MainWindow` / `SettingsViewModel`
- **Language Changed:** Broadcasts `LanguageChangedMessage` -> `TranslationManager` / active views
- **Notification Added:** Broadcasts `NotificationAddedMessage` -> `NotificationViewModel` / badge counter
- **Navigation / Operation Status:** Broadcasts status updates without direct ViewModel-to-ViewModel references.
