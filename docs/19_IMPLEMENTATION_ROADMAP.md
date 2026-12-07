# 07 — Implementation Roadmap (Phase 1 → Phase 5)

> **Phase 0 Artifact** | **Baseline:** WinCare Pro v6.1.0 (Vega) | **Detailed Phase Plans:** [docs/plans/](plans/)

---

## Roadmap Overview & Definition of Done (DoD)

| Phase | Focus Area | Measurable Definition of Done (DoD) |
| :--- | :--- | :--- |
| **Phase 1** | **Foundation, 1-Command Run, Logging, DI & DB Layer** | - `Directory.Packages.props` (CPM) + `NuGetAudit` (`NU1902;NU1903;NU1904` fail-on-moderate) active in `Directory.Build.props`.<br/>- `DbManager` enforces pre-migration `.db` backup & `busy_timeout=5000`.<br/>- `.\run.ps1` and `dotnet build -c Debug -v q --nologo` succeed with 0 warnings. |
| **Phase 2** | **Core Services, Async Workers, OS Security & Contract** | - `OperationResult` / `OperationResult<T>` carries typed `ErrorCode` + `CorrelationId` (zero hardcoded UI error strings in `Engines/`).<br/>- 100% `ProcessRunner`, `SafePathGuard`, `SafeRegistryGuard`, `ServiceSafetyService`, `CryptoHelper` compliance.<br/>- `CancellationToken` propagated through all async Engine methods. |
| **Phase 3** | **Desktop Design System, Window Shell, i18n & Shared Controls** | - Light Mode, Dark Mode, High-Contrast, and Window Inactive tokens locked in XAML resources.<br/>- Zero Emoji in product UI; `tabular-nums` on all metrics; `UISettings.AnimationsEnabled` respected.<br/>- Global shortcuts (`Ctrl+K`, `Ctrl+S`, `Ctrl+,`, `F5`, `Esc`), `DisplayArea` bounds clamping, and `vi-VN`/`en-US` 100% parity. |
| **Phase 4** | **Vertical Slices (8 Modules)** | - All 8 pages (`Dashboard`, `Cleaner`, `Network`, `Repair`, `Uninstall`, `Updates`, `Notifications`, `Settings`) implement all **5 UI States** (Skeleton, Empty, Filtered Empty, Error + `CorrelationId`, Populated + Progress/Cancel).<br/>- UI Virtualization verified on lists > 50 items; Dirty State Guard active on `SettingsPage`. |
| **Phase 5** | **Memory/Threading Audit, Security, Testing & Packaging Gate** | - `Unloaded` / `Dispose()` audit passes with zero event/SkiaSharp/HICON leaks.<br/>- Foreground RAM <= 85 MB, Tray RAM <= 15 MB, Cold Start <= 350 ms.<br/>- `dotnet list package --vulnerable --include-transitive` clean.<br/>- 100% xUnit test suite passes (`0 Failed`) + `.\publish.bat` & `.\publish_installer.bat` smoke-tested. |
