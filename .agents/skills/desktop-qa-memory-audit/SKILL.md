---
name: desktop-qa-memory-audit
description: Run token-efficient xUnit regression tests, memory/handle leak audits, and NuGetAudit vulnerability checks.
---

# Desktop QA & Memory Audit (Phase 0 Companion Skill)

This skill delegates to WinCare Pro's canonical QA and token-guard playbooks:
- [wincare-test-verifier](../wincare-test-verifier/SKILL.md) — Targeted `--filter` runs, `DatabaseTestCollection`, RCA
- [wincare-token-guard](../wincare-token-guard/SKILL.md) — Quiet builds (`-v q --nologo`), narrow file slicing
- [12_FILE_PERMISSION_AND_QUALITY_GATES.md](../../rules/12_FILE_PERMISSION_AND_QUALITY_GATES.md) — Unified `verify` gate

## Quick Checklist
1. Audit `Unloaded` / `Dispose()` for event handler, `DispatcherTimer`, and SkiaSharp/HICON leaks.
2. Verify `dotnet build WinCarePro.sln -c Debug -v q --nologo` yields 0 Errors, 0 Warnings.
3. Run `dotnet list WinCarePro.sln package --vulnerable --include-transitive`.
4. Run `dotnet test WinCarePro.Tests/WinCarePro.Tests.csproj -p:Platform=x64 --logger "console;verbosity=minimal"` (100% Passed).
5. Exclude `\\(bin|obj)\\` when scanning `src/` with PowerShell `Get-ChildItem -Recurse` to avoid `Microsoft.UI.Xaml` access errors and duplicate hits.
6. Note `build\publish.bat` ends with `timeout /t 3` (exits `1` under non-interactive input redirection); verify `PublishOutput\WinCarePro.exe` creation after publish.
