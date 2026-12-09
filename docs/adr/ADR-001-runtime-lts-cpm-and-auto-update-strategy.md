# ADR-001: Runtime LTS, Central Package Management & Auto-Update Strategy

- **Status:** Accepted (Phase 0 — WinCare Pro v7.0.0)
- **Context:** WinCare Pro targets Windows 10/11 x64 (`LOCAL_EMBEDDED`, `INFRA_MODE=NONE`) with strict dependency security (`NuGetAudit`), zero-dependency end-user installation, and verifiable self-updates.
- **Decision:**
  1. **Runtime & Stack:** Lock `.NET 10 LTS` (`net10.0-windows10.0.26100.0`), `C# 13`, and `Windows App SDK 2.2.0` (`WinUI 3`) packaged as **Self-Contained x64** (`<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`).
  2. **CPM & Build Policy:** Enforce `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`) and `Directory.Build.props` (`TreatWarningsAsErrors=true`, `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, fail on `NU1902;NU1903;NU1904`; move `<Nullable>enable</Nullable>` into `Directory.Build.props` in Phase 1).
  3. **Auto-Update Strategy:** Retain and harden **Inno Setup 6** (`WinCareProSetup.exe`) + GitHub Releases feed (`build/update.json` + `.sha256`) + `UpdateSecurityValidator` (trusted HTTPS allowlist, SHA-256 verification, `WinVerifyTrust` Authenticode publisher check), adding anti-downgrade SemVer & manifest signature checks in v7.0.0 instead of migrating to Velopack.
- **Consequences:**
  - *Positive:* Zero external runtime prerequisites on user machines; deterministic CVE blocking at build time; preserves proven `UpdateSecurityValidator` test coverage.
  - *Trade-off:* Self-Contained x64 increases installer footprint (~70–95 MB) compared to framework-dependent or delta-only Velopack packages, accepted for 100% offline/standalone reliability.
