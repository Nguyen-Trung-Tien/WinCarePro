# PHASE 2 — CORE LOGIC, ASYNC BACKGROUND WORKERS, OS VAULT & ERROR/IPC CONTRACT

Đọc `docs/02-security-privilege-rbac.md`, `docs/04-ipc-api-contract-errors.md` và `.agents/rules/`. Triển khai tầng Core Business, bảo mật bản địa và hợp đồng giao tiếp giữa UI và Core/Backend.

1. **Error Dictionary & Typed Contract:**
   - Triển khai bộ `ERROR_CODES` dùng chung (1 nguồn sự thật) và `Result<T, AppError>` / Response Envelope chuẩn. **Tuyệt đối không trả chuỗi thông báo lỗi cứng từ tầng Core/Backend lên UI.**
   - Nếu dùng IPC (Tauri/Electron) hoặc HTTP API (`THICK_CLIENT_SERVER`): sinh và đồng bộ types tự động giữa 2 phía, validate 100% đầu vào bằng schema (Zod/Serde/FluentValidation).
2. **Bảo mật OS & Quản lý Quyền:**
   - Triển khai `SecretStorePort` bọc OS-native Vault (Windows DPAPI / Credential Manager, macOS Keychain, Linux Secret Service) — cấm lưu secret dạng plaintext.
   - Triển khai `FileSystemGuard` chống Path Traversal, kiểm tra kích thước & quyền ghi trước khi thao tác file.
   - Nếu có đa vai trò hoặc Backend API: triển khai Auth (Argon2id + Token Rotation) + RBAC + Scope check chống IDOR + `audit_logs` append-only.
   - Nếu `INFRA_MODE` không Docker/không Redis: dùng Adapter cục bộ (`pg-boss` / in-process Channel Queue + In-Memory LRU Cache) ẩn sau Interface/Port chuẩn.
3. **Async Engine & Chống treo UI:**
   - Xây dựng `BackgroundTaskRunner` hỗ trợ chạy song song có giới hạn concurrency, báo tiến độ (`IProgress` / Event stream), hỗ trợ **Cancel giữa chừng** (`CancellationToken` / `AbortController`) và dọn dẹp tài nguyên sạch khi hủy.
   - Đảm bảo mọi truy vấn DB dùng Transaction khi ghi nhiều bảng và cơ chế chống xung đột (`version` / lock).
4. **Kiểm chứng Phase 2:** Chạy Unit + Integration Tests xác minh: Core logic đúng, SecretStore mã hóa/giải mã hoạt động, Hủy tác vụ giữa chừng không leak handle, và mọi lỗi trả đúng `error.code`.