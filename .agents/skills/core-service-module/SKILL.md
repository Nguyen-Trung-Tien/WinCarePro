---
name: core-service-module
description: Create or extend a core Engine/Service module in WinCare Pro with OperationResult<T>, CancellationToken, and OS safety guards.
---

# Core Service Module (Phase 0 Companion Skill)

This skill delegates to WinCare Pro's canonical playbooks:
- [wincare-module-creator](../wincare-module-creator/SKILL.md) — 7-step modular workflow (`Model -> Engine -> DI -> ViewModel -> Aura View -> i18n -> xUnit`)
- [wincare-safe-ops](../wincare-safe-ops/SKILL.md) — `SafePathGuard`, `SafeRegistryGuard`, `ProcessRunner` (`ArgumentList`), `ServiceSafetyService`, `CryptoHelper`
- [wincare-error-resilience](../wincare-error-resilience/SKILL.md) — `OperationResult<T>`, typed `ErrorCode` (`docs/16_SERVICE_CONTRACTS_AND_ERROR_CODES.md`), Zero-Silent Catch, `CrashLogger`

## Quick Checklist
1. Keep `Engines/` 100% free of WinUI 3 types.
2. Accept `CancellationToken ct = default` on all async methods.
3. Return `OperationResult` / `OperationResult<T>` with typed `ErrorCode` (no hardcoded UI error prose).
4. Register dependencies in `src/App.xaml.cs` and add xUnit tests in `WinCarePro.Tests/`.
