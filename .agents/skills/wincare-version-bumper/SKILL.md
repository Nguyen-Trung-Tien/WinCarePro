---
name: wincare-version-bumper
description: >-
  Standardized workflow and automation for upgrading and bumping the application software version across WinCare Pro. Covers atomic synchronization of AppConstants (SSOT), csproj, app.manifest, Package.appxmanifest, setup.iss, update.json, i18n version badges, and regression unit tests. Use whenever releasing a new version, bumping patch/minor/major numbers, or updating release codenames.
---

# 🔢 WinCare Pro — Software Version Bumping & Release Lifecycle (Version Bumper)

WinCare Pro mandates strict version synchronization across the desktop application, MSIX package manifests, Inno Setup installer scripts, automated update JSON feeds, per-version release notes (`docs/releases/vX.Y.Z.md`), and regression unit tests. 

Desynchronized version numbers trigger immediate xUnit test failures in `AppVersionManagementTests` and corrupt update checks.

## 📁 Skill Assets & Helpers
- **Automation Scripts:**
  - Automated Bumper: [`scripts/bump-version.ps1`](./scripts/bump-version.ps1)
  - Synchronicity Verifier: [`scripts/verify-version-sync.ps1`](./scripts/verify-version-sync.ps1)
- **Reference Examples:**
  - Dynamic SSOT Consumption: [`examples/AppVersionSyncExample.cs`](./examples/AppVersionSyncExample.cs)
- **Catalogs & Standards:**
  - 11 Touchpoints Matrix: [`resources/version-synchronization-matrix.md`](./resources/version-synchronization-matrix.md)
  - SemVer & Codename Rules: [`resources/semver-guidelines.md`](./resources/semver-guidelines.md)

---

## 🗺️ Version Synchronization Architecture

```mermaid
graph TD
    classDef ssot fill:#064e3b,stroke:#10b981,stroke-width:2px,color:#fff;
    classDef client fill:#0f172a,stroke:#3b82f6,stroke-width:2px,color:#fff;
    classDef test fill:#450a0a,stroke:#ef4444,stroke-width:2px,color:#fff;

    SSOT["Core/AppConstants.cs<br/>(Single Source of Truth)"]:::ssot

    SSOT --> C1["WinCarePro.csproj<br/>(&lt;Version&gt;, &lt;AssemblyVersion&gt;)"]:::client
    SSOT --> C2["app.manifest<br/>(&lt;assemblyIdentity&gt;)"]:::client
    SSOT --> C3["Package.appxmanifest<br/>(&lt;Identity Version&gt;)"]:::client
    SSOT --> C4["setup.iss<br/>(#define MyAppVersion)"]:::client
    SSOT --> C5["update.json<br/>(Auto-Updater feed)"]:::client
    SSOT --> C6["TranslationManager.Translations.cs<br/>(i18n Version Badges)"]:::client
    SSOT --> C7["docs/releases/vX.Y.Z.md<br/>(Per-Version Release Note + Index)"]:::client

    C1 & C2 & C3 & C4 & C5 & C7 --> T1["WinCarePro.Tests/AppVersionManagementTests.cs<br/>(Automated Guard Gate)"]:::test
```

---

## 🚀 1. Automated Version Upgrade Workflow

To upgrade the version cleanly and atomically without human error, execute:

```powershell
# Preview changes (Dry Run):
powershell -ExecutionPolicy Bypass -File .agents/skills/wincare-version-bumper/scripts/bump-version.ps1 -NewVersion "6.1.0" -Codename "Vega" -DryRun

# Execute atomic version bump:
powershell -ExecutionPolicy Bypass -File .agents/skills/wincare-version-bumper/scripts/bump-version.ps1 -NewVersion "6.1.0" -Codename "Vega"
```

The script automatically updates:
1. `Core/AppConstants.cs` (`Codename`, `DefaultVersionString`, `DefaultAssemblyVersionString`, `DefaultBuildDate`, `new Version(...)`)
2. `WinCarePro.csproj`, `Directory.Build.props`, `app.manifest`, `Package.appxmanifest`, `build/setup.iss`, `build/update.json`
3. `MainWindow.xaml` & `SettingsPage.xaml` version badges
4. `WinCarePro.Tests` (`AppVersionManagementTests.cs`, `PolarisV6UpgradeTests.cs`, `PolarisFullStackHardeningTests.cs`)
5. Invokes [`wincare-release-notes`](../wincare-release-notes/SKILL.md) (`new-release-note.ps1`) to scaffold `docs/releases/v<NewVersion>.md` and prepend its index row in `RELEASE_NOTES.md`

---

## 🔍 2. Manual Verification Gate

After bumping the version:

1. **Verify All Touchpoints:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File .agents/skills/wincare-version-bumper/scripts/verify-version-sync.ps1
   ```
2. **Execute Unit Tests:**
   ```powershell
   dotnet test WinCarePro.Tests/WinCarePro.Tests.csproj --filter "FullyQualifiedName~AppVersionManagementTests" --logger "console;verbosity=minimal"
   ```
3. **Author Per-Version Release Documentation:**
   - Populate the newly generated `docs/releases/v<NewVersion>.md` via `wincare-release-notes` — **NEVER** write multi-paragraph release notes directly into root [`RELEASE_NOTES.md`](../../RELEASE_NOTES.md) (keep it as an index table only).
   - Update `changelog` / `beta_changelog` text in `build/update.json`, the footer in `RELEASE_NOTES.md`, and the module header in `docs/00_AI_SYMBOL_INDEX.md`.
   - Ensure regression tests reference `AppConstants` SSOT properties rather than hardcoded version/codename literals.
   - Add a concise version section to [`CHANGELOG.md`](../../CHANGELOG.md).
   - Update header badges in [`AGENTS.md`](../../AGENTS.md) and [`README.md`](../../README.md).

