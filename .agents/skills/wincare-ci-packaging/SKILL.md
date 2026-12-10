---
name: wincare-ci-packaging
description: >-
  Build, publish, and packaging guidelines for WinCare Pro. Covers compiling with dotnet build, running publish.bat for Self-Contained x64 distribution, building the Inno Setup installer via publish_installer.bat, versioning via AppConstants, and pre-release smoke test verification. Use whenever compiling, publishing, releasing, or verifying build outputs.
---

# 📦 WinCare Pro — Build, CI & Packaging Standards (CI & Packaging)

WinCare Pro distributes as a Self-Contained, trimmed, single-folder x64 .NET 10 desktop application packaged with an Inno Setup installer.

## 📁 Skill Assets & Helpers
- **Quiet Verification Script:** [`scripts/verify-build-quiet.ps1`](./scripts/verify-build-quiet.ps1)
- **Reference Examples:**
  - SSOT Versioning: [`examples/AppConstantsVersionExample.cs`](./examples/AppConstantsVersionExample.cs)
- **Checklists & Release Guides:**
  - Release Smoke Test Checklist: [`resources/release-smoke-test-checklist.md`](./resources/release-smoke-test-checklist.md)

---

## ⚡ 1. Build Verification

Always verify compilation using quiet mode:

```powershell
dotnet build WinCarePro.csproj -c Debug -v q --nologo
```

---

## 🚀 2. Production Deployment & Installer

1. **Self-Contained Deployment:**
   ```powershell
   .\publish.bat
   ```
2. **Inno Setup Installer Creation:**
   ```powershell
   .\publish_installer.bat
   ```

## ⚙️ 3. GitHub Actions CI/CD Invariants
- **Test Gate Before Release:** `release.yml` MUST run `WinCarePro.Tests` (`-r win-x64 -p:Platform=x64 -c Release`) before packaging or creating a GitHub Release.
- **Inno Setup PATH:** After `choco install innosetup`, append `C:\Program Files (x86)\Inno Setup 6` to `$env:GITHUB_PATH` before running `iscc build/setup.iss`.
- **Canonical Manifest Sync:** `build/scripts/update_sha256.ps1` updates `build/update.json`; `release.yml` MUST checkout with `fetch-depth: 0` when syncing `build/update.json` back to `main`.
