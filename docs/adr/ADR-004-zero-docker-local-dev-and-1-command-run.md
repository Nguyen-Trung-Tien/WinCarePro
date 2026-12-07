# ADR-004: Zero-Docker Local Development & 1-Command Execution

- **Status:** Accepted (Phase 0)
- **Date:** 2026-12-07

## Context
WinCare Pro is a native Windows desktop application (`LOCAL_EMBEDDED`) with no external backend API, PostgreSQL, or Redis dependency.

## Decision
1. **`INFRA_MODE = NONE` (`LOCAL_ZERO_DOCKER`):** Zero Docker containers, zero local DB servers, and zero `.env` server secrets are required to build, run, or test WinCare Pro.
2. **1-Command Developer Workflows:**
   - **Run App:** `.\run.ps1` (or `.\run.bat` / `dotnet run --project src/WinCarePro.csproj`)
   - **Quiet Build:** `dotnet build WinCarePro.sln -c Debug -v q --nologo`
   - **Test Suite:** `dotnet test WinCarePro.Tests/WinCarePro.Tests.csproj -p:Platform=x64 --logger "console;verbosity=minimal"`
   - **Package & Installer:** `.\publish.bat` and `.\publish_installer.bat`

## Consequences
- **Positive:** Instant contributor onboarding on any Windows 10/11 machine with .NET 10 SDK; zero container overhead.
- **Trade-off:** Windows-only development and CI runners (`windows-latest` with x64 target).
