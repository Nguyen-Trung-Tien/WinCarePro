# PHASE 4 — VERTICAL SLICE IMPLEMENTATION (ĐẦY ĐỦ TỪNG MÀN HÌNH & TƯƠNG TÁC DESKTOP)

Đọc `docs/01-prd-functional-specs.md`, `docs/06-page-by-page-blueprint.md` và `.agents/skills/`.
Triển khai trọn vẹn từng module theo mô hình **Vertical Slice (Core/DB/API hoàn chỉnh -> Sync Contract -> Màn hình UI hoàn chỉnh)** chia theo từng Batch ưu tiên.

## Quy chuẩn BẮT BUỘC cho MỌI Module & MỌI Màn hình
1. **100% Dữ liệu & Tác vụ thật:** Không mock data chết, không màn hình trống placeholder. Mọi tác vụ đọc/ghi/xử lý đều chạy bất đồng bộ không làm khựng UI.
2. **Thiết kế riêng theo Blueprint (Chống giao diện đại trà):** Bám sát `docs/06-page-by-page-blueprint.md`, lắp ghép từ `ui/` và `shared/`, tuyệt đối không lặp code hay copy 1 bảng đơn điệu cho mọi màn hình.
3. **Đầy đủ 5 Trạng thái UI:**
   - **Loading:** Skeleton khớp đúng cấu trúc màn hình (không treo trắng hoặc chặn cửa sổ bằng spinner thô).
   - **Empty State:** Icon vector đồng bộ + mô tả ngắn + CTA hành động chính.
   - **Filtered Empty State:** Phân biệt rõ với Empty thật + nút Xóa bộ lọc 1 chạm.
   - **Error State:** Dịch chuẩn từ `error.code` + `correlationId` + nút Thử lại.
   - **Populated + Active Progress:** Trạng thái pending trên nút/dòng đang thao tác, thanh tiến trình kèm nút Hủy cho tác vụ dài, Toast/InfoBar phản hồi rõ ràng.
4. **Trải nghiệm chuẩn Desktop Native:**
   - Đầy đủ phím tắt (`Ctrl+K`, `Ctrl+N`, `Ctrl+S`, `Delete`, `Esc`, `F5`), Context Menu chuột phải hợp lý cho danh sách/item.
   - Xác nhận trước khi xóa/thay đổi hệ thống qua `ConfirmDialog`; cảnh báo khi đóng cửa sổ hoặc chuyển trang lúc form đang có thay đổi chưa lưu (*Dirty State Guard*).
   - Xử lý trọn vẹn trạng thái biên: file bị khóa, thiếu quyền ghi, mất mạng (nếu có sync/API), conflict phiên bản `409`.
   - Đảm bảo hủy mọi subscription/timer/listener khi rời màn hình (`OnNavigatedFrom` / `Dispose` / cleanup `useEffect`).
5. **Sạch 100% i18n:** Không hardcode chuỗi văn bản hiển thị trong View/JSX/XAML.

Sau mỗi Batch, chạy kiểm thử build + `i18n:check` + smoke test luồng thật và báo cáo danh sách màn hình/service đã xong.