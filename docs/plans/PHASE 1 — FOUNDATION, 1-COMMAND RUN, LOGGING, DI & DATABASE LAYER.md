# PHASE 1 — PROJECT SCAFFOLDING, 1-COMMAND DEV, DI/LOGGING & STORAGE FOUNDATION

Đọc toàn bộ `docs/` và `.agents/rules/` đã chốt ở Phase 0. Triển khai nền móng dự án khớp 100% với `DESKTOP_TOPOLOGY` và `DESKTOP_STACK`.

1. **Cấu trúc Solution/Monorepo & 1 lệnh chạy duy nhất:**
   - Dựng cấu trúc thư mục sạch tách biệt rõ: `Domain`, `Application`, `Infrastructure`, `Presentation/UI` (và `Backend` + `Contracts` nếu là `THICK_CLIENT_SERVER` / `HYBRID_OFFLINE_SYNC`).
   - Cấu hình chạy toàn bộ dự án bằng **1 lệnh duy nhất** (VD: `pnpm dev` qua Turborepo cho Tauri/Electron + Backend, hoặc script PowerShell/Make 1 lệnh `dev` cho .NET + Backend).
   - Viết script `preflight` kiểm tra môi trường trước khi chạy (SDK version, file `.env`, cổng DB local nếu dùng Postgres `5433`).
   - Cấu hình cổng chặn `verify` (build cảnh báo = lỗi / typecheck + lint/analyzer + i18n check + test).
2. **DI Container, Config Validation & Structured Logging:**
   - Thiết lập Dependency Injection chuẩn; validate 100% biến môi trường / file cấu hình bằng schema (fail-fast hoặc tự sao lưu & khôi phục default nếu config user bị hỏng).
   - Thiết lập Structured Logging xoay vòng file cục bộ (Serilog / tracing / pino) lưu trong thư mục AppData chuẩn của OS, gắn `correlationId`, tự động ẩn thông tin nhạy cảm, có Global Unhandled Exception Handler (UI thread + Background thread) ghi crash dump sạch trước khi báo người dùng.
   - Cơ chế **Single-Instance Lock** (Mutex/Lockfile) — nếu user mở lần 2 sẽ kích hoạt cửa sổ hiện tại lên phía trước thay vì chạy trùng gây khóa DB.
3. **Database, Append-only Migration & Idempotent Seed:**
   - Triển khai đầy đủ schema từ `docs/03-database-storage-schema.md`.
   - Nếu SQLite: bật `WAL`, `foreign_keys=ON`, `busy_timeout`, tự động sao lưu file `.db` trước khi chạy migration mới.
   - Nếu PostgreSQL: cấu hình Drizzle/EF Core + `.env.example` không chứa mật khẩu thật.
   - Tạo migration `0001` theo nguyên tắc **append-only** và script `seed` **idempotent** chạy lặp nhiều lần không lỗi.
4. **Kiểm chứng Phase 1:** Chạy thực tế migrate, seed 2 lần liên tiếp, chạy build/typecheck và khởi chạy app thành công bằng 1 lệnh duy nhất (cửa sổ mở lên mượt, ghi log đúng thư mục AppData, không crash).