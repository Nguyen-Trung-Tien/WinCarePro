# 07 — Implementation Roadmap: v7.0.0 Brownfield Upgrade (`WinCare Pro`)

> **Phase:** Phase 0 (Docs-First) | **Target Release:** `v7.0.0` | **Baseline:** `v6.2.0 (Altair)`  
> **ADRs:** [ADR-001](adr/ADR-001-runtime-lts-cpm-and-auto-update-strategy.md) • [ADR-002](adr/ADR-002-async-threading-cancellation-and-composition-memory.md) • [ADR-003](adr/ADR-003-storage-wal-append-only-migrations-and-audit-log.md) • [ADR-004](adr/ADR-004-on-demand-uac-elevation-and-zero-trust-os-ops.md)

---

## Phase Overview & Definition of Done (DoD)

| Phase | Scope | Key Deliverables | Measurable Definition of Done (DoD) |
| :--- | :--- | :--- | :--- |
| **Phase 0** *(Current)* | Architecture, Aura Glass 2.1 Theme Hardening, Security & Agent Governance | `docs/00-*..07-*`, 4 ADRs, SSOT sync, `.agents/` + IDE entrypoints | All docs & ADRs complete; **0 edits** to `src/` or `Directory.Build.props`; clean SSOT. |
| **Phase 1** | Foundation, Build Hardening & SQLite WAL v4+ | Move `<Nullable>enable</Nullable>` to `Directory.Build.props`; append-only `user_version=4` (`audit_logs`, `scan_history`, `registry_backups`, `scheduled_tasks`, `app_settings`); pre-migration `.db.bak`; `schemaVersion` auto-recovery | `dotnet build -c Debug -v q --nologo` 0 warnings/errors; `NuGetAudit` clean; DB migration & recovery tests 100% pass. |
| **Phase 2** | Core Services, Error Codes & `ON_DEMAND_ELEVATION` | Complete `WINGET_*` & `IO_PATH_NOT_FOUND` in `ErrorCodes.cs` + 1:1 `TranslationManager` keys; isolated UAC worker for Tier B ops; `AuditLogService` -> `audit_logs` | Zero hardcoded error strings in `Engines/`/`Core/`; 100% `OperationResult<T>` compliance; all security & contract tests pass. |
| **Phase 3** | Aura Glass 2.1, Adaptive Fallbacks & Shell Polish | Implement Light/Dark/Window-Inactive/High-Contrast tokens, OS Transparency & Reduce Motion fallbacks, safe multi-monitor restore, 0-Emoji audit, `> 50` row UI Virtualization | `0` double vertical scrollbars; `0` Emoji in UI; WCAG 2.1 AA contrast verified; `verify-i18n-parity.ps1` 100% pass. |
| **Phase 4** | Vertical Slices Hardening (8 Pages + HUD) | Wire 5 UI States, `Cancelable Progress`, `Dirty State Guard`, and chunked `RunOnUI()` batching across all 8 pages + HUD Widget | All 8 pages pass `OperationState` + cancellation + virtualization audits. |
| **Phase 5** | Memory/Threading Audit, Security & `v7.0.0` Release Gate | Run `desktop-qa-memory-audit`, RAM/CPU/Cold-Start profiling (`<=15MB` BG, `<=85MB` FG, `<=350ms` start, `<=0.3%` idle), `WinCareProSetup.exe` + SHA-256 + `docs/releases/v7.0.0.md` | 100% `WinCarePro.Tests` passing (`0` Failed); `NuGetAudit` 0 moderate+ CVEs; signed installer verified. |
