# PHASE 3 — DESKTOP DESIGN SYSTEM, ADAPTIVE WINDOW SHELL, I18N & REUSABLE CONTROLS

Đọc `docs/05-design-system-ui-spec.md`, `docs/06-page-by-page-blueprint.md` và `.agents/rules/02-desktop-ui-anti-slop.md`. Xây dựng tầng giao diện Desktop sắc nét chuẩn bản địa, không đại trà.

1. **Design Tokens, Theme & Chất liệu OS:**
   - Cài đặt đầy đủ ResourceDictionary / CSS Tokens cho **Light / Dark / Follow System** khớp 100% phương án Theme đã chốt ở Bước 0.5 (Canvas, Surface 0/1/2/3, viền hairline `1px`, màu Inactive Window, trạng thái Focus Visible rõ ràng cho bàn phím).
   - Áp dụng chất liệu bản địa (Mica/Acrylic/Vibrancy/Elevation) có fallback màu solid khi mất focus hoặc hệ thống tắt hiệu ứng trong suốt.
   - Font chữ hiển thị sắc nét dấu tiếng Việt ở mọi mức DPI (`100%–200%`), bật `tabular-nums` cho toàn bộ số liệu.
2. **Adaptive Window Shell & Anti-Scroll:**
   - Xây dựng **Custom TitleBar** gọn gàng (tích hợp ô Search / nút `Ctrl+K`, không đè nút điều khiển cửa sổ, vùng kéo thả mượt).
   - Thiết lập `MinWidth` / `MinHeight` an toàn, lưu và khôi phục vị trí/kích thước cửa sổ (kiểm tra tọa độ nằm trong màn hình hiện có trước khi khôi phục).
   - Khóa cấu trúc cuộn: Sidebar cố định, chỉ 1 vùng nội dung chính cuộn dọc — **0 lỗi double scroll dọc, 0 tràn ngang**.
   - Bố trí thanh Status Bar hoặc Notification Center (nếu phù hợp) hiển thị trạng thái nền (Offline/Syncing/Background Job).
3. **Thư viện Controls/Components tái sử dụng 100% (0 Emoji — 100% Vector Icons):**
   - `ui/`: Primitives đồng bộ token (`Button` có trạng thái `IsLoading` chống double-click, Input/TextBox có inline error, Select/ComboBox, Card/BentoCard, Badge, ContentDialog/Modal cuộn nội bộ, Drawer/SplitView, Tabs, InfoBar/Alert, Skeleton, Tooltip).
   - `shared/`:
     - `VirtualizedDataGrid` / `DataTable` (bắt buộc bật UI Virtualization, hỗ trợ sort/filter/search, Skeleton rows, Empty, FilteredEmpty, Error+Retry).
     - `ConfirmDialog` + service/hook gọi xác nhận bất đồng bộ (có biến thể `Danger` cho thao tác xóa/hệ thống).
     - `FormDialog` / `FormDrawer` (validate realtime, khóa submit khi pending, cảnh báo khi đóng form đang sửa dở).
     - `CommandPalette` (`Ctrl+K`), `PageHeader`, `EmptyState`, `ErrorState` (hiển thị thông báo dịch từ `error.code` + nút copy `correlationId` + Retry), `ProgressBanner` (có nút Cancel).
4. **Đa ngôn ngữ (`vi` <-> `en`) & Motion:**
   - Triển khai i18n chuẩn theo Stack (`.resw` / `i18next` / `next-intl`), hỗ trợ đổi ngôn ngữ nhanh, format ngày/giờ/tiền tệ/dung lượng file theo locale.
   - Viết script `i18n:check` kiểm tra khớp 100% key giữa `vi` và `en`.
   - Cấu hình Motion mượt, dứt khoát (150–250ms), tự động tắt/giảm khi OS bật *Reduce Motion / Disable Animations*.
5. **Kiểm chứng Phase 3:** Mở app kiểm tra trực quan ở nhiều kích thước cửa sổ và mức DPI (`100%`, `125%`, `150%`), chuyển Light/Dark và `vi`/`en`, chạy `verify` pass 100%.