# PHASE 0 — FULL-STACK DESKTOP ARCHITECTURE, THEME ADVISOR, SECURITY & AGENT GOVERNANCE (DOCS-FIRST)

## 0. KHAI BÁO DỰ ÁN DESKTOP (Điền thông tin hoặc để "AUTO" để AI đề xuất tối ưu)
- **REPO_MODE:** `GREENFIELD` (tạo mới từ đầu) | `BROWNFIELD_UPGRADE` (quét toàn bộ code/tài liệu hiện có trong repo để phân tích và thiết kế lại hoàn hảo)
- **DESKTOP_TOPOLOGY (Chọn 1):**
  - `LOCAL_EMBEDDED` (Core Services + Embedded DB SQLite WAL + Background Worker chạy nội bộ, không cần server ngoài)
  - `HYBRID_OFFLINE_SYNC` (Local SQLite WAL làm chính + Sync Engine đồng bộ nền với Server API khi có mạng)
  - `THICK_CLIENT_SERVER` (Desktop Client + Backend API riêng + PostgreSQL local `localhost:5433`, không Docker/không Redis, khởi chạy 1 lệnh)
- **DESKTOP_STACK (Chọn 1 Option hoặc ghi stack cụ thể — luôn ưu tiên bản Latest Stable LTS):**
  - *Option 1 (Windows Native — Khuyên dùng):* `C# .NET 10 LTS (Latest Stable LTS — cấm dùng .NET 8/9 đã EOL hoặc bản Preview/STS chưa ổn định) + WinUI 3 (Windows App SDK Stable mới nhất) + MVVM (CommunityToolkit.Mvvm Source Generators) + SQLite WAL (Microsoft.Data.Sqlite + SQLitePCLRaw.bundle_e_sqlite3 mới nhất, hoặc bundle_e_sqlcipher nếu lưu dữ liệu nhạy cảm)`
  - *Option 2 (Cross-Platform Native):* `C# .NET 10 LTS + Avalonia UI (Stable mới nhất) + MVVM (CommunityToolkit.Mvvm) + SQLite WAL`
  - *Option 3 (Hybrid Siêu nhẹ):* `Tauri v2 (Rust Stable mới nhất) + React 19 / TypeScript Strict + Tailwind CSS + SQLite WAL`
  - *Option 4 (Hybrid Node):* `Electron (LTS mới nhất) + React 19 / TypeScript Strict + Typed IPC + SQLite WAL`
  - *Backend riêng (chỉ điền nếu là `HYBRID_OFFLINE_SYNC` hoặc `THICK_CLIENT_SERVER`):* [VD: NestJS (TS Strict) + Drizzle ORM + PostgreSQL 5433 / .NET 10 Web API / hoặc `NONE`]
- **DEPENDENCY_SECURITY_POLICY (Khóa bảo mật phiên bản bắt buộc):**
  - Nếu dùng `.NET`: Bắt buộc dùng **Central Package Management (`Directory.Packages.props`)** đồng bộ phiên bản gói Stable mới nhất toàn Solution; bật **`NuGetAudit`** (`NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, fail build trên `NU1902;NU1903;NU1904`) trong `Directory.Build.props`; chạy `dotnet list package --vulnerable --include-transitive` trong cổng `verify`.
  - Nếu dùng Node/Rust: Bắt buộc khóa lockfile, chạy `pnpm audit --audit-level=moderate` / `cargo audit` trong cổng `verify`.
  - Khai báo rõ chiến lược cập nhật runtime cho máy người dùng (**Framework-Dependent** tận dụng Windows Update hay **Self-Contained** kèm cơ chế Auto-Update như MSIX App Installer / Velopack) trong ADR.
- **INFRA_MODE (nếu có Backend riêng):** `LOCAL_ZERO_DOCKER` (KHÔNG Docker, KHÔNG Redis; PostgreSQL local `localhost:5433`, chỉ đọc qua `.env`, cấm hardcode mật khẩu; chạy đồng thời bằng 1 lệnh) | `NONE`
- **PRIVILEGE_MODE:** `STANDARD_USER` (chạy quyền user thường) | `ON_DEMAND_ELEVATION` (chỉ xin quyền Admin/UAC cô lập cho đúng tác vụ hệ thống đặc thù)
- **Tên dự án & Mục tiêu:** [Mô tả ngắn hoặc "Tự phân tích từ repo hiện tại"]
- **Tính năng cốt lõi (MVP):** [Liệt kê 8–15 module chính hoặc "AUTO thiết kế đầy đủ theo bài toán"]
- **Vai trò người dùng (Roles):** [VD: SINGLE_OWNER / hoặc ADMIN, MANAGER, STAFF]
- **Ngôn ngữ (i18n):** `vi` <-> `en` (Mặc định: `vi`)
- **Phong cách UI (Chọn 1 Backbone + 1 Accent, hoặc ghi "AUTO"):**
  - *Backbone:* `Bento Grid UI` | `Modern Minimalism UI` | `Pure Minimalism UI` | `Dark Mode Elevation UI` | `Spatial UI`
  - *Accent:* `Liquid Glass UI` | `Glassmorphism 2.0` | `Progressive Blur UI` | `Light Rays UI` | `Claymorphism UI` | `3D Soft Realism UI` | `Neumorphism UI` | `Skeuomorphism UI` | `Glassmorphism 1.0`

## BƯỚC 0.5 — TƯ VẤN & CHỐT CHỦ ĐỀ THEME THIẾT KẾ DESKTOP (BẮT BUỘC TRƯỚC KHI VIẾT DESIGN SYSTEM)
Nếu mục "Phong cách UI" để `AUTO` (hoặc lựa chọn hiện tại có rủi ro hiệu năng/A11y/UX trên Desktop), hãy đóng vai Senior UI/UX Architect thực hiện:
1. **Phân tích đặc thù Desktop của dự án:** Mật độ dữ liệu, thời lượng mở cửa sổ liên tục, chất liệu bản địa OS (Mica / Mica Alt / Acrylic trên Windows 11, Vibrancy trên macOS, hoặc Surface Elevation thuần), mức tiêu thụ GPU/Pin và hành vi khi cửa sổ mất focus (*Inactive Window*).
2. **Đề xuất đúng 2 Phương án Theme cụ thể** phối theo công thức `1 Backbone + 1 Accent` từ bộ 14 style:
   - **Phương án A:** Chuẩn Production, hiệu năng 60fps & độ đọc tối ưu nhất.
   - **Phương án B:** Khác biệt thị giác, giàu dấu ấn sản phẩm hơn.
3. **Mỗi phương án bắt buộc ghi rõ 6 thông số kỹ thuật cứng (cấm mô tả mơ hồ):**
   - Cặp Style (`Backbone + Accent`) và phạm vi áp dụng (vùng nào giữ phẳng sạch để tránh tụt FPS/rớt A11y — cấm bọc bảng dữ liệu lớn bằng Glassmorphism/Neumorphism).
   - Bảng màu thực tế (mã HEX cho Light Mode, Dark Mode và trạng thái Window Inactive: Canvas, Surface Level 0/1/2/3, Border hairline `1px`, Text Primary/Secondary, Brand Accent, Semantic Status đạt WCAG AA).
   - Typography hỗ trợ đầy đủ dấu tiếng Việt sắc nét ở mọi mức DPI (`100%–200%`) + bắt buộc `tabular-nums` cho toàn bộ số liệu kỹ thuật/tài chính.
   - Cấu trúc lưới bất đối xứng cho từng màn hình chính (cấm chia 4 thẻ bằng nhau đại trà).
   - Công thức chất liệu/elevation/shadow/blur (kèm fallback màu solid khi OS tắt hiệu ứng trong suốt) và thông số Animation/Spring tôn trọng cài đặt giảm chuyển động của OS.
   - Trade-offs về RAM/GPU, tương phản và khả năng bảo trì.
4. **Chốt phương án tối ưu nhất** *(hoặc ghi chú: nếu muốn tôi duyệt trước khi viết `docs/`, hãy trình bày Phương án A & B rồi DỪNG LẠI chờ tôi chọn)* và khóa toàn bộ token vào `docs/05-design-system-ui-spec.md`.

## 1. QUY TẮC KHÓA CỨNG CỦA PHASE 0
1. **DOCS-FIRST ONLY:** Trong Phase này, **CHỈ tạo/cập nhật tài liệu trong `docs/` và hệ thống quản trị AI trong `.agents/` (+ `AGENTS.md`, `CLAUDE.md`, `.cursor/rules/00-agents-rule.mdc`, `.github/copilot-instructions.md`)**. KHÔNG viết code ứng dụng ở Phase 0.
2. **PHẢN BIỆN KIẾN TRÚC BẮT BUỘC:** Phân tích thẳng các rủi ro cốt tử của Desktop (UI Thread Freeze, Memory/Handle Leak, khóa SQLite đồng thời / Postgres race condition, bảo mật file `.db`/`.db-wal` & secret cục bộ, lỗi đóng gói Self-Contained bị cũ runtime, nâng quyền UAC, Multi-DPI) trong mục `Architectural Critique & Trade-offs` trước khi chốt thiết kế.
3. **CHỐNG GIAO DIỆN ĐẠI TRÀ (ANTI-SLOP):** Mọi token, layout, 5 trạng thái UI, phím tắt, dialog và hiệu ứng phải đặc tả bằng thông số kỹ thuật rõ ràng, không dùng từ ngữ chung chung.

## 2. DANH MỤC 8 TÀI LIỆU BẮT BUỘC TRONG `docs/`

### `docs/00-project-brief.md`
- Tầm nhìn, User Personas, Scope MVP vs Phase sau, `DESKTOP_TOPOLOGY` + `DESKTOP_STACK` đã chốt, KPI kỹ thuật (Cold Start < 2s, RAM budget, 60fps scroll, Zero UI freeze) và mục **Architectural Critique & Trade-offs**.

### `docs/01-prd-functional-specs.md`
- **Functional Requirements:** Chi tiết từng module (User Flows, Acceptance Criteria đo lường được, Business Rules, State Machine, Edge Cases).
- **Non-Functional Requirements:** Hiệu năng, Bộ nhớ, Độ bền Offline, Multi-DPI (`100% / 125% / 150% / 200%`), Bảo mật cục bộ & mạng, Keyboard-first Accessibility (WCAG 2.1 AA).

### `docs/02-security-privilege-rbac.md`
- **Bảo mật Secret cục bộ:** Bắt buộc lưu token/key/password qua két hệ điều hành (**Windows DPAPI / Credential Manager**, macOS Keychain, Linux Secret Service) — cấm tuyệt đối plaintext trong JSON/SQLite/Settings.
- **Bảo vệ File & Input:** Chuẩn hóa `Path.GetFullPath()` + kiểm tra thư mục gốc chống Path Traversal; Parameterized Queries 100% + whitelist cột `ORDER BY` chống SQLi; validate 100% payload IPC (nếu Tauri/Electron).
- **Privilege & RBAC:** Quy tắc cô lập tác vụ UAC (nếu `ON_DEMAND_ELEVATION`); ma trận phân quyền `Role x Resource x Action` + Scope check ở Server chống IDOR (nếu có Backend/đa người dùng); bảng `audit_logs` append-only cho thao tác nhạy cảm.
- **Chuỗi cung ứng gói (Supply Chain):** Chốt cấu hình `Directory.Packages.props`, `Directory.Build.props` (`NuGetAudit`), và quy trình kiểm tra CVE trước khi phát hành.

### `docs/03-database-storage-schema.md`
- **Mermaid ERD** hoàn chỉnh toàn hệ thống.
- Đặc tả từng bảng: cột, kiểu chuẩn (`uuid`/`text` ID, ISO-8601 UTC / `timestamptz`, kiểu chính xác/`numeric` cho tiền tệ — **cấm `float`/`double` cho tiền**), `NOT NULL`, `UNIQUE`, `CHECK`, `ENUM`, khóa ngoại `ON DELETE RESTRICT / CASCADE`.
- **Cấu hình SQLite chuẩn Production (nếu có SQLite):** Bắt buộc `PRAGMA journal_mode=WAL`, `PRAGMA synchronous=NORMAL`, `PRAGMA foreign_keys=ON`, `PRAGMA busy_timeout=5000`; tự động sao lưu file `.db` trước khi chạy migration mới; ghi rõ có cần **SQLCipher (AES-256)** cho dữ liệu nhạy cảm hay không (vì WAL không tự mã hóa dữ liệu).
- **Indexing & Concurrency:** Index mọi FK, composite index theo truy vấn thật, partial index cho soft-delete (`WHERE deleted_at IS NULL`), Transaction khi ghi nhiều bảng, Optimistic Locking (`version`) chống xung đột.
- **Migration, Seed & User Config:** Migration **append-only** (cấm sửa file migration đã chạy), Seed **idempotent**, file cấu hình cục bộ có `schemaVersion` + cơ chế tự sao lưu & khôi phục default nếu file JSON bị hỏng.

### `docs/04-ipc-api-contract-errors.md`
- Chuẩn hóa kết quả giữa tầng UI và Core/Backend: `Result<T, AppError>` (nội bộ) và Envelope `{ success, data, meta }` / `{ success: false, error: { code, details, correlationId } }` (IPC/HTTP).
- **Core/Backend CẤM trả thông báo lỗi văn bản cứng cho user.** Lập từ điển `ERROR_CODES` đầy đủ (`IO_*`, `OS_PERM_*`, `DB_*`, `VALIDATION_*`, `SYNC_*`, `AUTH_*`, `RBAC_*`, `CONFLICT_*`, `INTERNAL_*`) ánh xạ 1-1 sang key dịch i18n ở UI.
- Liệt kê toàn bộ Application Services / IPC Commands / HTTP Endpoints + cơ chế sinh types tự động nếu tách tiến trình.

### `docs/05-design-system-ui-spec.md`
- Khóa toàn bộ Design Tokens (Light/Dark/High-Contrast/Window Inactive), Typography và chất liệu OS từ **Bước 0.5**.
- **Window, Multi-DPI & Anti-Scroll Contract:** Custom TitleBar (vùng kéo thả chuẩn, không đè nút min/max/close), `MinWidth`/`MinHeight` an toàn, khôi phục vị trí/kích thước cửa sổ hợp lệ khi màn hình phụ bị tháo; **cấm tuyệt đối double scroll dọc và tràn ngang**; **bắt buộc UI Virtualization** cho mọi danh sách lớn (`> 50` phần tử).
- **Icon, Animation & Feedback Rules:** **0 Emoji** trong giao diện sản phẩm — dùng 100% bộ icon vector đồng nhất (Fluent System Icons / `lucide-react`). Motion dứt khoát (150–250ms), tự động tắt/giảm theo cài đặt OS. Quy chuẩn phản hồi: Inline Validation, Toast/InfoBar, Progress Bar có nút **Cancel** (`CancellationToken`), `ConfirmDialog` (thao tác xóa/hệ thống), Loading Skeleton (cấm spinner chặn cứng cửa sổ).
- **Desktop Ergonomics:** Bảng phím tắt toàn cục (`Ctrl+K` Command Palette, `Ctrl+S`, `Ctrl+,` Settings, `F5`, `Esc`), Context Menu chuột phải, Single-Instance behavior, System Tray (nếu phù hợp).

### `docs/06-page-by-page-blueprint.md`
- Đặc tả chi tiết **TỪNG MÀN HÌNH / WINDOW / DIALOG** (Dashboard, các màn hình nghiệp vụ chính, Chi tiết, Settings, Logs & Diagnostics, About/Updates, Error/Permission Fallback):
  - Navigation Route / ViewModel, bố cục thích ứng 3 ngưỡng cửa sổ (Compact / Medium / Expanded — cấm copy 1 bảng đơn điệu cho mọi trang).
  - Danh sách Controls/Components lắp ghép từ `ui/` và `shared/`.
  - **5 Trạng thái UI bắt buộc:** Loading Skeleton khớp bố cục thật / Empty State kèm CTA / Filtered Empty kèm nút Reset / Error State (`error.code` đã dịch + nút copy `correlationId` + Retry) / Populated + Background Progress (kèm nút Hủy).
  - **Popups & Edge Cases:** `ConfirmDialog`, Dirty State Guard (cảnh báo khi đóng cửa sổ/chuyển trang lúc đang sửa dở), xử lý file bị tiến trình khác khóa, thiếu quyền OS, mất mạng (nếu có sync/API), xung đột `409`.

### `docs/07-roadmap-implementation.md` & `docs/adr/`
- Kế hoạch triển khai Phase 1 → Phase 5 kèm Definition of Done đo lường được.
- Viết tối thiểu 4 ADR:
  - `docs/adr/ADR-001-desktop-topology-and-runtime-lts-security.md` (chốt `.NET 10 LTS` / stack LTS, `NuGetAudit`, chiến lược cập nhật runtime Framework-Dependent vs Self-Contained + Auto-Update).
  - `docs/adr/ADR-002-async-threading-cancellation-and-memory-lifecycle.md`.
  - `docs/adr/ADR-003-storage-wal-encryption-and-migration-safety.md`.
  - `docs/adr/ADR-004-zero-docker-local-dev-and-1-command-run.md` (nếu có Backend riêng hoặc script dev 1 lệnh).

## 3. HỆ THỐNG `.agents/` & MULTI-IDE GOVERNANCE
Khởi tạo đầy đủ:
1. `.agents/rules/00-architecture.md`: Clean/MVVM Architecture (Domain không import UI Framework hay DB driver; View/Code-behind không chứa business logic).
2. `.agents/rules/01-code-standards-threading.md`: Strict typing (`Nullable=enable`, `TreatWarningsAsErrors=true` hoặc TS Strict), cấm `.Result`/`.Wait()` chặn UI Thread, bắt buộc `CancellationToken` & giải phóng `IDisposable`/EventHandler/Timer chống memory leak.
3. `.agents/rules/02-desktop-ui-anti-slop.md`: Design Tokens, Anti-double-scroll, Multi-DPI, UI Virtualization, 5 UI states, 0 Emoji, Keyboard shortcuts.
4. `.agents/rules/03-security-permissions.md`: OS Vault, Path Traversal, SQLi/IPC guard, `NuGetAudit` gate, và **File Permission Matrix 4 Tier**:
   - Tier 1 (Read/Write): `src/`, `docs/`, `tests/`, `Strings/` hoặc `messages/`
   - Tier 2 (Create-Only): `database/migrations/` (cấm tuyệt đối sửa/xóa migration cũ)
   - Tier 3 (Read-Only trừ khi user yêu cầu rõ): `.agents/rules/`, `Directory.Build.props`, `Directory.Packages.props`, CI configs
   - Tier 4 (Deny-All): `.env`, `.env.local`, signing certificates (`.pfx`/`.snk`), private keys (cấm đọc, ghi, in log, hardcode)
5. `.agents/rules/04-git-quality-gates.md`: Conventional Commits, lệnh `verify` (build + audit CVE + i18n check + test).
6. Bộ 5 Skills trong `.agents/skills/` (`core-service-module`, `desktop-ui-feature`, `db-migration-safe`, `i18n-sync`, `desktop-qa-memory-audit`) đúng cấu trúc chuẩn: `SKILL.md`, `references/`, `scripts/`, `examples/`, `resources/`.
7. Đồng bộ entrypoint: `AGENTS.md`, `CLAUDE.md`, `.cursor/rules/00-agents-rule.mdc`, `.github/copilot-instructions.md` trỏ về `.agents/rules/`.

## 4. ĐẦU RA PHASE 0
- Báo cáo tóm tắt: `DESKTOP_TOPOLOGY`, `DESKTOP_STACK` (kèm phiên bản LTS), phương án Theme đã chốt, danh sách file đã tạo và các rủi ro kỹ thuật đã khóa.
- Dừng lại chờ xác nhận trước khi sang Phase 1.