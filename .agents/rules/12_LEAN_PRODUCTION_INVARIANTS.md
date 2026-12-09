# 🎯 WinCare Pro — Rule 12: Lean Production Invariants (Phase 6+)

> **Standard File:** `.agents/rules/12_LEAN_PRODUCTION_INVARIANTS.md`  
> **Target Scope:** All AI Agents and contributors working on WinCare Pro v7.0.0+ (Sirius)  
> **Core Objective:** Preserve the **Zero Snake-Oil** Lean Production architecture established in Phase 6 — strict 6 + 1 Workspaces cap, single-writer maintenance mutex, unified telemetry polling, and zero high-risk or high-overhead bloatware.

---

## 1. 6 + 1 Workspaces Cap & Tab Lifecycle

- **Sidebar Cap:** NEVER add top-level Sidebar items beyond the **6 Core + 1 Settings Workspaces** in `MainPage.xaml`:
  1. `Dashboard & Health Advisor`
  2. `Cleanup & Disk` (`Junk Cleaner` | `Disk Analyzer` | `S.M.A.R.T`)
  3. `Apps & Updates` (`App Uninstaller` | `Software Updater (winget)`)
  4. `Startup & Services` (`Startup Impact` | `Services`)
  5. `System Repair` (`SFC` / `DISM` / `WinSxS` + `Create Restore Point`)
  6. `Network & Privacy` (`Network & DNS` | `Defender & Privacy`)
  7. `Settings & Audit Logs` (`General & Theme` | `Auto-Care Scheduler` | `Audit Logs` | `Updates`)
- **Sub-feature Placement:** Any new capability MUST live as a lazy-loaded tab inside an existing workspace, reachable via `CommandPaletteOverlay (Ctrl+K)`.
- **Tab Hygiene:** Switching away from a tab or unloading a page MUST cancel its `CancellationTokenSource` and pause/stop active animations.

---

## 2. Core Conflict Mutex (`SystemMaintenanceMutex`)

- Heavy maintenance operations (`JunkCleanerEngine`, `UninstallEngine`, `SystemEngine` SFC/DISM/WinSxS) MUST acquire `SystemMaintenanceMutex.Instance.TryAcquireAsync(...)`.
- If another heavy maintenance task is active, return `OperationResult<T>.Fail(..., ErrorCodes.ConflictMaintenanceBusy, ErrorCodes.ToI18nKey(ErrorCodes.ConflictMaintenanceBusy))` (`CONFLICT_MAINTENANCE_BUSY`).

---

## 3. Single Telemetry Poller (`TelemetryHubService`)

- All live CPU/RAM/Disk telemetry consumers (`Dashboard`, `DesktopHudWindow`) MUST subscribe to the singleton `TelemetryHubService` instead of spawning independent polling timers.
- `MainWindow` and `DesktopHudWindow` MUST notify `TelemetryHubService` of active/inactive, tray-hidden, and HUD visibility transitions so polling throttles (`1000 ms` active -> `5000 ms` inactive -> paused when tray-hidden & HUD hidden).

---

## 4. Banned High-Risk / High-Overhead Patterns

| Banned Pattern | Reason | Approved Alternative |
| :--- | :--- | :--- |
| System-wide `EmptyWorkingSet` loop over `Process.GetProcesses()` | Causes page faults and UI stutter across OS | `MainWindow.TrimProcessMemory()` for WinCare's own process on Tray minimize (`<= 15 MB`) |
| Standalone `Registry Cleaner` UI/scanner | High OS/PUP risk | Keep `SafeRegistryGuard` + `RegistryBackupEngine` strictly for `AppUninstaller` |
| `Gaming Turbo`, `Context Menu Manager`, `Duplicate File Finder`, external-server `SpeedTest` | Bloatware / heavy I/O / fragile external dependencies | Keep `Live Monitor`, `Ping`, `DNS 1-Click`, `Disk Analyzer`, `S.M.A.R.T` |
| Continuous `AmbientAuraMesh` or `Shimmer` GPU animations | Fails `CPU Idle <= 0.3%` target | `MicaBackdrop Kind="BaseAlt"` + Surface Elevation + `AuraCircularRing` with Solid fallback |
