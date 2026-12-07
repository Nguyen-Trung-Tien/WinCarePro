# ADR-002: Async Threading, Cooperative Cancellation & Memory Lifecycle

- **Status:** Accepted (Phase 0)
- **Date:** 2026-12-07

## Context
WinUI 3 throws `COMException` (wrong thread) on off-thread `ObservableCollection` mutations, freezes if WMI/DISM/SQLite runs synchronously on `DispatcherQueue`, and leaks memory if XAML event handlers, `WeakReferenceMessenger` subscriptions, or `LiveChartsCore` Skia canvases remain attached after navigation.

## Decision
1. **UI Thread Marshaling:** 100% of UI-bound state and `ObservableCollection` updates MUST use `ViewModelBase.RunOnUI(() => { ... })`.
2. **Zero Sync-Over-Async:** `.Result`, `.Wait()`, and `async void` (outside UI event handlers) are strictly forbidden.
3. **Cooperative Cancellation & State Hygiene:** All heavy Engine methods accept `CancellationToken ct = default`, check `ct.ThrowIfCancellationRequested()`, and ViewModels reset `IsBusy = false; OperationState = OperationState.Idle;` inside `finally`.
4. **Memory & Resource Teardown:** Views detach event handlers (`-=`) and pause Skia/canvas animations in `Unloaded`; `IconCacheService` caches Win32 `HICON`s to prevent GDI handle leaks.

## Consequences
- **Positive:** Zero UI thread freezes, clean cancellation of long-running SFC/DISM/Cleaner scans, and <= 85 MB foreground / <= 15 MB tray RAM budgets.
- **Trade-off:** Slightly more boilerplate (`Unloaded` cleanup, `CancellationToken` plumbing) enforced by `.agents/rules/03_CONCURRENCY_AND_THREADING_RULES.md`.
