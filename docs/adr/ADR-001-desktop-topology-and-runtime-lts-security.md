# ADR-001: Desktop Topology, .NET 10 LTS Runtime & Supply Chain Security

- **Status:** Accepted (Phase 0 — Brownfield v6.1.0 Vega)
- **Date:** 2026-12-07

## Context
WinCare Pro is a Windows 10/11 x64 system optimization, diagnostics, and repair suite. It requires direct access to Win32/WMI/Registry/Service APIs, sub-350ms cold start, <= 15 MB background tray RAM, and full offline capability.

## Decision
1. **Topology:** `LOCAL_EMBEDDED` — All Engines, background workers, and SQLite 3 WAL persistence run in-process with zero external server or Docker dependency.
2. **Runtime & Stack:** `C# .NET 10 LTS` (`net10.0-windows10.0.26100.0`) + `WinUI 3` (`Microsoft.WindowsAppSDK 2.2.0`) + `CommunityToolkit.Mvvm 8.3.2`.
3. **Distribution & Auto-Update:** Unpackaged Self-Contained x64 (`WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`) packaged via Inno Setup (`publish_installer.bat`) with signed/verified `update.json` updates (`UpdateSecurityValidator`).
4. **Supply Chain Security (Phase 1 Target):** Enforce Central Package Management (`Directory.Packages.props`) and `NuGetAudit` (`NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, fail on `NU1902;NU1903;NU1904`).

## Consequences
- **Positive:** Zero external runtime prerequisites for end users; native Windows 11 Mica Alt & PerMonitorV2 DPI; deterministic cold start.
- **Trade-off:** Self-contained bundles .NET 10 & WindowsAppSDK DLLs (~100+ MB on disk), requiring proactive WinCare Pro updates whenever upstream CVEs ship.
