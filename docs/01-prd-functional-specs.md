# 01 — PRD & Functional Specifications (`WinCare Pro v7.0.0`)

> **Phase:** Phase 0 (Docs-First) | **Baseline:** 8 Active XAML Pages + Desktop HUD Widget | **Capabilities:** 16 Core Capabilities  
> **Companion:** [00-project-brief.md](00-project-brief.md) • [06-page-by-page-blueprint.md](06-page-by-page-blueprint.md)

---

## 1. Functional Scope: 8 Active Pages + 16 Capabilities Mapping

WinCare Pro v7.0.0 documents the **exact 8 active XAML Pages** in `src/Presentation/Views/` plus the **Desktop HUD Widget**, while mapping all **16 core functional capabilities** cleanly without fabricating non-existent pages:

| # | Active Page / Shell | ViewModel | Mapped Core Capabilities (16 Total) | Privilege Mode |
| :-: | :--- | :--- | :--- | :--- |
| **1** | **Dashboard** (`DashboardPage.xaml`) | `DashboardViewModel` | **(1) Live Telemetry & Health Score**, **(2) AI WinCare Heuristic Engine**, **(3) RAM Working-Set Booster (`EmptyWorkingSet`)**, **(4) Gaming/Power Profile Quick Boost** | `STANDARD_USER` (Power Plan opt: On-Demand UAC) |
| **2** | **System Cleaner** (`JunkPage.xaml`) | `CleanerViewModel`, `JunkViewModel` | **(5) Deep Junk & Temp Cleaner** (`SafePathGuard`), **(6) Windows Update / WinSxS Cache & Dump Sweep** | `STANDARD_USER` (System Temp/WinSxS: On-Demand UAC) |
| **3** | **App Manager** (`UninstallPage.xaml`) | `UninstallViewModel` | **(7) Win32 & UWP App Uninstaller**, **(8) Residual File & Registry Leftover Sweep** (`SafePathGuard` + `SafeRegistryGuard`) | `STANDARD_USER` / On-Demand UAC |
| **4** | **Software Updater** (`UpdaterPage.xaml`) | `UpdaterViewModel` | **(9) `winget` Package Scanner & Updater**, **(10) WinCare Self-Update Validator** (`UpdateSecurityValidator` SHA-256 + `WinVerifyTrust`) | `STANDARD_USER` / Installer UAC |
| **5** | **Network Center** (`NetworkPage.xaml`) | `NetworkViewModel` | **(11) Live Bandwidth & Active Connections**, **(12) DNS Benchmark, DoH Profiles & Winsock/TCP-IP Quick Rescue** | `STANDARD_USER` (DNS/Winsock reset: On-Demand UAC) |
| **6** | **System Repair** (`RepairPage.xaml`) | `RepairViewModel` | **(13) SFC / DISM / Windows Update Repair** (`SystemEngine`), **(14) Driver Backup (`pnputil`), Registry Backup & Undo Rollback** (`UndoManagerService`) | `ON_DEMAND_ELEVATION` (UAC required for repair/restore) |
| **7** | **Notifications** (`NotificationPage.xaml`) | `NotificationViewModel` | **(15) Persistent Alert Center, Audit History & Action Triggers** (`DbManager` + `AuditLogService`) | `STANDARD_USER` |
| **8** | **Settings & Guide** (`SettingsPage.xaml`, `UserGuideView.xaml`) | `SettingsViewModel` | **(16) Aura Glass Theme Studio, `vi-VN`/`en-US` i18n, Startup/Service Safety Controls & Diagnostics Export** | `STANDARD_USER` (Service toggle: On-Demand UAC) |
| **S** | **Shell & Desktop HUD** (`MainWindow.xaml`, `MainPage.xaml`) | `MainViewModel` / Shell | Custom TitleBar, Live HUD Telemetry Chip (`Tabular`), Command Palette (`Ctrl+K`), System Tray Minimize (`<= 15 MB`) | `STANDARD_USER` |

> *v7.0.0 Roadmap Note:* Dedicated standalone views for **Duplicate File Finder** or **Context Menu Manager** may be promoted from `RepairPage`/`JunkPage` sub-panels in Phase 4 only if explicitly scheduled.

---

## 2. Standard `OperationState` Machine

Every async operation across all 8 modules MUST follow this deterministic state machine:

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Running : User triggers RelayCommand (IsBusy = true)
    Running --> Cancelling : User clicks Cancel / Navigates away (ct.Cancel())
    Running --> RequiresElevation : Engine returns OS_PERM_ELEVATION_REQUIRED
    RequiresElevation --> Running : User approves UAC prompt
    RequiresElevation --> Failed : User cancels UAC (OS_PERM_UAC_CANCELLED)
    Running --> Success : OperationResult.IsSuccess
    Running --> PartialSuccess : Some items skipped (locked/protected)
    Running --> Failed : OperationResult.IsFailure (ErrorCode + CorrelationId)
    Cancelling --> Cancelled : OperationCanceledException caught cleanly
    Success --> Idle : finally { IsBusy = false; }
    PartialSuccess --> Idle : finally { IsBusy = false; }
    Failed --> Idle : finally { IsBusy = false; }
    Cancelled --> Idle : finally { IsBusy = false; }
```

---

## 3. Acceptance Criteria & Mandatory Edge Cases

### Global Acceptance Criteria (All 8 Pages)
- **AC-01 (5 UI States):** Every page renders `Loading` (Shimmer/Skeleton), `Empty` (`EmptyStateCard`), `Error` (`ErrorStateCard` with retry + `ErrorCode`), `Success/Content` (with `UI Virtualization` for `> 50` rows), and `Disabled/Busy` (with `Cancel` button).
- **AC-02 (Cancellation):** Navigating away or clicking `Cancel` cancels `CancellationTokenSource` within `< 200ms` and resets `IsBusy = false` inside `finally`.
- **AC-03 (i18n):** 100% of labels, tooltips, error banners, and dialogs resolve via `TranslationManager` (`vi-VN` <-> `en-US`) with zero hardcoded UI strings.

### Critical Edge Cases Matrix
| Edge Case | Expected System Behavior | Error Code / Shield |
| :--- | :--- | :--- |
| **Locked File during Junk/Leftover Clean** | Skip locked file gracefully, record count in `PartialSuccess` summary, never crash or delete parent folder. | `IO_FILE_LOCKED` + `SafePathGuard` |
| **UAC Prompt Denied / Cancelled** | Abort privileged step cleanly, keep app running in `STANDARD_USER`, show non-blocking `InfoBar` with retry option. | `OS_PERM_UAC_CANCELLED` |
| **`winget` Offline or Rate-Limited** | Fail fast with timeout (`ct`), preserve cached app list, show offline retry state (`ErrorStateCard`). | `WINGET_UNAVAILABLE` / `NET_OFFLINE` |
| **Hot-Unplugged Drive / Missing Path** | Re-validate path existence before deletion/scan; skip missing volume without throwing unhandled `IOException`. | `IO_PATH_NOT_FOUND` |
| **Protected Service or Root Registry Key** | Hard-block operation at `Core` guard layer before any Win32 call; log attempt to `audit_logs`. | `SVC_PROTECTED` / `REG_KEY_BLOCKED` |
