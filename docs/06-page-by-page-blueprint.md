# 06 — Page-by-Page Blueprint (`WinCare Pro v7.0.0`)

> **Phase:** Phase 6 (Lean Pruning & Consolidation) | **Scope:** 6 Core + 1 Settings Workspaces + Desktop HUD Widget + Shared Dialogs  
> **Companion:** [01-prd-functional-specs.md](01-prd-functional-specs.md) • [05-design-system-ui-spec.md](05-design-system-ui-spec.md)

---

## 1. Responsive Breakpoints & Universal Page Contract

| Breakpoint | Window Width | Navigation Rail | Content Grid |
| :--- | :--- | :--- | :--- |
| **Compact** | `960px – 1023px` | `Compact` (Icon-only rail `48px`) | 1-column stacked cards; compact toolbar |
| **Medium** | `1024px – 1365px` | `Expanded` (`220px`) or `Compact` | 2-column asymmetric split (`7/5`) |
| **Expanded** | `>= 1366px` | `Expanded` (`240px`) | Full 12-column asymmetric grid (`8/4`) |

**Universal Page Invariants:**
1. **5 UI States:** `Loading` (`SkeletonCardControl`), `Empty` (`EmptyStateCard`), `Error` (`ErrorStateCard`), `Content` (Virtualized if `> 50` rows), `Busy` (`ExecutionProgressBanner` + `Cancel`).
2. **Dirty State Guard:** `SettingsPage` and edit dialogs prompt confirmation before discarding unsaved changes.
3. **Cancelable Progress:** Every scan/repair/update operation binds `CancellationTokenSource` to `CancelCommand` and `Unloaded`.

---

## 2. Page-by-Page Specifications (6 + 1 Workspaces + Shell/HUD + Dialogs)

### 1. Shell & Desktop HUD Widget (`MainWindow.xaml`, `MainPage.xaml`)
- **Layout:** Custom `AppWindowTitleBar` with live `Tabular` HUD chip (CPU/RAM), `NavigationView` (6 Core Workspaces + 1 Settings & Audit Logs footer), `CommandPaletteOverlay` (`Ctrl+K` with sub-tab deep-linking), System Tray icon (`<= 15 MB` minimized via `TrimProcessMemory()`).
- **Telemetry & Conflict Control:** `TelemetryHubService` (single polling source, throttled when inactive/tray-hidden) and `SystemMaintenanceMutex` (`CONFLICT_MAINTENANCE_BUSY`).

### 2. Dashboard & Health Advisor (`DashboardPage.xaml` / `DashboardViewModel`)
- **Capabilities:** Live Telemetry & Health Score (`AuraCircularRing`), embedded `Health Advisor` diagnostics card, safe 1-Click Care (Junk/DNS, zero system-wide `EmptyWorkingSet`).

### 3. Cleanup & Disk (`CleanupDiskPage.xaml` — Lazy Tabs: `Junk Cleaner` | `Disk Analyzer` | `S.M.A.R.T`)
- **Capabilities:** Deep Junk & Temp Cleaner (`SafePathGuard`), Drive Folder Size Analyzer (`DiskAnalyzerEngine`), Physical Drive S.M.A.R.T Monitor (`SmartHealthEngine`).

### 4. Apps & Updates (`AppsUpdatesPage.xaml` — Lazy Tabs: `App Uninstaller` | `Software Updater (winget)`)
- **Capabilities:** Win32 & UWP App Uninstaller + Residual File & Registry Leftover Sweep (`SafePathGuard` + `SafeRegistryGuard` + `RegistryBackupEngine`), `winget` Package Scanner & Updater (`UpdateSecurityValidator`).

### 5. Startup & Services (`StartupServicesPage.xaml` — Lazy Tabs: `Startup Impact` | `Services`)
- **Capabilities:** Windows Startup Impact Manager (`StartupEngine`), Protected Windows Services Manager (`ServicesEngine` + `ServiceSafetyService`).

### 6. System Repair (`RepairPage.xaml` / `RepairViewModel`)
- **Capabilities:** SFC / DISM / WinSxS Cleanup (`SystemEngine`), System Restore Checkpoint, Driver Backup (`pnputil`), Registry Backup & Undo Rollback (`UndoManagerService`). Registry Cleaner UI removed.

### 7. Network & Privacy (`NetworkPrivacyPage.xaml` — Lazy Tabs: `Network & DNS` | `Defender & Privacy`)
- **Capabilities:** Live Monitor, Ping, 1-Click DNS & DoH Profiles, App Sockets & Quick Rescue (SpeedTest removed); Windows Defender Status & Privacy Telemetry Controls (`DefenderPrivacyEngine`).

### 8. Settings & Audit Logs (`SettingsPage.xaml` / `SettingsViewModel`)
- **Capabilities:** `General & Theme` (Mica Alt + Surface Elevation + Solid fallback), `Auto-Care Scheduler`, `Audit Logs` (SQLite WAL), `Updates`, `vi-VN`/`en-US` i18n switcher.

### 9. Notifications & Dialogs (`NotificationPage.xaml`, `Dialogs/`)
- **Notifications:** Accessible from TitleBar Notification Bell for transient alerts.
- **Dialogs:** `AuraModalHelper` / `FormDialogHelper` / `ResultDialogHelper` / `UpdateDialogHelper`.
