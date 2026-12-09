# ADR-002: Async Threading, Cancellation & Composition Memory Lifecycle

- **Status:** Accepted (Phase 0 — WinCare Pro v7.0.0)
- **Context:** Disk scans (`JunkCleanerEngine`), `winget` subprocesses, `LiveChartsCore` Skia canvases, and Composition animations can freeze the WinUI 3 UI thread or leak RAM/handles (`> 15 MB` BG / `> 85 MB` FG) if not strictly bounded.
- **Decision:**
  1. **UI Marshaling:** All `ObservableCollection` and UI property mutations MUST use `ViewModelBase.RunOnUI()`. Sync-over-async (`.Result`, `.Wait()`) and `async void` (outside XAML event handlers) are strictly forbidden.
  2. **Cancellation & State Hygiene:** Heavy async Engine methods accept `CancellationToken ct = default`, check `ct.ThrowIfCancellationRequested()`, stream results in batches, and reset `IsBusy = false` / `OperationState = Idle` inside `finally`.
  3. **Lifecycle & Handle Discipline:** Every Page/Control MUST detach event handlers (`-=`), `WeakReferenceMessenger` subscriptions, and `DispatcherTimer`s on `Unloaded`/`Dispose()`, pause `LiveChartsCore` & Composition animations when minimized/inactive, and cache Win32 `HICON`s in `IconCacheService`.
  4. **Aura Glass 2.1 Motion & Virtualization:** Lists `> 50` rows MUST use UI Virtualization with flat `Surface Elevation` (no blur in repeating rows) and obey OS `Reduce Motion` / `Transparency Effects` settings.
- **Consequences:**
  - *Positive:* Sustains `<= 15 MB` Tray RAM, `<= 85 MB` active RAM, `<= 0.3%` idle CPU, and 60–120 FPS scrolling.
  - *Trade-off:* Requires disciplined `Unloaded` cleanup and batching boilerplate in every ViewModel.
