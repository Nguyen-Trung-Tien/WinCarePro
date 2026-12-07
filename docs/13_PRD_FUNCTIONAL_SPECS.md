# 01 — Product Requirements & Functional Specifications

> **Phase 0 Artifact** | **Version:** v6.1.0 (Vega) | **Scope:** 8 Core Modules + Non-Functional Requirements

---

## 1. Functional Requirements by Module

### 1.1 Dashboard (`DashboardPage` / `DashboardViewModel`)
- **User Flow:** App launches -> displays live CPU, RAM, Disk, GPU ring gauges + System Health Score + Quick Smart Fix CTA -> records periodic `ResourceSnapshots` to SQLite.
- **Acceptance Criteria:**
  - Telemetry metrics update smoothly with `Typography.NumeralAlignment="Tabular"` and zero UI thread blocking.
  - Health score reflects real-time hardware/storage/update diagnostics (no mocked values).
  - Clicking **Smart Fix** triggers `SmartFixService` with live progress and a working **Cancel** button (`CancellationToken`).
- **Edge Cases:** WMI/PerformanceCounter unavailable -> graceful fallback to `"N/A"` with `CrashLogger.LogError` warning, no crash.

### 1.2 System & Junk Cleaner (`JunkPage` / `CleanerViewModel`, `JunkViewModel`)
- **User Flow:** Select scan categories (Temp, Prefetch, Logs, Dumps, Browser Cache) -> Scan -> Review grouped items & reclaimable size -> Clean with `ConfirmDialog`.
- **Acceptance Criteria:**
  - Every deletion path MUST pass `SafePathGuard.IsSafeToDelete(path)` (blocks root drives, `C:\Windows`, user personal folders, and symlinks/reparse points).
  - Virtualized list (`ItemsRepeater` / `ListView`) handles > 5,000 scanned items at 60fps.
- **Edge Cases:** File locked by another process (`IOException` / `SHARING_VIOLATION`) -> skip locked file, record in summary as skipped with `IO_FILE_LOCKED` code, continue remaining items.

### 1.3 Network Center (`NetworkPage` / `NetworkViewModel`)
- **User Flow:** View active adapters & IP/DNS -> Run DNS benchmark / Speed test -> Apply DoH profile or reset TCP/IP/Winsock stack -> Inspect active connections.
- **Acceptance Criteria:**
  - All CLI invocations (`netsh`, `ipconfig`, `ping`) execute exclusively via `ProcessRunner.RunAsync` with `ArgumentList` (zero `cmd.exe /c`).
  - User-supplied DNS/host inputs pass `InputSanitizer` before execution.
- **Edge Cases:** No internet connectivity -> return `NET_OFFLINE` error code with Retry CTA; local adapter inspection remains functional.

### 1.4 System Repair (`RepairPage` / `RepairViewModel`)
- **User Flow:** Select repair tool (`SFC /scannow`, `DISM`, Windows Update Reset, Driver Backup, Registry Backup/Undo) -> Confirm -> Stream progress -> View result & rollback option.
- **Acceptance Criteria:**
  - Registry edits/deletions MUST pass `SafeRegistryGuard.IsSafeToDeleteKey()` (subkey depth >= 3, no root hives) and create a backup via `RegistryBackupEngine` first.
  - Service operations MUST check `ServiceSafetyService.IsProtectedService()` (45+ critical services shielded).
  - Driver backups use `pnputil.exe` / `dism.exe` via `ProcessRunner`.
- **Edge Cases:** Standard user triggers elevated repair -> `ON_DEMAND_ELEVATION` prompt or clear `OS_PERM_ELEVATION_REQUIRED` guidance; UAC cancel handled gracefully without crash.

### 1.5 App Manager / Uninstaller (`UninstallPage` / `UninstallViewModel`)
- **User Flow:** Load installed Win32/UWP apps with cached shell icons (`IconCacheService`) -> Filter/Search -> Uninstall -> Optional Deep Residual Sweep (files + registry).
- **Acceptance Criteria:**
  - Residual sweep paths/keys pass `SafePathGuard` and `SafeRegistryGuard`.
  - Icons cached in memory/disk to prevent GDI `HICON` leaks.
- **Edge Cases:** Filter yields 0 results -> display **Filtered Empty State** with one-click **Reset Filters** CTA.

### 1.6 Software Updater (`UpdaterPage` / `UpdaterViewModel`)
- **User Flow:** Scan installed packages against update catalog -> Select updates -> Download & verify integrity (`UpdateSecurityValidator`) -> Install -> Log to `UpdatedApps`.
- **Acceptance Criteria:**
  - Downloaded payloads MUST pass signature/hash verification before execution.
  - Progress bar includes cooperative **Cancel**.
- **Edge Cases:** Checksum/signature mismatch -> abort immediately with `SEC_SIGNATURE_INVALID` and log to `CrashLogger`.

### 1.7 Notifications Center (`NotificationPage` / `NotificationViewModel`)
- **User Flow:** View persisted notifications from `Notifications` table -> Filter (All / Unread) -> Mark read / Clear.
- **Acceptance Criteria:**
  - Synchronized via `WeakReferenceMessenger` and `DbManager` (`lock (_dbLock)`).

### 1.8 Settings & User Guide (`SettingsPage`, `UserGuideView` / `SettingsViewModel`)
- **User Flow:** Toggle Theme (Dark / Light / System), Language (`vi-VN` / `en-US`), Startup/Tray preferences, View Logs/Diagnostics & About/Updates.
- **Acceptance Criteria:**
  - Language and theme changes apply dynamically at runtime with zero restart required.
  - Dirty State Guard warns if user navigates away with unsaved profile changes.

---

## 2. Shared Operation State Machine

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Preparing: Start Command (IsBusy = true)
    Preparing --> Running: Privileges & Pre-flight OK
    Preparing --> Failed: Pre-flight / Elevation Failed
    Running --> Cancelling: User clicks Cancel (cts.Cancel())
    Running --> Completed: OperationResult.Ok()
    Running --> Failed: OperationResult.Fail() / Exception
    Cancelling --> Idle: finally { IsBusy = false; }
    Completed --> Idle: finally { IsBusy = false; }
    Failed --> Idle: finally { IsBusy = false; }
```

---

## 3. Non-Functional Requirements (NFRs)

- **Performance & Memory:** Cold start <= 350 ms; Foreground RAM <= 85 MB; Background/Tray RAM <= 15 MB; CPU Idle <= 0.3%.
- **Offline Resilience:** All core diagnostics, cleaning, local snapshots, and SQLite history work 100% offline.
- **Multi-DPI:** `PerMonitorV2` awareness across `100%`, `125%`, `150%`, `200%` scaling with crisp vector icons (`0 Emoji`) and `tabular-nums`.
- **Accessibility (WCAG 2.1 AA):** Full keyboard navigation (`Tab`, `Ctrl+K`, `Ctrl+,`, `F5`, `Esc`), >= 4.5:1 text contrast, and `AutomationProperties.Name` on interactive controls.
