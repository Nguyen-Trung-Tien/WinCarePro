# 🚀 WinCare Pro v7.0.0 (Codename: Sirius)

<div align="center">
  <img src="src/Assets/Square150x150Logo.scale-200.png" alt="WinCare Pro Logo" width="110" height="110" />

  <h3>Bộ Công Cụ Chăm Sóc, Dọn Dẹp &amp; Bảo Trì Windows Tinh Gọn (Lean Production)</h3>
  <p>
    Xây dựng trên nền tảng <b>.NET 10.0 LTS</b>, <b>WinUI 3 (Windows App SDK 2.2.0)</b> và <b>SQLite 3 WAL</b> theo kiến trúc <b>6 + 1 Workspaces</b> — an toàn hệ điều hành, không snake-oil, không hiệu ứng GPU thừa.
  </p>

  <p>
    <a href="https://github.com/Nguyen-Trung-Tien/WinCarePro/actions/workflows/ci.yml">
      <img src="https://github.com/Nguyen-Trung-Tien/WinCarePro/actions/workflows/ci.yml/badge.svg" alt="Build &amp; Test (CI)" />
    </a>
    <img src="https://img.shields.io/badge/.NET-10.0_LTS-512BD4?style=flat-square&logo=.net&logoColor=white" alt=".NET 10.0 LTS" />
    <img src="https://img.shields.io/badge/WinUI_3-2.2.0-0078D4?style=flat-square&logo=windows" alt="WinUI 3" />
    <img src="https://img.shields.io/badge/SQLite_3-WAL-003B57?style=flat-square&logo=sqlite&logoColor=white" alt="SQLite 3 WAL" />
    <img src="https://img.shields.io/badge/Platform-Windows_10%2F11_x64-0078D6?style=flat-square&logo=windows" alt="Windows 10/11 x64" />
    <img src="https://img.shields.io/badge/Tests-508%2F508_Passed-10B981?style=flat-square" alt="508/508 Tests Passed" />
  </p>
</div>

---

## 📖 Tổng Quan (Zero Snake-Oil)

**WinCare Pro v7.0.0 (Sirius)** theo đuổi triết lý **Lean Production**:
- **Không rủi ro OS / PUP:** Chỉ thực hiện các tác vụ bảo trì minh bạch, có kiểm soát (`SafePathGuard`, `SafeRegistryGuard` + `RegistryBackupEngine` cho `App Uninstaller`, `ServiceSafetyService`).
- **Nhẹ tài nguyên thực tế:** Dùng `Mica Alt + Surface Elevation` (tự động fallback sang `Solid` khi cửa sổ không active hoặc OS tắt hiệu ứng trong suốt), hủy `CancellationTokenSource` và tạm dừng animation khi chuyển Tab, đồng thời gọi `TrimProcessMemory()` cho riêng tiến trình WinCare khi thu nhỏ xuống System Tray (`<= 15 MB`).
- **Khóa xung đột & Telemetry tập trung:** `SystemMaintenanceMutex` điều phối tuần tự các tác vụ nặng (`CONFLICT_MAINTENANCE_BUSY`), còn `TelemetryHubService` là nguồn polling duy nhất cho Dashboard và Desktop HUD Widget.

---

## 📐 Kiến Trúc 4 Tầng & Điều Phối Lõi

```mermaid
graph TD
    classDef ui fill:#1e1b4b,stroke:#8b5cf6,stroke-width:2px,color:#fff;
    classDef vm fill:#0f172a,stroke:#06b6d4,stroke-width:2px,color:#fff;
    classDef engine fill:#14532d,stroke:#22c55e,stroke-width:2px,color:#fff;
    classDef infra fill:#451a03,stroke:#f59e0b,stroke-width:2px,color:#fff;

    UI["Presentation (WinUI 3)<br/>6 + 1 Workspaces (Lazy Tabs) • Desktop HUD Widget • Command Palette (Ctrl+K)"]:::ui
    VM["ViewModels (CommunityToolkit.Mvvm)<br/>RunOnUI() • WeakReferenceMessenger • CancellationTokenSource per Tab"]:::vm
    ENG["Engines (Pure C# 13, Zero WinUI)<br/>SystemMaintenanceMutex • JunkCleaner • DiskAnalyzer • SmartHealth • Uninstall • Startup • Services • SystemEngine • Network • DefenderPrivacy"]:::engine
    INFRA["Infrastructure &amp; Native Shields<br/>TelemetryHubService • SafePathGuard • SafeRegistryGuard • RegistryBackupEngine • ServiceSafetyService • ProcessRunner (ArgumentList) • CryptoHelper (DPAPI) • SQLite WAL (audit_logs)"]:::infra

    UI --> VM --> ENG --> INFRA
```

---

## 🧩 6 + 1 Workspaces & 2 Global Overlays

### Sidebar Workspaces (6 Core + 1 Settings)

| # | Workspace | Các Tab & Chức năng thực tế |
| :---: | :--- | :--- |
| **1** | **Dashboard & Health Advisor** | Telemetry CPU/RAM/Disk qua `Circular Ring Gauge`, thẻ đề xuất **Health Advisor** nhúng trực tiếp, 1-Click Smart Care an toàn |
| **2** | **Cleanup & Disk** | `Junk Cleaner` • `Disk Analyzer` • `S.M.A.R.T` |
| **3** | **Apps & Updates** | `App Uninstaller` (kèm quét tàn dư & sao lưu Registry) • `Software Updater (winget)` |
| **4** | **Startup & Services** | `Startup Impact` (`StartupApproved` toggle) • `Services` (bảo vệ dịch vụ lõi qua `ServiceSafetyService`) |
| **5** | **System Repair** | `SFC` • `DISM` • `WinSxS` • `Create Restore Point` |
| **6** | **Network & Privacy** | `Network & DNS` (Live Monitor, Ping, DNS 1-Click, App Sockets, Quick Rescue) • `Defender & Privacy` |
| **7** | **Settings & Audit Logs** | `General & Theme` (`vi-VN`/`en-US`) • `Auto-Care Scheduler` • `Audit Logs` (SQLite WAL) • `Updates` |

### 2 Global Overlays
- **Desktop HUD Widget:** Cửa sổ nổi gọn nhẹ hiển thị CPU/RAM từ `TelemetryHubService` (tự tạm dừng polling khi ẩn), bật/tắt từ TitleBar hoặc System Tray.
- **Command Palette (`Ctrl+K`):** Tìm nhanh và nhảy thẳng vào từng Workspace hoặc Tab con.

---

## 🛡️ Bảo Mật & Hiệu Năng (Verified in Code)

- **Native Interop `[LibraryImport]`:** Toàn bộ P/Invoke Win32 sử dụng source-generated `[LibraryImport]` (không dùng `[DllImport]`).
- **Zero Command Injection:** Mọi lệnh CLI chạy qua `ProcessRunner` với `ArgumentList` và `InputSanitizer` (cấm nối chuỗi `cmd.exe /c`).
- **Quản lý bộ nhớ khi chạy nền:** Gọi `TrimProcessMemory()` cho tiến trình WinCare khi thu nhỏ xuống System Tray (`<= 15 MB` background RAM).
- **On-Demand UAC:** Chỉ yêu cầu quyền Administrator khi thực thi tác vụ cần thiết (SFC/DISM, Service control, HKLM).
- **NuGetAudit:** Kiểm tra lỗ hổng gói phụ thuộc trong quy trình build (`verify.ps1`).

---

## 🛠️ Tech Stack Thực Tế (`Directory.Packages.props` & `.csproj`)

| Thành phần | Phiên bản |
| :--- | :--- |
| **.NET Target Framework** | `.NET 10.0` (`net10.0-windows10.0.26100.0`) |
| **Windows App SDK (WinUI 3)** | `2.2.0` (`WindowsAppSDKSelfContained=true`) |
| **Windows SDK BuildTools** | `10.0.26100.7705` |
| **CommunityToolkit.Mvvm** | `8.3.2` |
| **Microsoft.Extensions.DependencyInjection** | `10.0.2` |
| **Microsoft.Data.Sqlite / SQLitePCLRaw** | `10.0.9` / `3.0.5` (WAL Mode) |
| **LiveChartsCore.SkiaSharpView.WinUI** | `2.0.5` |
| **TaskScheduler** | `2.12.2` |
| **xUnit / Microsoft.NET.Test.Sdk** | `2.9.3` / `17.13.0` |

---

## ⚡ Cài Đặt, Chạy, Kiểm Định & Đóng Gói

### Yêu cầu
- Windows 10 (1809+) / Windows 11 (x64)
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Các lệnh vận hành
```powershell
# 1. Chạy ứng dụng từ thư mục gốc
.\run.ps1

# 2. Kiểm định toàn diện (Preflight + Quiet Build 0 Warnings + NuGetAudit + i18n Parity + Tests)
.\verify.ps1

# 3. Đóng gói bản Self-Contained x64 hoặc bộ cài đặt Inno Setup
.\publish.bat
.\publish_installer.bat
```

### Kết quả kiểm thử thực tế (`WinCarePro.Tests`)
```text
Passed!  - Failed:     0, Passed:   508, Skipped:     0, Total:   508, Duration: 4 s
```

---

## 📚 Tài Liệu Liên Quan
- [Trung tâm Tài liệu Kỹ thuật (docs/README.md)](docs/README.md)
- [Chỉ mục Ký hiệu & Kiến trúc (docs/00_AI_SYMBOL_INDEX.md)](docs/00_AI_SYMBOL_INDEX.md)
- [Nhật ký Phát hành (RELEASE_NOTES.md)](RELEASE_NOTES.md)
- [Quy chuẩn AI Agent (AGENTS.md)](AGENTS.md)
