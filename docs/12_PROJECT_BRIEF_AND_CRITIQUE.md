# 00 — Project Brief & Architectural Critique (`WinCare Pro Suite`)

> **Phase 0 Artifact** | **Version:** v6.1.0 (Codename: Vega) | **Repo Mode:** `BROWNFIELD_UPGRADE`  
> **Companion Reference:** [AI Symbol Index](00_AI_SYMBOL_INDEX.md) • [System Architecture](01_SYSTEM_ARCHITECTURE.md)

---

## 1. Project Declaration & Locked Stack

| Parameter | Locked Specification |
| :--- | :--- |
| **Project Name** | **WinCare Pro Suite** — Windows 10/11 System Optimization, Diagnostics, Repair & Maintenance Desktop Suite |
| **REPO_MODE** | `BROWNFIELD_UPGRADE` (Non-destructive augmentation of v6.1.0 Vega) |
| **DESKTOP_TOPOLOGY** | `LOCAL_EMBEDDED` (Core Engines + SQLite 3 WAL + Background Workers, zero external server) |
| **DESKTOP_STACK** | `C# .NET 10 LTS` (`net10.0-windows10.0.26100.0`) + `WinUI 3` (`Microsoft.WindowsAppSDK 2.2.0`, Self-Contained x64) + `CommunityToolkit.Mvvm 8.3.2` + `Microsoft.Data.Sqlite 10.0.9` + `SQLitePCLRaw.bundle_e_sqlite3 3.0.5` |
| **INFRA_MODE** | `NONE` (Single-command local execution via `.\run.ps1` / `.\run.bat` / `dotnet run --project src/WinCarePro.csproj`) |
| **PRIVILEGE_MODE** | `ON_DEMAND_ELEVATION` (`app.manifest` declares `asInvoker`; UAC elevation isolated strictly for privileged OS repair/service/registry tasks) |
| **i18n** | `vi-VN` <-> `en-US` via `TranslationManager` & `TranslationConverter` |
| **UI Theme (Locked)** | **Option A — WinCare Aura Glass:** `Dark Mode Elevation UI` + `Glassmorphism 2.0` (Obsidian `#0D0F14` / `#161922` + Light Mode + Window Inactive + High-Contrast tokens) |

---

## 2. Vision & User Personas

**Vision:** Deliver an ultra-responsive, zero-crash, security-hardened Windows 10/11 system care suite that combines real-time hardware telemetry, safe OS cleanup/repair, network diagnostics, and software lifecycle management in a native Fluent 2.0 Aura Glass desktop experience.

| Persona | Primary Goals | Key Modules Used |
| :--- | :--- | :--- |
| **Everyday Windows Maintainer** | One-click health scan, safe junk cleanup, software updates, zero accidental OS damage | `Dashboard`, `Cleaner`, `Updates`, `Notifications` |
| **Power User / Gamer** | Trim background RAM, benchmark/switch DNS (DoH), inspect active connections & processes | `Network`, `Dashboard`, `Uninstall`, `Settings` |
| **IT Technician / Troubleshooter** | Run SFC/DISM repairs, backup/restore registry hives & drivers, audit logs & snapshots | `Repair`, `SystemSnapshotService`, `Logs & Diagnostics` |

---

## 3. Scope: Current v6.1.0 Baseline vs Phase 1–5 Hardening

### Baseline Modules (8 Active Verticals)
1. **Dashboard** (`DashboardPage` / `DashboardViewModel`): Real-time CPU/RAM/Disk/GPU telemetry, Health Score, Quick Smart Fix, Resource Snapshots.
2. **System & Junk Cleaner** (`JunkPage` / `CleanerViewModel`, `JunkViewModel`): Temp, Prefetch, Logs, Dumps cleanup guarded by `SafePathGuard`.
3. **Network Center** (`NetworkPage` / `NetworkViewModel`): Adapter info, DNS benchmark & DoH profile switching, TCP/IP reset, active connections.
4. **System Repair** (`RepairPage` / `RepairViewModel`): `SFC /scannow`, `DISM`, Windows Update reset, Driver backup (`pnputil`), Registry backup & Undo rollback.
5. **App Manager / Uninstaller** (`UninstallPage` / `UninstallViewModel`): Installed app inventory, deep leftover file & registry sweep.
6. **Software Updater** (`UpdaterPage` / `UpdaterViewModel`): Outdated package detection, signature/hash validation (`UpdateSecurityValidator`), update tracking.
7. **Notifications Center** (`NotificationPage` / `NotificationViewModel`): Persistent alerts, unread filtering, action triggers.
8. **Settings & User Guide** (`SettingsPage`, `UserGuideView` / `SettingsViewModel`): Theme switching (`ThemeManager`), `vi-VN`/`en-US` language switching (`TranslationManager`), diagnostics & about/updates.

### Phase 1–5 Hardening Scope
- **Phase 1:** Central Package Management (`Directory.Packages.props`), `NuGetAudit` (`NU1902;NU1903;NU1904` fail-on-moderate), structured logging/DB migration safety, 1-command dev/verify scripts.
- **Phase 2:** Typed `AppError` / `ERROR_CODES` dictionary mapped 1:1 to i18n, strict `CancellationToken` & `OperationResult<T>` compliance, input/path/IPC hardening.
- **Phase 3:** Full Light/Dark/Window-Inactive/High-Contrast token parity, Custom TitleBar & Multi-DPI polish, 0-Emoji vector icon audit, UI Virtualization (`> 50` items), global keyboard shortcuts (`Ctrl+K`, `Ctrl+,`, `F5`, `Esc`).
- **Phase 4:** Complete 5-UI-State coverage (Skeleton, Empty, Filtered Empty, Error + `correlationId`, Populated + Progress/Cancel) and Dirty State Guards across all 8 modules.
- **Phase 5:** Memory/handle leak audit (SkiaSharp/LiveCharts, `Unloaded` detachment), security/CVE gate, 100% xUnit pass rate, Self-Contained x64 + Inno Setup verification.

---

## 4. Technical KPIs

| Metric | Target Budget |
| :--- | :--- |
| **Cold Start** | <= 350 ms (hard ceiling < 2 s) |
| **Background / Tray RAM** | <= 15 MB |
| **Foreground Active RAM** | <= 85 MB |
| **CPU Idle** | <= 0.3% |
| **UI Frame Rate** | 60–120 FPS (Zero UI Thread freeze) |
| **Unit Test Pass Rate** | 100% (465+ xUnit tests, 0 failures, 0 new warnings) |

---

## 5. Architectural Critique & Trade-offs

| Critical Desktop Risk | Root Cause in WinUI 3 / Windows | Mandatory Mitigation & Trade-off |
| :--- | :--- | :--- |
| **1. UI Thread Freeze** | Synchronous WMI, Registry, DISM/SFC, or SQLite calls on UI `DispatcherQueue`. | All Engines run async off-UI; UI mutations strictly via `ViewModelBase.RunOnUI()`; zero `.Result`/`.Wait()`; cooperative `CancellationToken`. |
| **2. Memory & Handle Leaks** | Unsubscribed `WeakReferenceMessenger` / XAML events, `LiveChartsCore` Skia canvases, uncached Win32 `HICON` handles. | Detach handlers in `Unloaded`/`Dispose()`, pause charts when navigated away, cache shell icons via `IconCacheService`. |
| **3. SQLite WAL Lock Contention** | Concurrent background telemetry writers (`ResourceSnapshots`, `Logs`) colliding with UI reads. | Single `DbManager` with `lock (_dbLock)`, `PRAGMA journal_mode=WAL`, `PRAGMA busy_timeout=5000`, zero external I/O inside `_dbLock`. |
| **4. Local DB & Secret Exposure** | SQLite `.db`/`.db-wal` files are unencrypted on disk by default. | Never store plaintext tokens/passwords in SQLite or JSON; encrypt all secrets via Windows DPAPI (`CryptoHelper`). Trade-off: avoids SQLCipher native binary bloat while protecting credentials. |
| **5. Self-Contained Runtime Staleness** | `WindowsAppSDKSelfContained=true` bundles .NET 10 & WinAppSDK DLLs; OS Windows Update does not patch them. | Enforce `NuGetAudit` in CI + `update.json` + `UpdateSecurityValidator` + Inno Setup in-app update cadence. |
| **6. UAC Privilege Escalation** | Running the entire GUI elevated increases attack surface and breaks drag-drop/shell integration. | Keep `app.manifest` at `asInvoker` (`ON_DEMAND_ELEVATION`); isolate admin-only operations into guarded elevation prompts/tasks. |
| **7. Multi-DPI & Disconnected Monitor** | Moving across 100%–200% DPI monitors or unplugging secondary displays can clip windows off-screen. | `PerMonitorV2` in `app.manifest`, safe `MinWidth`/`MinHeight`, window bounds clamping to active `DisplayArea` on startup. |
