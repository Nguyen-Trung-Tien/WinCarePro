# 06 — Page-by-Page Blueprint (`WinCare Pro v7.0.0`)

> **Phase:** Phase 0 (Docs-First) | **Scope:** 8 Active Pages + Desktop HUD Widget + Shared Dialogs (covering all 16 Capabilities)  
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

## 2. Page-by-Page Specifications (8 Pages + Shell/HUD + Dialogs)

### 1. Shell & Desktop HUD Widget (`MainWindow.xaml`, `MainPage.xaml`)
- **Layout:** Custom `AppWindowTitleBar` with live `Tabular` HUD chip (CPU/RAM), `NavigationView` (7 primary items + Notifications badge + Settings footer), `CommandPaletteOverlay` (`Ctrl+K`), System Tray icon (`<= 15 MB` minimized).
- **Desktop HUD Widget:** Floating compact Acrylic card (CPU, RAM, Net, Quick Boost CTA) with automatic solid fallback when Transparency Effects are off and timer pause when hidden.

### 2. Dashboard (`DashboardPage.xaml` / `DashboardViewModel`)
- **Capabilities:** Live Telemetry & Health Score (`AuraCircularRing`), AI WinCare Heuristic Engine diagnostics, RAM Working-Set Booster, Gaming/Power Profile Quick Boost.
- **Layout:** 8-col Hero Health Ring + `LiveChartsCore` CPU/RAM/Disk charts (paused on minimize/unloaded); 4-col AI Sentinel recommendations + 1-Click Quick Boost. Single outer scroll only (zero nested `ScrollViewer`s).

### 3. System Cleaner (`JunkPage.xaml` / `CleanerViewModel`, `JunkViewModel`)
- **Capabilities:** Deep Junk & Temp Cleaner (`SafePathGuard`), Windows Update / WinSxS Cache & Dump Sweep.
- **Layout:** Sticky `AuraPageHeader` + Scan/Clean/Cancel bar + Category summary cards + Virtualized `ListView` (`> 50` items, flat `Surface Level 1`, zero blur in rows).
- **States:** `Empty` ("System is clean"), `PartialSuccess` banner for `IO_FILE_LOCKED` skipped files.

### 4. App Manager (`UninstallPage.xaml` / `UninstallViewModel`)
- **Capabilities:** Win32 & UWP App Uninstaller, Residual File & Registry Leftover Sweep (`SafePathGuard` + `SafeRegistryGuard`).
- **Layout:** Search/filter bar (`IconCacheService` app icons) + Virtualized app list (`> 50` items) + Detail/Leftover preview drawer.

### 5. Software Updater (`UpdaterPage.xaml` / `UpdaterViewModel`)
- **Capabilities:** `winget` Package Scanner & Updater, WinCare Self-Update Validator (`UpdateSecurityValidator`).
- **Layout:** Outdated package summary + Virtualized `ListView` with version diff (`Tabular`) + Cancelable batch update progress (`ExecutionProgressBanner`).

### 6. Network Center (`NetworkPage.xaml` / `NetworkViewModel`)
- **Capabilities:** Live Bandwidth & Active Connections, DNS Benchmark, DoH Profiles & Winsock/TCP-IP Quick Rescue.
- **Layout:** Adapter KPI cards + DNS 1-click profile cards + Virtualized active connections table (`> 50` rows) + Quick Rescue UAC-guarded actions.

### 7. System Repair (`RepairPage.xaml` / `RepairViewModel`)
- **Capabilities:** SFC / DISM / Windows Update Repair (`SystemEngine`), Driver Backup (`pnputil`), Registry Backup & Undo Rollback (`UndoManagerService`).
- **Layout:** Repair action cards with explicit UAC shield badge (`ON_DEMAND_ELEVATION`) + Cancelable live output log + Undo/Backup history list.

### 8. Notifications (`NotificationPage.xaml` / `NotificationViewModel`)
- **Capabilities:** Persistent Alert Center, Audit History & Action Triggers (`DbManager` + `AuditLogService`).
- **Layout:** Severity filter pills (`All`, `Unread`, `Security`, `System`) + Virtualized notification/audit feed + Mark-all-read action.

### 9. Settings & User Guide (`SettingsPage.xaml`, `UserGuideView.xaml` / `SettingsViewModel`)
- **Capabilities:** Aura Glass Theme Studio (Dark / Light / System / High-Contrast), `vi-VN`/`en-US` i18n switcher, Startup/Service Safety controls (`ServiceSafetyService`), Diagnostics export, About & Self-Update check.
- **Dirty State Guard:** Tracks unsaved setting edits and confirms before navigation away.

### 10. Confirm, Backup & Update Dialogs (`Dialogs/`)
- **`AuraModalHelper` / `FormDialogHelper` / `ResultDialogHelper` / `UpdateDialogHelper`:** Pre-operation Registry/Driver Backup confirmation, UAC elevation explanation dialog, and SHA-256 + Authenticode update confirmation dialog.
