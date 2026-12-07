# WinCare Pro Suite — Claude Code Governance Entrypoint

This repository uses [AGENTS.md](AGENTS.md) as the Single Source of Truth (SSOT) for AI agent governance.

## Mandatory References
- **Master Directive:** [AGENTS.md](AGENTS.md)
- **Rulebooks (01–12):** [.agents/rules/README.md](.agents/rules/README.md) (including [Rule 11 — Token Economy & Precision](.agents/rules/11_AI_AGENT_EFFICIENCY_AND_PRECISION_RULES.md) and [Rule 12 — 4-Tier File Permission Matrix & Quality Gates](.agents/rules/12_FILE_PERMISSION_AND_QUALITY_GATES.md))
- **Skills Directory:** [.agents/skills/README.md](.agents/skills/README.md)
- **O(1) Symbol Lookup:** [docs/00_AI_SYMBOL_INDEX.md](docs/00_AI_SYMBOL_INDEX.md)
- **Phase 0 Specs & ADRs:** `docs/12_PROJECT_BRIEF_AND_CRITIQUE.md` – `docs/19_IMPLEMENTATION_ROADMAP.md` and `docs/adr/`

## Quick Verify Gate
```powershell
dotnet build WinCarePro.sln -c Debug -v q --nologo
dotnet test WinCarePro.Tests/WinCarePro.Tests.csproj -p:Platform=x64 --logger "console;verbosity=minimal"
```
