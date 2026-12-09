# Changelog

All notable changes to **WinCare Pro** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [7.0.0] - 2026-12-09 (Sirius — Phase 5 Hardening & Clean Architecture Release)

### Added & Hardened
- **Reflection & Architecture Contract Tests:** Added `WinCarePro.Tests/Regression/ArchitectureContractTests.cs` (5 tests) enforcing zero WinUI references in `Core`/`Engines` via Reflection + source scan, zero `DbManager`/`ProcessRunner` calls in `Views`, 100% `ErrorCodes` parity in `vi-VN` & `en-US` with zero orphans, 100% `[LibraryImport]` (0 `[DllImport]`), zero empty `catch { }`, and zero non-event `async void`.
- **100% Clean 4-Tier Boundary Refactor:** Removed all WinUI types (`Brush`, `Visibility`, `ImageSource`) from 11 `src/Core/Models/` files in favor of hex/bool DTOs + XAML `HexToBrushConverter` / `IconPathToImageSourceConverter`; moved `IDialogService` to `src/Presentation/Services/`; moved `Animation3DHelper`, `AnimationHelper`, `UiLoadingHelper` to `WinCarePro.Presentation.Helpers`; routed all `Views` `DbManager` calls through `AuditLogService`, `NotificationService`, and `SettingsService`.
- **Zero-Silent Catch & Threading Hygiene:** Replaced >30 empty `catch { }` blocks with `CrashLogger.LogException` or intentional cancellation/disposal handling; removed unused `[Obsolete]` sync-over-async methods in `RegistryBackupEngine.cs`; converted `MainWindow.PerformAppExit` to `SafeAsyncExtensions.RunSafeAsync`.
- **Verification & Release Gate:** Verified `505/505` xUnit tests passing with `0` warnings and `0` errors.

## [6.2.0] - 2026-12-07 (Altair — Phase 5 Hardening, Audit & Stability Release)

### Added & Hardened
- **Phase 5 Audit & Boundary Guard:** Added `Phase5AuditAndHardeningTests.cs` enforcing Engine/View boundary rules, zero UI/VM sync-over-async, `[LibraryImport]` only, zero emoji surrogates, zero hardcoded secrets, `SubclassWindow()` min-bounds + `SingleInstanceMutexName`, and append-only `DbManager` `PRAGMA user_version` migrations.
- **UI & Documentation Hygiene:** Removed nested `ScrollViewer` in `DashboardPage.xaml` (`RecommendationsCard`); updated `README.md` with 1-step `.\run.ps1`, `.\verify.ps1`, `.\publish.bat` commands and verified `492/492` xUnit suite.

## [6.1.0] - 2026-12-03 (Vega — Unified Aura UI, GPU Motion & Clean Architecture)

### Added & Upgraded
- **Unified Aura Component & Theme Parity:** Đồng bộ `AuraPageHeader` cho toàn bộ 8/8 trang chức năng (`Dashboard`, `JunkCleaner`, `Uninstall`, `Updater`, `Network`, `Repair`, `Notifications`, `Settings`), bổ sung bộ semantic `AuraAccent*` & `AuraBadge*` trong `Fluent2DesignTokens.xaml` cho cả `Default` (Dark), `Light` và `HighContrast`, loại bỏ >100 mã màu Hex hardcode trong XAML.
- **Unified GPU Composition Motion (`FluidAnimationHelper`):** Kích hoạt hiệu ứng nâng thẻ `-3px` (`Translation.Y`, `150ms`), phục hồi lò xo `PointerCanceled`/`PointerExited`, giải phóng sự kiện `Unloaded` chống rò rỉ bộ nhớ, hiện thực hóa GPU Composition cho `ApplyShimmerEffect`, `ApplyPulseGlow`, `ApplySlideAndFadeOut`, `AnimateFloatingDeck`, và phủ đồng bộ lên toàn bộ giao diện.
- **MVVM & Clean Naming Normalization:** Đổi tên chuẩn hóa `SystemSnapshotService.cs`, `SmartFixService.cs`, `UndoManagerService.cs`; kết nối `SettingsViewModel` vào `SettingsPage` và tách mới `NotificationViewModel` cho `NotificationPage`.

### Security & Resilience
- **Safety Guards Integration:** Kết nối `SafePreflightGuard` vào `SystemEngine`/`RepairViewModel`, `SafeFileRecycler` vào `JunkCleanerEngine`, `SafeAsyncExtensions` cho các `async void` UI handlers, và chuẩn hóa `ShellLauncher` cho `rstrui.exe`/`mailto:`.
- **Zero-Silent Catch:** Loại bỏ các khối `catch { }` rỗng tại tầng `Core`, `Engines`, `Infrastructure` và `ViewModels`, chuyển sang ghi log qua `CrashLogger` hoặc typed-catch có chủ đích.

## [6.0.0] - 2026-11-11 (Polaris Next-Gen Architecture & Unified Dynamic Ecosystem)

### Changed & Standardized
- **Centralized Version Bump (v6.0.0):** Cập nhật đồng bộ toàn diện phiên bản 6.0.0 / 6.0.0.0 qua `AppConstants.cs`, `WinCarePro.csproj`, `Directory.Build.props`, `app.manifest`, `Package.appxmanifest`, `setup.iss` và `update.json`.
- **Eliminated Hardcoded Versions:** Triệt tiêu hoàn toàn các chuỗi phiên bản cứng trong toàn bộ source C# và XAML; chuyển đổi thuộc tính `AppVersion` trong `MainWindow` và `SettingsViewModel` sang cơ chế phân giải động `Assembly.GetExecutingAssembly().GetName().Version` và `Package.Current.Id.Version`.
- **Settings Architecture:** Bổ sung `SettingsViewModel` chuẩn hóa theo kiến trúc MVVM, quản lý dữ liệu phiên bản và thông số hệ thống.

## [5.2.0] - 2026-11-06 (Polaris Aura Fluidic 3.0 & Intelligent Diagnostic Sentinel Suite)

### Aura Fluidic 3.0 & Unified UX Architecture
- **Complete Suite Aura Glass Elevation:** Nâng cấp giao diện Fluent 2.0 Aura Glass đồng bộ trên toàn bộ 11 phân hệ (`Dashboard`, `Security`, `JunkCleaner`, `Registry`, `Uninstall`, `Network`, `Repair`, `SystemOptimizer`, `Notifications`, `AiAssistant`, `Settings`).
- **High-Density Telemetry Cards & Micro-Interactions:** Bổ sung hệ thống thẻ chỉ số mật độ cao với góc bo chuẩn 8-12px, hiệu ứng đổ bóng nổi khối Z-axis, chuyển động phản hồi 120 FPS và định dạng số Tabular cố định chống giật bố cục.
- **Navigation Cache & Memory Hygiene:** Tách rời toàn bộ event handlers (`-=`) khi `Unloaded`, giải phóng tài nguyên đồ họa khi chuyển trang và đảm bảo Foreground RAM $\le 85\text{ MB}$, Background RAM $\le 15\text{ MB}$.

### Intelligent AI Assistant & Diagnostic Engine
- **Contextual Multi-Step Diagnostics:** Tích hợp động cơ `AiWinCareEngine` phân tích toàn diện hiện trạng hệ thống từ mức nhân CPU, RAM, dung lượng phân vùng, mạng đến lỗ hổng bảo mật.
- **Interactive Fix Scripts & 1-Click Repair:** Tự động tạo kịch bản khắc phục sự cố thông minh, giải thích nguyên nhân rõ ràng và cung cấp nút thực thi an toàn 1-chạm được bảo vệ bởi `SafePathGuard` và `SafeRegistryGuard`.
- **Aura AI Chat Experience:** Giao diện hội thoại tương tác thời gian thực với hiệu ứng bong bóng chat đa lớp, hỗ trợ gợi ý câu hỏi thông minh và hiển thị tiến trình xử lý trực quan.

### Next-Gen Security Center & Platform Defenses
- **Multi-Vector Vulnerability Detection:** Tự động rà soát sâu các điểm yếu cấu hình Windows Defender, trạng thái tường lửa Windows Firewall, Remote Desktop NLA và các dịch vụ tiềm ẩn rủi ro.
- **Kernel Isolation & Tamper Protection:** Giám sát thời gian thực tính toàn vẹn bộ nhớ Hypervisor-Protected Code Integrity (HVCI) và lá chắn chống can thiệp độc hại.
- **Security Health Score Card:** Bảng điểm đánh giá an ninh hệ thống trực quan kèm khuyến nghị khắc phục theo thứ tự ưu tiên rủi ro.

### Notifications & Telemetry Activity Hub
- **Live Telemetry Pulse:** Theo dõi nhịp đập tải hệ thống theo thời gian thực kết hợp trung tâm thông báo hợp nhất.
- **Category Filter & Severity Grouping:** Phân loại thông báo chi tiết (Bảo mật, Dọn dẹp, Hiệu năng, Cập nhật) với các thao tác hàng loạt: Đánh dấu đã đọc, Xóa sạch thông báo và Dọn dẹp nhật ký hoạt động.

### Deep Application Lifecycle & Process Tree Management
- **Process Grouping & Tree Termination:** Giám sát phân nhánh cây tiến trình cha-con (`ProcessGroupInfo`), hỗ trợ đóng ứng dụng an toàn trước khi gỡ cài đặt.
- **Residual Scanning & Cleanup:** Quét sâu tệp tin rác thừa và khóa Registry mồ côi sau khi gỡ phần mềm, tích hợp sao lưu tự động khôi phục.

### Quality Assurance & Automated Test Expansion
- **482 xUnit Test Suite:** Mở rộng thêm 17 bài kiểm thử chuyên sâu cho chẩn đoán AI, bảo mật cập nhật, gỡ cài đặt và dọn dẹp hệ thống; duy trì 100% Passed với 0 Warning và 0 Error.

---

## [5.1.2] - 2026-10-31 (Polaris Top-Center Dynamic Capsule HUD & UX Elevation)

### Notification Architecture & UI/UX Modernization
- **Top-Center Floating Island Toast:** Chuyển đổi toàn diện hệ thống hiển thị thông báo sang vị trí Top-Center (Golden Focal Area), tối ưu tầm nhìn tự nhiên của người dùng, giải quyết dứt điểm hiện tượng bị Taskbar hay Action Center che khuất.
- **Zero-Drag TitleBar Interference:** Tách biệt vùng đệm an toàn `58px` dưới TitleBar, thiết lập `Canvas.ZIndex="3000"` và cô lập vùng tương tác chuột, đảm bảo không ảnh hưởng đến thao tác kéo thả cửa sổ và thanh tìm kiếm.
- **Dynamic Capsule Aura Styling:** Nâng cấp hình dạng bo góc mềm `CornerRadius="20"`, mở rộng bề ngang `388px`, thanh đếm ngược tiến trình `2px` siêu mỏng và hiệu ứng đổ bóng nổi khối `Translation="0,8,28"`.
- **Y-Axis Fluid Motion Physics:** Tái cấu trúc chuyển động sang trục dọc với `CubicEaseOut` khi rơi xuống (`Y: -40 -> 0`) và `CubicEaseIn` khi thu hồi (`Y: 0 -> -25`), kết hợp hoàn hảo cùng Object Pooling để duy trì hiệu năng 120 FPS.

---

## [5.1.1] - 2026-10-16 (Polaris Comprehensive Maintenance, Native Interop & Zero-Crash Hardening)

### Native Interop & Performance Optimization
- **100% `[LibraryImport]` Migration:** Chuyển đổi toàn diện toàn bộ P/Invoke từ `[DllImport]` sang C# source-generated `[LibraryImport]` tại `ThemeManager`, `NotificationService`, `LockingAppService`, `ProcessService`, và `App.xaml.cs`.
- **Zero-Allocation Memory Discipline:** Ứng dụng `stackalloc char[2048]` và `Span<char>` trong `QueryFullProcessImageNameW`, triệt tiêu rác bộ nhớ phát sinh trong quá trình giám sát tiến trình.
- **Process Memory & Foreground Constraint:** Đảm bảo Foreground RAM $\le 85\text{ MB}$, Background RAM $\le 15\text{ MB}$, CPU Idle $\le 0.3\%$.

### Zero-Trust Security & Armor Enforcement
- **Safe Registry Key Backup Invariant:** Bổ sung phương thức `BackupKey` & `BackupKeyAsync` trong `RegistryBackupEngine`, bảo vệ an toàn phân vùng Registry trước mọi thao tác ghi/xóa theo đúng Rule 02 (`SafeRegistryGuard + RegistryBackupEngine.BackupKey()`).
- **CLI ProcessRunner Standardization:** Rà soát và thay thế triệt để các lệnh gọi shell trực tiếp (`Process.Start`) bằng `ProcessRunner.RunAsync` với `ArgumentList` cách ly (như `netstat.exe` trong `NetworkEngine`).
- **Audit Logging Deadlock Prevention:** Củng cố `AuditLogService` với cơ chế timeout cho `SemaphoreSlim` (2000ms), ngăn ngừa triệt để hiện tượng luồng bị khóa vĩnh viễn (deadlock) khi đồng thời ghi nhật ký audit.

### UI/UX, Memory Hygiene & Cinematic Animations
- **Composition Micro-Interactions:** Triển khai `FluidAnimationHelper.ApplyCardHoverElevation` (hiệu ứng nâng khối Aura Glass theo đường cong bezier) và `ApplyButtonPressPhysics` (vật lý ép nén đàn hồi Spring khi tương tác nút).
- **Navigation Cache Event Hygiene:** Sửa lỗi mất liên kết cập nhật dữ liệu (`PropertyChanged`) khi quay lại các trang đã kích hoạt `NavigationCacheMode="Required"` (`NetworkPage`, `SecurityPage`, `RepairPage`, `RegistryPage`).
- **Full i18n Synchronization:** Bổ sung và đồng bộ 100% khóa ngôn ngữ song ngữ `vi-VN` & `en-US` trong `TranslationManager.Translations.cs`.

---

## [5.0.0] - 2026-10-02 (Polaris Major Upgrade & Deep System Diagnostics)

### Predictive Storage & Volume Analytics
- **Logical Volumes Deep Inspection:** Khởi tạo bảng điều khiển phân vùng logic (`LogicalVolumeInfo`) hiển thị chi tiết từng ổ đĩa C:, D:,... với dung lượng thực tế, tỷ lệ phân bổ, file system, và nhãn hệ thống.
- **Predictive Days-to-Full Modeling:** Thuật toán hồi quy tuyến tính dự báo chính xác số ngày còn lại trước khi phân vùng bị cạn kiệt dung lượng (`CalculateVolumeExhaustion`).
- **Interactive Space Analysis Transition:** Tích hợp nút phân tích nhanh 1-click "Analyze Space" trên từng phân vùng, tự động chuyển vùng chọn sang tab Space Analyzer và bắt đầu quét sâu tệp tin.

### Platform Security & Kernel Isolation
- **Hypervisor-Protected Code Integrity (HVCI):** Bổ sung cơ chế kiểm tra trạng thái bảo vệ bộ nhớ mức ảo hóa (Memory Integrity) chống chèn mã độc vào tiến trình nhân Windows.
- **Microsoft Defender Tamper Protection:** Kiểm tra trạng thái bảo vệ chống can thiệp, ngăn chặn phần mềm độc hại tự ý vô hiệu hóa tính năng phòng thủ của Windows Security.
- **Remote Desktop Network Level Authentication (NLA):** Phát hiện lỗ hổng kết nối từ xa khi RDP chưa bật xác thực cấp mạng.

### Intelligent Background Watchdog & Eco Optimization
- **Battery-Aware Dynamic Throttling:** Tích hợp Win32 `GetSystemPowerStatus` kiểm tra trạng thái nguồn pin laptop; tự động hoãn các tác vụ bảo trì ngầm có tải CPU/RAM cao khi pin dưới ngưỡng 20%.
- **Proactive Storage Exhaustion Alerts:** Tự động giám sát ổ đĩa hệ thống định kỳ mỗi 60 giây và gửi thông báo khẩn cấp kèm đề xuất dọn dẹp khi dung lượng khả dụng dưới 5GB.
- **Zero Database Bloat Telemetry Snapshots:** Ghi nhận lịch sử tài nguyên vào SQLite WAL và tự động dọn dẹp dữ liệu cũ quá 7 ngày.

### Zero-Mock Telemetry Enforcement
- **Elimination of Pseudo-Random Data:** Loại bỏ triệt để việc sinh số ngẫu nhiên (`Random`) trong toàn bộ tầng giám sát và ViewModel; cam kết 100% dữ liệu telemetry lấy trực tiếp từ kernel và Win32 APIs.

---

## [4.9.3] - 2026-09-16 (Orion Maintenance, SHA-256 Update Fix & System Hardening)

### Security & Updater Integrity
- **SHA-256 Checksum Automated Synchronization:** Khắc phục triệt để lỗi mã SHA-256 mismatch khi cập nhật phần mềm. Tự động tính toán mã băm SHA-256 từ file cài đặt và đồng bộ hóa trực tiếp vào `update.json` và CI/CD release workflow qua `scripts/update_sha256.ps1`.
- **CI/CD Auto-Commit & Release Asset Upload:** Tự động commit `update.json` về lại nhánh `main` và upload trực tiếp `update.json` lên GitHub Release Assets trong `.github/workflows/release.yml`, đảm bảo remote manifest luôn khớp tuyệt đối với installer do GitHub Actions biên dịch.
- **Authoritative Companion Checksum Fallback:** Tự động truy vấn file `.sha256` đi kèm gói setup trên GitHub Releases (`TryFetchCompanionSha256Async`). Nếu `update.json` bị trễ do CDN cache hoặc chưa kịp đồng bộ, ứng dụng sẽ xác thực dựa trên companion hash chính thức.
- **Truncated Download Guard:** Ngăn chặn việc báo sai lỗi SHA-256 khi file tải về bị dở dang do đứt mạng (`totalRead < totalBytes`). Báo lỗi rõ ràng để người dùng retry hoặc tự động kết nối lại.
- **Hash Normalization & Sanitize:** Bổ sung `NormalizeHash` trong `UpdateSecurityValidator` tự động loại bỏ tiền tố (`sha256:`, `0x`), khoảng trắng thừa, và chuẩn hóa hex 64 ký tự.
- **Hash-Pinned Open-Source Verification:** Bổ sung cơ chế xác thực toàn vẹn Hash-Pinned cho các gói cập nhật từ GitHub Releases chính thức kết hợp SHA-256 digest 256-bit, tránh việc tự xóa file cài đặt của tác giả khi chưa có chứng chỉ thương mại.
- **Beta / Stable Channel Synchronization:** Đồng bộ hóa logic kiểm tra cập nhật giữa `MainWindow` và `SettingsPage`, đảm bảo kênh Beta tải đúng bản build và so khớp đúng mã SHA-256 tương ứng.

### Stability & Zero-Crash Architecture
- **EventLog Packaging Fix:** Bổ sung `System.Diagnostics.EventLog` vào `WinCarePro.csproj` và chuẩn hóa `PublishSingleFile=false` trong `publish.bat`, `publish_installer.bat` cùng GitHub Actions CD workflow, đảm bảo nạp đầy đủ 468 runtime assemblies cho WinUI 3.
- **Service & Boot Time Defensive Guards:** Bọc khối phòng thủ an toàn quanh `ServiceController` và `GetLastBootTimeSeconds()`, ngăn chặn hiện tượng tê liệt dữ liệu Startup hoặc phát sinh `UnobservedTaskException`.
- **Network Resilience:** Bọc try-catch chống crash khi máy tính mất mạng hoặc rớt kết nối đột ngột trong quá trình kiểm tra cập nhật.

### Quality Assurance & MVVM Architecture
- **Thread Safety & MVVM Hygiene:** Chuẩn hóa phương thức `RunOnUI()` trong `ViewModelBase`, loại bỏ các định nghĩa trùng lặp gây warning CS0108. Bổ sung `finally` guard giải phóng cờ `IsBusy` và `IsScanning`.
- **Comprehensive Test Suite:** 435 / 435 unit test xUnit hoàn thành thành công (100% Passed) với 0 Warning và 0 Error.

---

## [4.9.2] - 2026-09-11 (Orion Security Hardening & UI/UX Modernization Release)

### Security & Filesystem Protection
- **Delivery Optimization Cache Traversal Defense:** Hardened `CleanDeliveryOptimizationCacheAsync` in `SystemOptimizerEngine` against junction/symlink reparse point breakouts. Directory traversal now strictly inspects reparse point attributes and validates directory boundaries with `SafePathGuard.IsPathSafe()` before processing or purging cache files.

### UI/UX & Design System
- **Design System Token Standardization:** Standardized card padding, uniform spacing, and high-contrast typography across all primary views (`MainWindow`, `MainPage`, `DiskPage`, `RegistryPage`, `RepairPage`, `SettingsPage`, `UninstallPage`).
- **Destructive Action Safety:** Introduced a centralized `DangerButtonStyle` in `App.xaml` providing distinct visual feedback for irreversible actions.
- **Reduced Motion & Accessibility:** Integrated `Windows.UI.ViewManagement.UISettings.AnimationsEnabled` tracking in `ThemeManager`, triggering `ReducedMotionChanged` events to seamlessly disable intensive animations when Windows Reduced Motion is enabled.

### Quality Assurance
- **Comprehensive Test Verification:** 422 / 422 automated unit, regression, UI consistency, and security tests passing with 0 warnings and 0 errors.

---

## [4.9.1] - 2026-09-08 (Nova Maintenance & Security Hardening Release)

### Security & Reliability
- **Self-Update Security Hardening:** Mandated SHA-256 verification (rejects missing or mismatched hashes), enforced WinVerifyTrust Authenticode signature checking with publisher verification (`Nguyen Trung Tien`), restricted update downloads to trusted HTTPS release endpoints, eliminated PE-header fallback checks, and implemented fail-closed secure cleanup with comprehensive audit logging.
- **Installer Process Safety:** Updated Inno Setup configuration (`setup.iss`) to restrict `CloseApplicationsFilter` exclusively to `WinCarePro.exe`, preventing unintended termination of third-party applications during installation.
- **UndoManager Registry Rollback Hardening:** Enforced `SafeRegistryGuard` pre-validation before registry write/delete operations in `UndoManagerService`, safely rejecting protected keys, critical startup values, and malformed snapshots with audit tracking.
- **Robust System Error Handling:** Eliminated silent catch blocks across updater, registry, startup, and background services, logging actionable diagnostics to prevent false-positive success reporting.

---

## [4.9.0] - 2026-09-05 (Nova Production Hardening & Safety Architecture Release)

### What's New
- **SafeRegistryGuard Enterprise Barrier:** Centralized protection for Windows registry hives (`HKLM`, `HKCU`, `HKCR`, `HKU`, `HKCC`), critical OS keys (`SYSTEM\CurrentControlSet`, `Winlogon`, `Image File Execution Options`), and security-critical values (`Shell`, `Userinit`, `AppInit_DLLs`). Key deletions strictly require depth ≥ 3 levels.
- **ServiceSafetyService Fail-Safe Guard:** Kernel and critical operating system services (`RpcSs`, `WinDefend`, `SamSs`, `PlugPlay`, `RpcEptMapper`, `DcomLaunch`) are safeguarded against accidental stopping or disabling in Startup & Services Manager.
- **Full Cancellation & Lifecycle Hardening:** Integrated `CancellationToken` throughout scan, batch uninstall, leftover purge, registry repair, and AI diagnostics. Pages automatically invoke `ViewModel.Cleanup()` on `OnNavigatedFrom`, preventing background tasks from modifying detached or disposed views.
- **UI Dispatcher Thread-Safety:** Background SQLite notification inserts and engine progress events are strictly marshalled to the UI thread via `App.MainDispatcherQueue.TryEnqueue()`, completely eliminating cross-thread COM exceptions.
- **Standardized OperationResult & Error Propagation:** Unified `OperationResult` and `OperationResult<T>` with rich `Exception` propagation, `HasWarnings`, and `HasErrors` properties across all engine boundaries.
- **Comprehensive Quality Milestone:** 300 / 300 automated unit and regression tests passing with 0 Warnings and 0 Errors across both Debug and Release configurations.

### Changes
- **SafePathGuard Enhanced:** Made folder cleanup strictly non-recursive (`Delete(false)`) to guarantee directories are only removed when empty, added `C:\ProgramData` to protected exact paths, and verified reparse points before leftover folder deletion.
- **WMI Timeout Hardening:** Configured 5-second timeout and immediate return flags on `ManagementObjectSearcher` queries to prevent thread locking on damaged WMI repositories.
- **Registry Repair Rescan Fix:** Resolved state locking in `RegistryViewModel.RepairSelectedAsync` to allow instant rescan after completing repair operations.

---

## [4.8.0] - 2026-09-03 (Nova Resilience & State Recovery Release)

### What's New
- **Seamless Network Center Navigation:** Full multi-threaded background task resilience in Speed Test, Ping, Traceroute, and DNS Benchmark. Users can switch between modules without freezing the user interface or locking control buttons.
- **Immediate Task Abort & Bandwidth Conservation:** Active network tests and background downloads automatically disconnect when navigating away from the Network Center, instantly saving CPU cycles and internet bandwidth.
- **Tabular Figure Display Formatting:** Telemetry cards for Ping, Jitter, Download, and Upload speeds now utilize monospace tabular numeral typography for smooth, jitter-free live metric monitoring.
- **Universal State Auto-Recovery:** Automatic reset of busy and scanning states across all system maintenance and repair tools upon page re-navigation.

### Changes
- **Memory & Resource Efficiency:** Enhanced background working set trimming when minimized to system tray, maintaining sub-15MB idle RAM usage.
- **Enhanced SafePathGuard Boundary Protections:** Reinforced system and user credential directory protections during duplicate scanning and deep cleanup operations.
- **Refined Application Theme Polish:** Improved high-contrast text legibility and font consistency across light, dark, and Cyberpunk Neon themes.

---

## [4.7.0] - 2026-09-01 (Nova Architecture Optimization Release)

### What's New
- **Unified Global Header Search:** Integrated high-performance fuzzy search indexing across all settings sections with Vietnamese diacritic support directly from the top navigation header.
- **Consolidated System Optimizer:** Streamlined system acceleration, physical RAM working set recovery, and deep responsiveness tuning into a unified, responsive interface.
- **Fluid Visual Transitions:** 120 FPS buttery-smooth navigation transitions with zero-allocation reduced motion support across all Windows displays.

### Changes
- **Streamlined Suite Architecture:** Consolidated system tuning into the unified, high-performance System Optimizer.
- **Modular Settings Interface:** Reorganized system settings into clean, dedicated functional categories for enhanced navigation.

---

## [4.6.0] - 2026-08-31 (Nova Suite Official Release)

### What's New
- **AI WinCare Diagnostics & Predictive Care:** Embedded heuristic analysis across 8 system dimensions, predictive disk full forecasting, automated 1-click health remedies, and desktop diagnostic export.
- **SafePathGuard & Security Core:** System-level protection blocking accidental deletion of Windows system files, credential isolation for browser logins/cookies, and local SQLite audit logging.
- **Hardware Driver Suite & Backup Manager:** Comprehensive hardware component inspection, missing/outdated driver detection, and 1-click driver backup & restore.
- **Third-Party Software Updater:** Automatic background version scanning for installed software and 1-click batch updating via verified packages.
- **Junk Cleaner & Deep App Uninstaller:** Comprehensive temp/cache purging across Windows and modern browsers, plus deep leftover scanner removing orphan AppData files and registry residue.
- **System Optimizer:** Instant physical RAM working set recovery, dedicated gaming mode with Ultimate Performance power plan, and safe system responsiveness tweaks.
- **Network Center Suite:** Real-time speed & latency testing, 1-click secure DNS switching (Cloudflare, Google, AdGuard), and automated TCP/IP network reset tools.
- **Desktop HUD Mini Widget & Aura Glass 2.0:** Floating desktop hardware monitor, 120 FPS fluid composition, Mica & Acrylic dynamic backdrops, and instant settings search.
- **Full Bilingual Localization:** 100% synchronized English and Vietnamese dictionary across all pages and dialogs.

### Changes
- **Optimized Application Startup:** Streamlined initialization flow with parallel database and theme hydration.
- **Lifecycle-Aware Visuals:** Background animation pausing to conserve GPU power when views are inactive.
