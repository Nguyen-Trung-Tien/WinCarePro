# 00 — Project Brief & Architectural Critique (`WinCare Pro Suite v7.0.0`)

> **Phase:** Phase 0 (Docs-First Brownfield Upgrade) | **Target Version:** `v7.0.0` (Baseline: `v6.2.0 Altair`)  
> **Repo Mode:** `BROWNFIELD_UPGRADE` | **Topology:** `LOCAL_EMBEDDED` | **Infra Mode:** `NONE`  
> **Companion Index:** [00_AI_SYMBOL_INDEX.md](00_AI_SYMBOL_INDEX.md) • [01_SYSTEM_ARCHITECTURE.md](01_SYSTEM_ARCHITECTURE.md)

---

## 1. Project Declaration & Locked Technical Stack

| Parameter | Locked v7.0.0 Specification |
| :--- | :--- |
| **Project Name** | **WinCare Pro Suite** — Windows 10/11 System Optimization, Diagnostics, Repair & Maintenance Desktop Suite |
| **REPO_MODE** | `BROWNFIELD_UPGRADE` (Non-destructive upgrade preserving 4-tier architecture, 8 active XAML views, 16 functional capabilities, `WinCarePro.Tests`, and all Native Shields) |
| **DESKTOP_TOPOLOGY** | `LOCAL_EMBEDDED` (Core/Engines + local SQLite 3 WAL + internal Background Workers + Desktop HUD Widget) |
| **DESKTOP_STACK** | `C# 13` + `.NET 10 LTS` (`net10.0-windows10.0.26100.0`) + `WinUI 3` (`Microsoft.WindowsAppSDK 2.2.0`, Self-Contained x64) + `CommunityToolkit.Mvvm 8.3.2` + `Microsoft.Data.Sqlite 10.0.9` + `LiveChartsCore.SkiaSharpView.WinUI 2.0.5` |
| **DEPENDENCY_SECURITY** | Central Package Management (`Directory.Packages.props`) + `Directory.Build.props` (`Nullable=enable` in Phase 1, `TreatWarningsAsErrors=true`, `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, fail on `NU1902;NU1903;NU1904`) |
| **AUTO_UPDATE** | Inno Setup 6 Self-Contained x64 (`WinCareProSetup.exe`) + GitHub Releases feed (`update.json` + `.sha256`) + `UpdateSecurityValidator` (SHA-256 + `WinVerifyTrust` Authenticode + anti-downgrade in v7.0.0) |
| **INFRA_MODE** | `NONE` (Zero-Docker, Zero-External Server; 1-command local run via `.\run.ps1` / `.\run.bat`) |
| **PRIVILEGE_MODE** | `ON_DEMAND_ELEVATION` (`app.manifest` declares `asInvoker`; UAC elevation isolated strictly for DISM/SFC, WinSxS, HKLM Registry, System Services) |
| **i18n** | `vi-VN` <-> `en-US` (SSOT: `src/Infrastructure/Localization/TranslationManager.Translations.cs`) |
| **UI Theme (Locked)** | **Aura Glass 2.1 (Option A Production 60/120fps + Option B Adaptive)**: `Dark Mode Elevation UI` (`#0D0F14` / `#161922`) + `Glassmorphism 2.0` + Light / High-Contrast / Window Inactive / OS Transparency & Reduce Motion fallbacks |

---

## 2. Hard Performance & Quality KPIs

| Metric | Hard Target | Measurement & Guardrail |
| :--- | :--- | :--- |
| **Background RAM (Tray / Minimized)** | $\le 15\text{ MB}$ | Working set trimming + pause 120 FPS telemetry/canvas timers on minimize |
| **Foreground RAM (Active)** | $\le 85\text{ MB}$ | UI Virtualization (`> 50` rows), `IconCacheService` HICON reuse, zero `Unloaded` leaks |
| **Cold Start Time** | $\le 350\text{ ms}$ | Lazy-init non-critical engines, `Mica` / `Acrylic` async init, zero sync-over-async on startup |
| **Idle CPU Usage** | $\le 0.3\%$ | Event-driven watchers + adaptive polling interval when Window Inactive |
| **Build & CVE Gate** | `0` Warnings, `0` High/Moderate CVEs | `TreatWarningsAsErrors=true` + `NuGetAudit` (`NU1902;NU1903;NU1904`) |
| **Test Suite** | 100% Passing (`0` Failed) | `WinCarePro.Tests` (`308` `[Fact]`/`[Theory]` attributes; ~492 runtime test cases) |

---

## 3. Repository Baseline Audit (SSOT Reconciliation)

During Phase 0 inspection of `d:\WinCare`, the following baseline discrepancies were identified and reconciled:
1. **Version & Test-Count Drift:** `AppConstants.cs`, `Directory.Build.props`, and `README.md` are at `v6.2.0 (Altair)`, while `docs/README.md` referenced `v6.0.0 (Polaris)` and `docs/00_AI_SYMBOL_INDEX.md` mixed `6.1.0` and `6.2.0`. Test counts varied across docs (`465` vs `492` runtime cases across `308` `[Fact]`/`[Theory]` attributes).
2. **8 Active XAML Views vs 16 Claimed Modules:** `src/Presentation/Views/` + `MainPage.xaml` implement **8 active pages** (`DashboardPage`, `JunkPage`, `UninstallPage`, `UpdaterPage`, `NetworkPage`, `RepairPage`, `NotificationPage`, `SettingsPage` + `UserGuideView`) plus the **Desktop HUD Widget**. All **16 functional capabilities** (including AI Diagnostics, Gaming/Power, Startup/Services, Driver Backup, Undo Rollback) operate inside these 8 pages or backend engines and are mapped explicitly in [01-prd-functional-specs.md](01-prd-functional-specs.md).
3. **`Directory.Build.props` Gap:** `<Nullable>enable</Nullable>` is currently in `src/WinCarePro.csproj` but missing from `Directory.Build.props` (scheduled for Phase 1 so `WinCarePro.Tests` and all projects inherit it uniformly).
4. **SQLite Schema Gap:** `DbManager.cs` (`user_version = 3`) uses legacy tables (`Users`, `Logs`, `Reports`, `UpdatedApps`, `Notifications`, `StateSnapshots`, `ResourceSnapshots`). v7.0.0 introduces append-only normalized tables (`audit_logs`, `scan_history`, `registry_backups`, `scheduled_tasks`, `app_settings`) + pre-migration `.db` backup + `schemaVersion` auto-recovery.

---

## 4. Architectural Critique & Trade-offs (Brownfield Risks)

| Risk Area | Current Observation in WinCare | Mitigation & Trade-off in v7.0.0 |
| :--- | :--- | :--- |
| **1. UI Thread Freeze (Disk / `winget` Scans)** | Large recursive file scans (`JunkCleanerEngine`) or `winget` subprocess calls can stall UI if `ObservableCollection` is mutated item-by-item on `DispatcherQueue`. | Stream batches off-thread, marshal `RunOnUI()` in chunks, enforce `CancellationToken` on navigation away, and virtualize lists `> 50` rows. |
| **2. Memory / Handle Leaks (`LiveChartsCore` & Composition)** | `LiveChartsCore` Skia canvases, `DispatcherTimer`, `WeakReferenceMessenger`, and Win32 `HICON` handles leak if pages are cached or `Unloaded` handlers are omitted. | Mandatory `Unloaded` detachment (`-=`), pause `LiveChartsCore` & Composition animations when minimized/inactive, and centralize HICONs in `IconCacheService`. |
| **3. `lock (_dbLock)` Contention** | Background telemetry (`ResourceSnapshots`) + foreground actions share a single `lock (_dbLock)` in `DbManager.cs`. | Keep transactions sub-millisecond inside `lock (_dbLock)`, NEVER perform file/network/Win32 I/O inside the lock, and batch telemetry writes. |
| **4. Full Admin vs `ON_DEMAND_ELEVATION`** | Running the entire GUI as Administrator violates least privilege and breaks WinUI 3 drag-drop / shell integration. | Keep `app.manifest` at `asInvoker`; isolate elevated ops (`DISM`, `SFC`, `WinSxS`, `HKLM`, System Services) behind explicit UAC elevation prompts (`OperationStatus.RequiresElevation`). |
| **5. DB Corruption on Migration / Crash** | Schema upgrades without pre-migration backup risk corrupting user history/settings on power loss or partial migration. | Take atomic `.db.bak` copy before `PRAGMA user_version` bump, run each migration step in a transaction, and add `schemaVersion` auto-recovery for `app_settings`. |
| **6. Multi-DPI & Monitor Disconnect** | Restoring saved `(X, Y)` coordinates when an external monitor is unplugged can render the window off-screen. | Validate saved bounds against `DisplayArea.FindAll()` work areas on startup; clamp/center onto primary display and respond to `XamlRoot.Changed` DPI shifts (`100%–200%`). |
