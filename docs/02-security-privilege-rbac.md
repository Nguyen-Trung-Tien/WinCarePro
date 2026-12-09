# 02 — Security, Privilege Separation (RBAC) & Supply Chain (`WinCare Pro v7.0.0`)

> **Phase:** Phase 0 (Docs-First) | **Privilege Model:** `ON_DEMAND_ELEVATION` | **Trust Model:** Zero-Trust Local OS Ops  
> **Companion:** [05_SECURITY_AND_SAFETY_ARCHITECTURE.md](05_SECURITY_AND_SAFETY_ARCHITECTURE.md) • [ADR-004](adr/ADR-004-on-demand-uac-elevation-and-zero-trust-os-ops.md)

---

## 1. `ON_DEMAND_ELEVATION` Privilege Separation

WinCare Pro runs its primary WinUI 3 shell under **`STANDARD_USER`** (`<requestedExecutionLevel level="asInvoker" uiAccess="false" />` in `src/app.manifest`). Full-time Administrator elevation is **strictly prohibited** to preserve Windows UIPI/drag-drop isolation and minimize attack surface.

| Execution Tier | Privilege Context | Allowed Operations |
| :--- | :--- | :--- |
| **Tier A — Standard User (Default)** | `asInvoker` (Non-Elevated) | Dashboard telemetry, AI Heuristic Diagnostics, User `%TEMP%` / browser cache scan, App inventory read, `winget` user-scope queries, SQLite WAL read/write, Settings, Notifications. |
| **Tier B — Isolated On-Demand UAC** | Elevated Subprocess (`runas` via `ProcessRunner` / UAC Worker) | `SFC /scannow`, `DISM /RestoreHealth`, WinSxS Component Store cleanup, `HKLM` Registry edits/deletions, Windows Update service reset, DNS/Winsock reset, System Service control (`sc`/`ServiceController`), Driver backup (`pnputil`). |

**Contract Rule:** When a Tier A call attempts a Tier B action without elevation, the Engine MUST return `OperationStatus.RequiresElevation` with `ErrorCode = ErrorCodes.OsPermElevationRequired` (`OS_PERM_ELEVATION_REQUIRED`). If the user declines UAC, return `ErrorCodes.OsPermUacCancelled`.

---

## 2. Native OS Safety Shields (Non-Negotiable Guards)

All OS-level mutations MUST pass through existing `Core`/`Infrastructure` shields:
1. **Filesystem (`SafePathGuard`):** Blocks root volumes (`C:\`), Windows/System32/Program Files trees, user profile roots (`Documents`, `Desktop`, `Pictures`), and **Reparse Points / Symlinks / Junctions** (prevents symlink traversal attacks).
2. **Registry (`SafeRegistryGuard` + `RegistryBackupEngine`):** Blocks Root Hives (`HKLM`, `HKCU`, `HKCR`, `HKU`, `HKCC`), enforces subkey depth $\ge 3$, and **MUST** create a `.reg` restore backup via `RegistryBackupEngine.BackupKey()` prior to any mutation/deletion.
3. **Services (`ServiceSafetyService`):** Protects 45+ critical Windows services (`RpcSs`, `DcomLaunch`, `WinDefend`, `CryptSvc`, `PlugPlay`, `LSM`, etc.). Protected services are read-only in UI and hard-blocked in Engines.
4. **CLI Execution (`ProcessRunner` + `InputSanitizer`):** Zero `cmd.exe /c "..."` concatenation. All arguments MUST pass through `ProcessStartInfo.ArgumentList` after sanitization via `InputSanitizer`.
5. **Win32 Interop:** All P/Invoke declarations MUST use source-generated `[LibraryImport]` (zero `[DllImport]`).
6. **Secrets & Sensitive Data (`CryptoHelper`):** Encrypt all sensitive tokens/settings at rest using Windows DPAPI (`ProtectedData.Protect` with `DataProtectionScope.CurrentUser`).

---

## 3. Immutable `audit_logs` Security Trail

Every destructive or privileged action (file purge, registry edit/restore, service toggle, SFC/DISM run, update install, guard block) MUST emit an **append-only** record into `audit_logs` (see [03-database-storage-schema.md](03-database-storage-schema.md)) containing:
- `id`, `timestamp_utc`, `correlation_id`, `module`, `action`, `target_sanitized`, `privilege_mode` (`STANDARD` | `ELEVATED`), `outcome` (`SUCCESS` | `BLOCKED` | `FAILED` | `CANCELLED`), `error_code`.
- **No `UPDATE` or `DELETE`** operations are permitted on `audit_logs` from application code (retention pruning only via explicit archive/vacuum policy).

---

## 4. Supply Chain, CPM & Build Hardening Policy

| Policy Item | Current Repo State (`v6.2.0`) | Target v7.0.0 Gate |
| :--- | :--- | :--- |
| **Central Package Management** | Enabled in `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`) | Enforce 100% versionless `<PackageReference>` across `src/` and `WinCarePro.Tests/`. |
| **Compiler Safety** | `TreatWarningsAsErrors=true` in `Directory.Build.props`; `Nullable=enable` in `WinCarePro.csproj` | **Phase 1 Action:** Move `<Nullable>enable</Nullable>` into `Directory.Build.props` so `WinCarePro.Tests` & all projects enforce strict nullability. |
| **NuGet Vulnerability Audit** | `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, `WarningsAsErrors=...;NU1902;NU1903;NU1904` | Maintain fail-on-moderate+ CVEs in CI and local `verify.ps1`. |
| **Auto-Update Integrity** | `UpdateSecurityValidator` verifies HTTPS allowlist, `.sha256`, and `WinVerifyTrust` Authenticode | Add signed manifest / anti-downgrade version check in v7.0.0 (`ADR-001`). |
