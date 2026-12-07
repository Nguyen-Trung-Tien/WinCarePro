# 🔐 WinCare Pro — Rule 12: File Permission Matrix & Quality Gates

> **Standard File:** `.agents/rules/12_FILE_PERMISSION_AND_QUALITY_GATES.md`  
> **Scope:** All AI Agents & Multi-IDE Assistants (`Antigravity`, `Claude Code`, `Cursor`, `GitHub Copilot`)

---

## 1. 4-Tier File Permission Matrix

AI Agents MUST strictly respect the following filesystem access tiers:

| Tier | Permission | Paths / Patterns | Mandatory Rule |
| :--- | :--- | :--- | :--- |
| **Tier 1** | **Read / Write** | `src/`, `docs/`, `WinCarePro.Tests/`, `src/Infrastructure/Localization/` | Standard development scope. Patch in-place via minimal anchors (Rule 11). |
| **Tier 2** | **Create-Only (Append-Only)** | `database/migrations/`, `docs/releases/` | NEVER modify or delete already-shipped migration blocks (`PRAGMA user_version` steps) or historical release notes. |
| **Tier 3** | **Read-Only (Explicit Request Only)** | `.agents/rules/`, `Directory.Build.props`, `Directory.Packages.props`, `.github/workflows/`, `src/app.manifest` | Do NOT alter governance rules, build/audit props, CI pipelines, or UAC manifest unless explicitly instructed by the user. |
| **Tier 4** | **Deny-All** | `.env`, `.env.local`, `*.pfx`, `*.snk`, `*.key`, `*.pem`, private signing certificates | NEVER read, write, print to logs/chat, or hardcode secrets or signing keys. |

---

## 2. Conventional Commits & Branch Hygiene

Use Conventional Commits for all repository commits:
- `feat(<scope>): ...` — New feature or module vertical slice
- `fix(<scope>): ...` — Bug fix with regression test
- `docs(<scope>): ...` — Documentation, ADRs, or `.agents/` updates
- `sec(<scope>): ...` — Security guard, DPAPI, or `NuGetAudit` hardening
- `refactor(<scope>): ...` — Internal cleanup without behavior change
- `test(<scope>): ...` — Unit/integration test additions
- `chore(<scope>): ...` — Build, packaging, or version bump

---

## 3. Unified `verify` Quality Gate

Before claiming any coding phase or PR is complete, run:

```powershell
# 1. Quiet build verification (0 Errors, 0 Warnings)
dotnet build WinCarePro.sln -c Debug -v q --nologo

# 2. Supply-chain CVE scan
dotnet list WinCarePro.sln package --vulnerable --include-transitive

# 3. i18n parity check (vi-VN <-> en-US)
.\.agents\skills\wincare-i18n-sync\scripts\verify-i18n-parity.ps1

# 4. Full xUnit test suite
dotnet test WinCarePro.Tests/WinCarePro.Tests.csproj -p:Platform=x64 --logger "console;verbosity=minimal"
```
