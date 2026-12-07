# 06 — Page-by-Page Blueprint

> **Phase 0 Artifact** | **Scope:** All 8 Modules + Shell + Dialogs | **Breakpoints:** Compact (`< 1000px`), Medium (`1000–1360px`), Expanded (`> 1360px`)

---

## 1. Shell (`MainWindow` / `MainPage`)
- **Route / VM:** Root Shell + `NavigationView` (`PaneDisplayMode`: `LeftCompact` on Compact, `Left` on Medium/Expanded).
- **Controls:** Custom TitleBar (Drag region + Search `Ctrl+K` trigger), `NavigationView`, `Frame` with `EntranceNavigationTransitionInfo` (`FromVerticalOffset=24`), global `InfoBar` host.
- **Edge Cases:** Single-instance activation brings existing window to foreground; window bounds clamped to active `DisplayArea`.

---

## 2. Module Blueprints & Mandatory 5 UI States

Every page below MUST implement all **5 UI States**:
1. **Loading Skeleton:** Shimmer/skeleton placeholders matching real card/row geometry.
2. **Empty State:** Vector `IconBadge` + localized explanation + primary CTA.
3. **Filtered Empty State:** Distinct message + one-click **Reset Filters** button.
4. **Error State:** Localized `ERROR_CODES` message + **Copy `CorrelationId`** button + **Retry** CTA.
5. **Populated + Background Progress:** Non-blocking progress bar/ring + **Cancel** button (`CancellationToken`).

| Page & ViewModel | Responsive Layout (Compact / Medium / Expanded) | Key Controls | Popups & Edge Cases |
| :--- | :--- | :--- | :--- |
| **DashboardPage**<br/>(`DashboardViewModel`) | **Compact:** Stacked 1-col.<br/>**Medium/Expanded:** `2fr : 1fr` Hero (Health Ring Gauge + LiveCharts CPU/RAM/Disk/GPU) + `1.4fr : 1fr : 1fr` Quick Actions. | Circular Ring Gauges, LiveCharts2 Skia, `IconBadge`, `SmartFix` CTA. | Pause Skia chart rendering on `Unloaded`; fallback `"N/A"` if WMI/PerfCounter fails. |
| **JunkPage**<br/>(`CleanerViewModel`, `JunkViewModel`) | **Compact:** Category chips + list.<br/>**Medium/Expanded:** Left category filter (`280px`) + Right virtualized `ListView` (`*`). | Category checkboxes, virtualized file list, reclaimable bytes (`tabular-nums`), Clean CTA. | `ConfirmDialog` before delete; `SafePathGuard` blocks unsafe paths; skip locked files (`IO_FILE_LOCKED`). |
| **NetworkPage**<br/>(`NetworkViewModel`) | **Compact:** Stacked cards.<br/>**Medium/Expanded:** Top Adapter/Speed summary + Split DNS Benchmark & Active Connections virtualized table. | Adapter selector, DNS/DoH cards, SpeedTest gauge, `netsh` Reset CTA. | `NET_OFFLINE` Error State with Retry; `InputSanitizer` inline validation on custom DNS IP. |
| **RepairPage**<br/>(`RepairViewModel`) | **Compact:** 1-col tool cards.<br/>**Medium/Expanded:** 2-col tool grid (SFC, DISM, WU Reset, Driver Backup) + Live Console/Progress drawer. | Tool cards with `IconBadge`, Backup/Restore Registry panel, Cancelable progress. | `ON_DEMAND_ELEVATION` prompt; UAC cancel (`OS_PERM_UAC_CANCELLED`); mandatory `.reg` backup before edit. |
| **UninstallPage**<br/>(`UninstallViewModel`) | **Compact:** Search + list.<br/>**Medium/Expanded:** Top Search/Filter bar + virtualized App list + Right Detail/Residual Sweep pane. | Search box, virtualized `ListView` with `IconCacheService` icons, Deep Clean CTA. | Filtered Empty State with **Reset Filters**; `ConfirmDialog` before residual file/registry sweep. |
| **UpdaterPage**<br/>(`UpdaterViewModel`) | **Compact:** List.<br/>**Medium/Expanded:** Summary header (Available/Up-to-date counts) + virtualized Package list + Update All CTA. | Package rows, version diff (`tabular-nums`), Download/Verify progress + Cancel. | `SEC_SIGNATURE_INVALID` aborts install; offline mode shows cached `UpdatedApps` history. |
| **NotificationPage**<br/>(`NotificationViewModel`) | **Compact/Expanded:** Filter tabs (All / Unread) + virtualized notification feed. | FilterSegmented, Mark All Read, Clear CTA, `InfoBar` severity badges. | Synced via `WeakReferenceMessenger` + `DbManager` (`lock (_dbLock)`). |
| **SettingsPage & UserGuideView**<br/>(`SettingsViewModel`) | **Compact:** Single-col sections.<br/>**Medium/Expanded:** Left settings nav/sections + Right About/Diagnostics/Logs summary. | Theme selector, `vi-VN`/`en-US` toggle, Tray toggle, Export Logs, Check Updates. | **Dirty State Guard** prompts save/discard if navigating away with unsaved profile edits; corrupt JSON auto-restores defaults. |
