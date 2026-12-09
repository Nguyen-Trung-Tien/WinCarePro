# ADR-004: On-Demand UAC Elevation & Zero-Trust OS Operations

- **Status:** Accepted (Phase 0 — WinCare Pro v7.0.0)
- **Context:** System maintenance tools often run permanently as Administrator, exposing the entire WinUI 3 surface to privilege escalation, breaking UIPI drag-drop, and risking accidental OS corruption.
- **Decision:**
  1. **`ON_DEMAND_ELEVATION`:** `src/app.manifest` declares `level="asInvoker"`. Standard-user tasks (Dashboard, AI Diagnostics, user Temp, App inventory, `winget` queries, Settings) run non-elevated.
  2. **Isolated UAC Subprocess:** Privileged OS operations (`SFC`, `DISM`, `WinSxS`, `HKLM` Registry, System Services, DNS/Winsock reset, Driver backup) request elevation on-demand via an isolated UAC worker/process; Engines return `OperationStatus.RequiresElevation` (`OS_PERM_ELEVATION_REQUIRED`) when un-elevated.
  3. **Zero-Trust Native Shields:** All OS mutations MUST pass `SafePathGuard` (anti-traversal, symlink/reparse-point block), `SafeRegistryGuard` + `RegistryBackupEngine.BackupKey()` (depth $\ge 3$, no root hives), `ServiceSafetyService` (45+ protected services), and `ProcessRunner` (`ArgumentList` + `InputSanitizer`, zero `cmd.exe /c`).
  4. **Error & Audit Contract:** All failures return `OperationResult<T>` with typed `ErrorCodes` mapped 1:1 to `TranslationManager` and logged to `audit_logs`.
- **Consequences:**
  - *Positive:* Minimized attack surface, zero command injection, safe rollback on registry edits, and clean WinUI 3 UX.
  - *Trade-off:* Users see a UAC prompt when triggering Tier B repairs from a standard session (mitigated by clear pre-elevation explanation dialogs).
