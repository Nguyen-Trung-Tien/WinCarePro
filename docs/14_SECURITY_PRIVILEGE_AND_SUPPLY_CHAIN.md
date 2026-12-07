# 02 — Security, Privilege Model & Supply Chain Policy

> **Phase 0 Artifact** | **Version:** v6.1.0 (Vega) | **Standard:** Zero-Trust Desktop Security

---

## 1. Local Secret & Credential Protection

- **Mandatory OS Vault:** All sensitive tokens, API keys, or encrypted user credentials MUST use Windows DPAPI via `CryptoHelper.Protect()` / `CryptoHelper.Unprotect()` ([CryptoHelper.cs](../src/Infrastructure/Security/CryptoHelper.cs)).
- **Prohibitions:** Plaintext secrets in `appsettings.json`, `settings.json`, SQLite tables, or `CrashLogger` logs are **strictly forbidden**.

---

## 2. File System, Registry, CLI & SQL Injection Armor

| Attack / Fault Vector | Mandatory WinCare Guard | Enforcement Rules |
| :--- | :--- | :--- |
| **Path Traversal / Unsafe Delete** | `SafePathGuard.IsSafeToDelete(path)` | Normalizes with `Path.GetFullPath()`, blocks root drives (`C:\`), system directories (`Windows`, `Program Files`, `System32`), user profile roots, and Reparse Points / Symlinks. |
| **Destructive Registry Edit** | `SafeRegistryGuard.IsSafeToDeleteKey(root, subKey)` + `RegistryBackupEngine` | Blocks root hives, enforces subkey depth >= 3, validates safe whitelist, and requires pre-mutation `.reg` / snapshot backup. |
| **Command Injection** | `ProcessRunner.RunAsync(exe, args, ct)` + `InputSanitizer` | Never invokes `cmd.exe /c "..."`. Passes arguments strictly via `ProcessStartInfo.ArgumentList` after `InputSanitizer` validation. |
| **Protected OS Services** | `ServiceSafetyService.IsProtectedService(name)` | Blocks stop/disable operations on 45+ critical Windows services (`RpcSs`, `DcomLaunch`, `WinDefend`, `CryptSvc`, etc.). |
| **SQL Injection** | `DbManager` Parameterized Commands | 100% `@param` binding on all SQLite queries; dynamic `ORDER BY` clauses MUST validate against a strict column whitelist. |
| **Update Payload Tampering** | `UpdateSecurityValidator` | Verifies digital signature / SHA-256 hash before launching any downloaded installer/updater. |

---

## 3. Privilege Model (`ON_DEMAND_ELEVATION`) & Auditability

- **Default Execution Level:** `src/app.manifest` declares `<requestedExecutionLevel level="asInvoker" uiAccess="false" />`. The main UI runs as `STANDARD_USER`.
- **Isolated Elevation:** Operations requiring Administrator rights (e.g., `SFC`, `DISM`, `pnputil`, `HKLM` repairs, Windows Service control) request elevation on demand and handle UAC cancellation (`ERROR_CANCELLED` / `1223`) cleanly.
- **Append-Only Audit Trail:** Sensitive operations (cleanup, registry backup/restore, service change, update install) record immutable entries in the `Logs` / `StateSnapshots` SQLite tables via `AuditLogService` and `DbManager`.

---

## 4. Supply Chain & Dependency Security Policy (Target: Phase 1)

To eliminate vulnerable transitive dependencies and version drift across `WinCarePro.csproj` and `WinCarePro.Tests.csproj`:

1. **Central Package Management (`Directory.Packages.props`):** All NuGet package versions centralized at repo root.
2. **Automated `NuGetAudit` (`Directory.Build.props`):**
   ```xml
   <PropertyGroup>
     <NuGetAudit>true</NuGetAudit>
     <NuGetAuditMode>all</NuGetAuditMode>
     <NuGetAuditLevel>moderate</NuGetAuditLevel>
     <WarningsAsErrors>$(WarningsAsErrors);NU1902;NU1903;NU1904</WarningsAsErrors>
   </PropertyGroup>
   ```
3. **Release Verify Gate:** Run `dotnet list package --vulnerable --include-transitive` before every release/PR merge.
4. **Runtime Update Strategy:** `WindowsAppSDKSelfContained=true` requires proactive WinCare Pro releases whenever `.NET 10` or `WindowsAppSDK` ships security patches (tracked via `update.json` + Inno Setup).
