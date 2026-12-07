# WinCare Pro Suite — GitHub Copilot Instructions

All suggestions and edits in this repository MUST follow [AGENTS.md](../AGENTS.md) and [.agents/rules/README.md](../.agents/rules/README.md).

## Core Engineering Rules
- **Stack:** `.NET 10 LTS`, `C# 13`, `WinUI 3` (`WindowsAppSDK`), `CommunityToolkit.Mvvm`, `SQLite 3 WAL`.
- **Architecture:** `View -> ViewModel -> Engine -> Core/Infrastructure`. Never reference WinUI types inside `Engines/` or `Core/`.
- **Safety & Security:** Use `SafePathGuard`, `SafeRegistryGuard`, `ProcessRunner` (`ArgumentList`), `ServiceSafetyService`, and `CryptoHelper` (DPAPI). Never concatenate shell commands.
- **Concurrency:** Use `RunOnUI()` for UI mutations, `CancellationToken` for async work, `finally` for `IsBusy` resets, and `lock (_dbLock)` for SQLite.
- **Error Handling:** Return `OperationResult` / `OperationResult<T>` with typed `ErrorCode`; log unexpected faults to `CrashLogger`; zero empty `catch { }`.
- **i18n & UI:** Zero hardcoded UI strings (`TranslationManager.Translations.cs` `vi-VN`/`en-US`), zero Emoji in UI, `tabular-nums` on metrics, detach handlers on `Unloaded`.
- **File Permissions:** Obey the 4-Tier File Permission Matrix in [.agents/rules/12_FILE_PERMISSION_AND_QUALITY_GATES.md](../.agents/rules/12_FILE_PERMISSION_AND_QUALITY_GATES.md).
