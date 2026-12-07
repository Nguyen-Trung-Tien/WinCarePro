# PHASE 5 — HARDENING, MEMORY/SECURITY AUDIT, TESTING & DESKTOP PACKAGING GATE

Đọc `.agents/skills/desktop-qa-memory-audit/` và thực hiện kiểm toán toàn diện trước khi phát hành.

1. **Automated Testing:**
   - **Unit Tests:** Domain logic, ViewModels/State stores, tính toán chính xác, Error Code Mapper, Formatters `vi`/`en`.
   - **Integration Tests:** Luồng DB (SQLite WAL concurrency / Postgres Transaction + Optimistic Locking), SecretStore, FileSystemGuard (chặn Path Traversal), và RBAC/IDOR (nếu có Backend API).
   - **Architecture Boundary Tests:** Xác minh Domain không import UI framework hay DB driver; View không gọi trực tiếp DB.
2. **Memory Leak, Threading & Performance Audit:**
   - Rà soát toàn bộ codebase kiểm tra: không có `.Result` / `.Wait()` / đồng bộ chặn UI thread; mọi `IDisposable`, Timer, FileStream, EventHandler, IPC listener đều được giải phóng đúng vòng đời.
   - Kiểm tra mọi danh sách dài đều bật UI Virtualization; kiểm tra RAM khi chuyển qua lại các trang nhiều lần không tăng dần bất thường.
3. **UI/UX, Multi-DPI & Accessibility Audit:**
   - Kiểm tra ở cửa sổ kích thước tối thiểu (`MinWidth`/`MinHeight`), toàn màn hình và DPI `100% / 125% / 150%`.
   - Xác nhận: **0 lỗi double scroll dọc**, **0 tràn ngang**, **0 emoji**, Light/Dark & Window Inactive hiển thị sạch đẹp, `vi` <-> `en` không sót key, điều hướng phím tắt đầy đủ.
4. **Security & Migration Safety Audit:**
   - Quét sạch secret hardcode, `any`/suppressed warnings, log chứa thông tin nhạy cảm, và xác nhận không có file migration cũ nào bị sửa.
5. **Đóng gói & Cổng nghiệm thu cuối cùng:**
   - Chạy thực tế và báo cáo kết quả:
     1. Lệnh `verify` (build/typecheck + lint/analyzer + `i18n:check` + full test suite).
     2. Build **Release** / tạo gói cài đặt thử nghiệm (MSIX / InnoSetup / NSIS / DMG / AppImage tùy Stack) và xác minh chạy độc lập được ngoài môi trường dev (Single-Instance hoạt động, DB tự migrate khi khởi chạy lần đầu).
   - Cập nhật `README.md` rõ ràng: yêu cầu SDK/môi trường, cách cấu hình `.env` (nếu có), lệnh `dev` 1 bước, lệnh `verify` và lệnh đóng gói Release.