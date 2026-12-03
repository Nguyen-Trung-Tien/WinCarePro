# 🔢 WinCare Pro — Version Synchronization Touchpoints Matrix

When bumping or upgrading the application version in WinCare Pro, all the following files **MUST** be updated in exact synchronization:

| No. | File Path | XML Tag / Line / Field | Example Value |
| :---: | :--- | :--- | :--- |
| **01** | `src/Core/AppConstants.cs` | `Codename`<br/>`DefaultVersionString`<br/>`DefaultAssemblyVersionString`<br/>`DefaultBuildDate` | `"Vega"`<br/>`"6.1.0"`<br/>`"6.1.0.0"`<br/>`"2026-12-03"` |
| **02** | `src/WinCarePro.csproj` & `Directory.Build.props` | `<Version>`<br/>`<AssemblyVersion>`<br/>`<FileVersion>`<br/>`<InformationalVersion>`<br/>`<Product>` | `<Version>6.1.0</Version>`<br/>`<AssemblyVersion>6.1.0.0</AssemblyVersion>`<br/>`<FileVersion>6.1.0.0</FileVersion>`<br/>`6.1.0 (Codename: Vega)`<br/>`WinCare Pro v6.1.0` |
| **03** | `src/app.manifest` | `<assemblyIdentity version="..."/>` | `version="6.1.0.0"` |
| **04** | `src/Package.appxmanifest` | `<Identity Version="..."/>` | `Version="6.1.0.0"` |
| **05** | `build/setup.iss` | `#define MyAppVersion "..."` | `#define MyAppVersion "6.1.0"` |
| **06** | `build/update.json` | `"version"`<br/>`"url"`<br/>`"downloadUrl"` | `"6.1.0"`<br/>`https://.../download/v6.1.0/WinCareProSetup.exe` |
| **07** | `WinCarePro.Tests/Core/AppVersionManagementTests.cs` | `Assert.Equal(6, Major)`<br/>`Assert.Equal("6.1.0", VersionString)` | Sync asserts with target version |
| **08** | `src/Infrastructure/Localization/TranslationManager.Translations.cs` | Version strings / badges | Register bilingual version badges |
| **09** | `CHANGELOG.md` | `## [6.1.0] - YYYY-MM-DD` | Concise version changelog section |
| **10** | `docs/releases/v<NewVersion>.md` + `RELEASE_NOTES.md` | Standalone file per version + 1 index table row | Dedicated release note (NEVER bundle full notes in `RELEASE_NOTES.md`) |
| **11** | `AGENTS.md` & `README.md` | Header badge `v6.1.0 (Vega)` | Documentation synchronization |

