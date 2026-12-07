# PHASE 4 — VERTICAL SLICE IMPLEMENTATION (ĐẦY ĐỦ TỪNG MÀN HÌNH & TƯƠNG TÁC WINUI 3 NATIVE)

Đọc `docs/13_PRD_FUNCTIONAL_SPECS.md`, `docs/16_SERVICE_CONTRACTS_AND_ERROR_CODES.md`, `docs/17_DESIGN_SYSTEM_THEME_ADVISOR.md`, `docs/18_PAGE_BY_PAGE_BLUEPRINT.md` và `.agents/skills/` (`desktop-ui-feature`, `wincare-ui-aura`, `wincare-concurrency-guard`, `i18n-sync`).
Triển khai trọn vẹn 8 module theo mô hình **Vertical Slice (Core/Engine/DbManager -> ViewModel `AsyncTaskViewModelBase` -> WinUI 3 Aura Glass View)** chia theo 3 Batch ưu tiên sau Batch 0 nền tảng.

## Lộ trình Batch
- **Batch 0 (Nền tảng):** Chuẩn hóa 5-State UI contract trong `AsyncTaskViewModelBase` (`IsLoading`, `IsEmpty`, `IsFilteredEmpty`, `HasError`, `ErrorCode`, `ErrorMessage`, `CorrelationId`, `IsPopulated`, `ApplyErrorResult`), thêm `IDirtyStateGuard` và tích hợp chặn chuyển trang/đóng cửa sổ tại `MainPage` / `MainWindow`.
- **Batch 1:** `DashboardPage` (`DashboardViewModel`) & `JunkPage` (`CleanerViewModel`, `JunkViewModel`).
- **Batch 2:** `NetworkPage` (`NetworkViewModel`), `RepairPage` (`RepairViewModel`), `UninstallPage` (`UninstallViewModel`).
- **Batch 3:** `UpdaterPage` (`UpdaterViewModel`), `NotificationPage` (`NotificationViewModel`), `SettingsPage` (`SettingsViewModel` + `IDirtyStateGuard`) & `TranslationManager.Translations.cs` (100% parity).

## Quy chuẩn BẮT BUỘC cho MỌI Module & MỌI Màn hình
1. **100% Dữ liệu & Tác vụ thật:** Không mock data chết, không màn hình trống placeholder. Mọi tác vụ đọc/ghi/xử lý đều chạy bất đồng bộ qua `ExecuteAsyncTaskAsync` + `CancellationToken` và cập nhật UI qua `RunOnUI()`.
2. **Thiết kế riêng theo Blueprint (Chống giao diện đại trà):** Bám sát `docs/18_PAGE_BY_PAGE_BLUEPRINT.md`, lắp ghép từ `src/Presentation/Controls/` (`SkeletonCardControl`, `EmptyStateCard`, `ErrorStateCard`, `ExecutionProgressBanner`, `AuraCircularRing`, `AuraDataTable`), tuyệt đối không lặp code hay copy 1 bảng đơn điệu cho mọi màn hình.
3. **Đầy đủ 5 Trạng thái UI:**
   - **Loading:** `SkeletonCardControl` khớp đúng cấu trúc màn hình (không treo trắng hoặc chặn cửa sổ bằng spinner thô).
   - **Empty State:** `EmptyStateCard` với `FontIcon` đồng bộ + mô tả ngắn + CTA hành động chính.
   - **Filtered Empty State:** Phân biệt rõ với Empty thật + nút **Reset Filters** 1 chạm.
   - **Error State:** `ErrorStateCard` dịch chuẩn từ `ErrorCodes.ToI18nKey(errorCode)` + `CorrelationId` copy được + nút **Retry**.
   - **Populated + Active Progress:** `ExecutionProgressBanner` kèm nút **Cancel** (`CancellationToken`) cho tác vụ dài, `ToastNotification` / `InfoBar` phản hồi rõ ràng.
4. **Trải nghiệm chuẩn Desktop Native:**
   - Phím tắt toàn cục (`Ctrl+K`, `Ctrl+F`, `Ctrl+,`) và phím tắt theo trang (`KeyboardAccelerator`: `F5`, `Esc`, `Delete`, `Ctrl+S`), `MenuFlyout` chuột phải cho các danh sách chính.
   - Xác nhận trước khi xóa/thay đổi hệ thống qua `AuraModalHelper` (`ContentDialog`); cảnh báo khi đóng cửa sổ hoặc chuyển trang lúc form đang có thay đổi chưa lưu (`IDirtyStateGuard`).
   - Xử lý trọn vẹn trạng thái biên: file bị khóa (`IO_FILE_LOCKED`), thiếu quyền (`OS_PERM_ELEVATION_REQUIRED` / `OS_PERM_UAC_CANCELLED`), mất mạng (`NET_OFFLINE`), sai chữ ký (`SEC_SIGNATURE_INVALID`).
   - Đảm bảo hủy mọi subscription/timer/listener khi rời màn hình (`OnNavigatedFrom` / `Unloaded`).
5. **Sạch 100% i18n:** Không hardcode chuỗi văn bản hiển thị trong XAML hoặc ViewModel; đồng bộ 100% `vi-VN` và `en-US` trong `TranslationManager.Translations.cs`.

Sau mỗi Batch, chạy:
- `dotnet build WinCarePro.sln -c Debug -p:Platform=x64 -v q --nologo`
- `dotnet test WinCarePro.Tests/WinCarePro.Tests.csproj -p:Platform=x64 --logger "console;verbosity=minimal"`
- `.\.agents\skills\wincare-i18n-sync\scripts\verify-i18n-parity.ps1`
- Smoke test luồng thật qua `.\run`.