---
name: wincare-cdn-update
description: >-
  Resilient multi-CDN application update standards for WinCare Pro. Covers
  multi-endpoint manifest fallback (GitHub Raw, jsDelivr, GitHub Releases API),
  strict host and repository path-pinning in UpdateSecurityValidator, HTTP Range
  resume (.part files) with exponential backoff, and centralized AppUpdateService
  usage. Use whenever modifying self-update, CDN endpoints, or UpdateSecurityValidator.
---

# 🌐 WinCare Pro — Resilient Multi-CDN Update Standards

## 1. Never Rely on a Single CDN Endpoint
- Always query manifest endpoints in priority order with per-attempt timeouts:
  1. `raw.githubusercontent.com` (with cache-busting query + `NoCache` headers)
  2. `cdn.jsdelivr.net` (fallback when GitHub Raw is throttled or blocked)
  3. `api.github.com/repos/.../releases/latest` (real-time fallback bypassing CDN caches)
- **Never** gate update checks behind `1.1.1.1` / `8.8.8.8` ICMP/HTTP pre-checks; let the CDN endpoints themselves determine reachability so VPN/firewall users are not falsely marked offline.

## 2. Strict Path-Pinning for Every Trusted Host
- Adding a CDN host to `UpdateSecurityValidator.AllowedReleaseHosts` **MUST** be paired with a repository path-prefix check in `IsTrustedDownloadUrl`:
  - `github.com` / `raw.githubusercontent.com` → `/nguyen-trung-tien/wincarepro/`
  - `cdn.jsdelivr.net` → `/gh/nguyen-trung-tien/wincarepro`
  - `api.github.com` → `/repos/nguyen-trung-tien/wincarepro/`
- **Never** allow a shared CDN domain (like `cdn.jsdelivr.net`) without pinning the organization/repo path.

## 3. Resumable Downloads & Mandatory Integrity
- Download installers to a `<target>.part` file and use `Range: bytes={offset}-` (`206 Partial Content`) on transient stream interruptions with exponential backoff before falling back to `mirrorUrls`.
- **Never** rename `.part` to the final `.exe` or execute an installer until `UpdateSecurityValidator.ValidatePackageForInstallation` passes SHA-256 verification.

## 4. Zero Duplication Across UI Entry Points
- All manifest fetching, mirror fallback, download resume, and hash verification MUST live in `AppUpdateService` (`IAppUpdateService`), returning `OperationResult<T>`.
- `SettingsPage.Updates.cs` and `MainWindow.ThemeUpdates.cs` MUST only subscribe to progress/status and present UI dialogs.

## 5. Multi-Source Hash Reconciliation & Authenticode Fallback
- **Never fail solely on a single stale/mistyped `update.json` hash** when authoritative sources exist:
  1. Reconcile acceptable SHA-256 digests from `{downloadUrl}.sha256`, GitHub Releases API (`assets[].digest`, `*.sha256`, `checksums.txt`), and the alternate CDN's `update.json`.
  2. If hashes still disagree (or are missing), allow installation **only** if `UpdateSecurityValidator` confirms a valid Authenticode signature from `DefaultExpectedPublisher` (`"Nguyen Trung Tien"`).
  3. **Never** allow an unsigned binary with a mismatched hash to auto-execute; delete `.part` and direct the user to the specific release tag page.
- Always generate `.sha256` and update `build/update.json` via `build/scripts/update_sha256.ps1` during release packaging to prevent manual hash typos.
