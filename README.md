# 🚀 WinCare Pro Suite v6.2.0 (Codename: Altair)

<div align="center">
  <img src="src/Assets/Square150x150Logo.scale-200.png" alt="WinCare Pro Logo" width="120" height="120" style="border-radius: 24%; box-shadow: 0 10px 25px rgba(0, 120, 212, 0.45); margin-bottom: 20px;" />

  <h3>Hệ Thống Tối Ưu Hóa, Dọn Dẹp & Bảo Trì Windows Toàn Diện Thế Hệ Mới</h3>
  <p align="center">
    Bộ công cụ chăm sóc, dọn rác, sửa lỗi và tăng tốc máy tính mã nguồn mở cao cấp được xây dựng trên nền tảng <b>Aura Glassmorphic Fluent 2.0 (WinUI 3 / Windows App SDK 2.2.0)</b> kết hợp sức mạnh vượt trội của <b>.NET 10.0, Windows Composition API & SQLite WAL</b>.
  </p>

  <p align="center">
    <a href="https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v6.2.0/WinCareProSetup.exe">
      <img src="https://img.shields.io/badge/Download-Latest%20Release%20v6.2.0-blueviolet?style=for-the-badge&logo=windows&logoColor=white&color=7F56D9" alt="Download WinCare Pro v6.2.0" />
    </a>
  </p>

  <p align="center">
    <a href="https://github.com/Nguyen-Trung-Tien/WinCarePro/actions/workflows/ci.yml">
      <img src="https://github.com/Nguyen-Trung-Tien/WinCarePro/actions/workflows/ci.yml/badge.svg" alt="Build & Test (CI)" />
    </a>
    <img src="https://img.shields.io/badge/.NET-10.0-blueviolet?style=flat-square&logo=.net&logoColor=white&color=7F56D9" alt=".NET 10.0" />
    <img src="https://img.shields.io/badge/UI_Framework-WinUI_3-0078D4?style=flat-square&logo=windows" alt="WinUI 3" />
    <img src="https://img.shields.io/badge/Database-SQLite_3_(WAL)-003B57?style=flat-square&logo=sqlite&logoColor=white" alt="SQLite 3" />
    <img src="https://img.shields.io/badge/Architecture-Modular_MVVM-008080?style=flat-square" alt="MVVM Pattern" />
    <img src="https://img.shields.io/badge/OS_Support-Windows_10_%2F_11-0078D6?style=flat-square&logo=windows" alt="Windows 10/11" />
    <img src="https://img.shields.io/badge/Security-Zero--Bug%20Hardened-green?style=flat-square&logo=shield" alt="Zero-Bug Hardened" />
  </p>
</div>

---

## 📖 Tổng Quan Dự Án

**WinCare Pro v6.2.0 (Codename: Altair)** là phiên bản nâng cấp toàn diện với **Kiến Trúc Aura Fluidic Unified**, đồng bộ 100% component & Dark/Light theme tokens, GPU Composition Motion mượt mà trên mọi phân hệ, tích hợp động cơ **AI Diagnostic Sentinel Engine** tự động phát hiện và khắc phục sự cố, cùng hệ thống quản lý ứng dụng chuyên sâu. Phiên bản hoàn tất 100% việc chuyển đổi các hàm gọi hệ thống Win32 sang **source-generated `[LibraryImport]`** siêu tốc, tối ưu hóa triệt để tài nguyên RAM/CPU, tăng cường chuẩn **Zero-Trust Registry & Services Protection** với sao lưu tự động `RegistryBackupEngine.BackupKey()`, giải quyết triệt để các nguy cơ race condition đa trang, và hoàn thiện hiệu ứng chuyển động kính mờ **Fluent 2.0 Aura Glass với Composition Micro-interactions 120 FPS**.

Ứng dụng tích hợp **Trợ lý AI WinCare Engine** chẩn đoán Heuristic không gửi dữ liệu ra ngoài, cửa sổ nổi **Desktop HUD Widget**, hệ thống phòng vệ kép **SafePathGuard** và **SafeRegistryGuard**, cơ chế **Bảo vệ Dịch vụ Hệ thống (Service Safety Whitelist)**, cơ chế hủy tác vụ đa luồng an toàn **CancellationToken Lifecycle**, và khả năng **tự động thu nhỏ RAM nền (< 15MB)** khi chạy ngầm dưới khay hệ thống.

---

## 📐 Kiến Trúc Hệ Thống (Modular MVVM Architecture)

Hệ thống được thiết kế theo mô hình kiến trúc phân lớp chuẩn mực với tính mô-đun hóa cao:

```mermaid
graph TD
    classDef ui fill:#1e1b4b,stroke:#8b5cf6,stroke-width:2px,color:#fff;
    classDef vm fill:#0f172a,stroke:#06b6d4,stroke-width:2px,color:#fff;
    classDef engine fill:#14532d,stroke:#22c55e,stroke-width:2px,color:#fff;
    classDef infra fill:#451a03,stroke:#f59e0b,stroke-width:2px,color:#fff;
    classDef os fill:#701a75,stroke:#ec4899,stroke-width:2px,color:#fff;

    UI["Lớp Giao Diện (Presentation Layer)<br/>• MainWindow, MainPage & Desktop HUD Widget<br/>• 16 Chức năng Pages chuẩn Aura Glass 2.0<br/>• Shimmer Skeleton Loaders & Composition Motion"]:::ui
    VM["Lớp Điều Phối Dữ Liệu (ViewModel Layer)<br/>• DashboardViewModel, JunkViewModel, SecurityViewModel...<br/>• CommunityToolkit.Mvvm, Thread-Safe UI Dispatching<br/>• CancellationTokenSource Navigation Lifecycle"]:::vm
    Engine["Bộ Máy Xử Lý Nghiệp Vụ (Engine Layer)<br/>• AiDiagnosticsEngine, SystemOptimizerEngine<br/>• JunkCleanerEngine, SystemRepairEngine, NetworkEngine"]:::engine
    Infra["Hạ Tầng & Bảo Mật (Infrastructure & Security)<br/>• SafePathGuard (Anti-Traversal & Blacklist Directory Shield)<br/>• SafeRegistryGuard (Root Hive & System Critical Keys Shield)<br/>• ServiceSafetyService (Windows Core Services Whitelist)<br/>• ProcessRunner (Argument-List Safe Process Exec)<br/>• SQLite WAL Database & Caching Layer"]:::infra
    OS["Tầng Hệ Điều Hành (Windows OS Layer)<br/>• Win32 APIs, WMI, Performance Counters, Registry Hives<br/>• Windows Package Manager (winget CLI)"]:::os

    UI <--> |Data Binding & Commands| VM
    VM --> |Invoke Async Tasks with CancellationToken| Engine
    Engine --> |Execute Guarded Operations| Infra
    Infra --> |Direct Interop| OS
```

---

## ✨ 16 Phân Hệ Chức Năng Cốt Lõi (Core Modules)

| STT    | Module                        | Mô tả chi tiết & Điểm nổi bật                                                                                                                                     |
| :----- | :---------------------------- | :---------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **1**  | **📊 Dashboard & Live HUD**   | Giám sát CPU/RAM/Disk/Network thời gian thực, điểm sức khỏe máy tính **Composite Health Score**, thẻ HUD chip trên TitleBar hỗ trợ Tabular figures chống giật số. |
| **2**  | **🤖 AI WinCare Engine**      | Bộ máy chẩn đoán Heuristic phân tích rủi ro phần cứng, dự đoán thời gian đầy ổ C:, phát hiện ứng dụng nghẽn CPU và đề xuất hành động tối ưu hóa 1-Click.          |
| **3**  | **🧹 Junk Cleaner**           | Quét & dọn Temp, Cache, Recycle Bin, Delivery Optimization, Windows Update logs, Memory Dumps kết hợp **SafePathGuard** chống xóa nhầm file hệ thống.             |
| **4**  | **📦 App Uninstaller**        | Gỡ bỏ triệt để ứng dụng Win32 & Microsoft Store (UWP/AppX), quét sâu tàn dư Registry và thư mục sót lại (**Residual Scan & Force Uninstall**).                    |
| **5**  | **🌐 Network Center**         | Đo băng thông mạng thời gian thực, kiểm tra Ping/SpeedTest, đổi DNS an toàn 1-Click (Cloudflare, Google, AdGuard, NextDNS), khôi phục Winsock/TCP-IP.             |
| **6**  | **🛠️ System Repair**          | Tích hợp công cụ SFC (`/scannow`), DISM (`RestoreHealth`), sửa lỗi Windows Update và dọn dẹp kho thành phần WinSxS Component Store an toàn.                       |
| **7**  | **🛡️ Security Shield**        | Kiểm soát trạng thái Windows Defender, tường lửa Firewall, chính sách UAC, tắt Telemetry ngầm và quản lý quyền riêng tư (Camera, Micro, Location).                |
| **8**  | **⚡ System Optimizer**       | Thu hồi bộ nhớ RAM trống tức thì (`EmptyWorkingSet`), tinh chỉnh hiệu ứng thị giác Visual Effects, tối ưu hóa dịch vụ hệ thống và cấu hình Power Plan.            |
| **9**  | **🎮 Gaming Turbo**           | Tăng tốc độ mượt khi chơi game, tự động ưu tiên CPU High Priority cho tiến trình game, bật Ultimate Performance và tạm dừng các tác vụ nền dư thừa.               |
| **10** | **🖱️ Context Menu Manager**   | Tùy biến sâu Menu chuột phải cho Tệp, Thư mục và Desktop trên cả Windows 10 & Windows 11 qua Registry an toàn với khả năng hoàn tác.                              |
| **11** | **📂 Startup & Services**     | Phân tích tác động khởi động (Boot Impact), bật/tắt ứng dụng khởi động cùng Windows và kiểm soát các dịch vụ nền với cảnh báo an toàn.                            |
| **12** | **💾 Disk & Storage Tools**   | Đọc dữ liệu sức khỏe ổ cứng S.M.A.R.T (SSD/HDD), biểu đồ phân tích dung lượng cây thư mục và tìm kiếm tệp tin trùng lặp nội dung.                                 |
| **13** | **🧬 Registry Center**        | Quét và sửa chữa các khóa Registry lỗi, tối ưu hóa Registry Hive, luôn tự động tạo điểm sao lưu `.reg` trước khi thực hiện thay đổi.                              |
| **14** | **🔄 Software Updater**       | Quét và cập nhật hàng loạt các phần mềm đã cài đặt trên máy tính thông qua Windows Package Manager (`winget CLI`) với chế độ Silent Update.                       |
| **15** | **🪟 Desktop HUD Widget**     | Cửa sổ mini nổi mờ kính ghim trên Desktop (`Single-Instance`), hiển thị trực quan thông số CPU, RAM, Disk và tốc độ Download/Upload.                              |
| **16** | **⚙️ Settings & System Care** | Đa ngôn ngữ 100% (**Tiếng Việt / English**), Theme Studio chuyển đổi tức thì (Dark/Light/Cyber), bộ lập lịch bảo trì tự động định kỳ.                             |

---

## 🔒 Tiêu Chuẩn Bảo Mật & Ổn Định (Zero-Bug Security Architecture)

1. **Chống Command Injection Tuyệt Đối:**
   - [ProcessRunner.cs](file:///d:/WinCare/Core/Helpers/ProcessRunner.cs) sử dụng `ProcessStartInfo.ArgumentList` thay vì ghép chuỗi câu lệnh thô (Raw String Concatenation), loại bỏ hoàn toàn nguy cơ chèn mã thực thi độc hại (`&`, `|`, `;`, `powershell -enc`).
2. **Ngăn Chặn Path Traversal & Bảo Vệ Thư Mục Trọng Yếu:**
   - [SafePathGuard.cs](file:///d:/WinCare/Core/Helpers/SafePathGuard.cs) sở hữu danh sách đen toàn diện chặn xóa thư mục gốc hệ thống (`Windows`, `System32`, `Boot`, `WinSxS`, `System Volume Information`, `ProgramData`), bảo vệ các tệp cơ sở dữ liệu đăng nhập nhạy cảm (`Login Data`, `Web Data`, `Local State`, `SAM`, `SECURITY`, `SYSTEM`) và tự động bỏ qua Reparse Points / Junction Symlinks.
3. **Bảo Vệ Registry Cốt Lõi Hệ Thống:**
   - [SafeRegistryGuard.cs](file:///d:/WinCare/Core/Helpers/SafeRegistryGuard.cs) ngăn chặn xóa Root Hives (`HKLM`, `HKCU`), chặn các tiền tố cốt lõi hệ thống (`HKLM\SYSTEM\CurrentControlSet\Control`, `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion`), yêu cầu độ sâu đường dẫn tối thiểu ≥ 3 cấp, và bảo vệ các giá trị khởi động sống còn (`Shell`, `Userinit`).
4. **Bảo Vệ Dịch Vụ Hệ Thống Cốt Lõi:**
   - [ServiceSafetyService.cs](file:///d:/WinCare/Infrastructure/Security/ServiceSafetyService.cs) duy trì danh sách trắng (Whitelist) bảo vệ các dịch vụ nền thiết yếu (`RpcSs`, `DcomLaunch`, `SamSs`, `gpsvc`, `ProfSvc`, `BFE`, `WinDefend`, `CryptSvc`, `PlugPlay`, `RpcEptMapper`), ngăn chặn hành vi vô hiệu hóa nhầm làm hỏng HĐH.
5. **Vòng Đời Hủy Tác Vụ Đa Luồng & An Toàn UI Dispatcher:**
   - 100% các thao tác nền dài hạn (Scan, Repair, Update, Clean) nhận và kiểm tra `CancellationToken`. Khi người dùng chuyển trang hoặc nhấn Hủy, `CancellationTokenSource` được kích hoạt lập tức, ngắt luồng an toàn mà không để sót tác vụ mồ côi (orphaned task).
   - 100% các cập nhật giao diện bất đồng bộ được bảo vệ qua `DispatcherQueue.TryEnqueue`, ngăn chặn triệt để hiện tượng Cross-Thread Exception gây crash ứng dụng.

---

## ⚡ Tối Ưu Hiệu Suất & Tiêu Thụ RAM Nền (High Performance)

- **Cơ Chế Thu Gọn RAM Nền (< 15MB):** Khi ứng dụng được thu nhỏ xuống System Tray, phương thức `TrimProcessMemory()` kích hoạt dọn dẹp Working Set (`EmptyWorkingSet`) và thu gom rác thế hệ 2 (`GC.Collect(2)`), giảm mức chiếm dụng bộ nhớ RAM xuống mức tối thiểu.
- **Tốc Độ Khởi Động Tức Thì (Cold Start < 350ms):** Ứng dụng áp dụng cơ chế Lazy-Loading cho toàn bộ 16 ViewModels, chỉ tải tài nguyên khi người dùng điều hướng tới phân hệ tương ứng.
- **Tabular Numerals Telemetry:** Định dạng số liệu `Typography.NumeralAlignment="Tabular"` giữ cho các số liệu CPU, RAM, Network luôn cân bằng, triệt tiêu hiện tượng giật rung bố cục khi cập nhật ở tần số 120 FPS.

---

## 🛠️ Công Nghệ & Thư Viện Sử Dụng

| Thư viện / Công nghệ      | Phiên bản | Vai trò trong hệ thống                                              |
| :------------------------ | :-------- | :------------------------------------------------------------------ |
| **.NET SDK**              | `10.0`    | Môi trường thực thi thế hệ mới tối ưu bộ nhớ và hiệu năng xử lý.    |
| **Windows App SDK**       | `2.2.0`   | Nền tảng WinUI 3 mang lại giao diện Aura Glassmorphic Fluent 2.0.   |
| **CommunityToolkit.Mvvm** | `8.2.2`   | Chuẩn hóa cấu trúc MVVM, Command Pattern và Data Binding hai chiều. |
| **Microsoft.Data.Sqlite** | `10.0.9`  | Cơ sở dữ liệu SQLite cục bộ lưu trữ nhật ký hoạt động chế độ WAL.   |
| **System.Management**     | `10.0.9`  | Truy vấn WMI lấy thông số phần cứng chuyên sâu.                     |
| **TaskScheduler**         | `2.12.2`  | Đăng ký tác vụ bảo trì tự động định kỳ với Windows Task Scheduler.  |
| **LiveChartsCore**        | `2.0.5`   | Biểu đồ theo dõi tài nguyên phần cứng thời gian thực.               |

---

## 📥 Hướng Dẫn Cài Đặt & Biên Dịch

### Cách 1: Cài đặt từ Bộ đóng gói (Khuyên dùng)

1. Truy cập trang [Releases](https://github.com/Nguyen-Trung-Tien/WinCarePro/releases) hoặc bấm nút **Download** ở đầu bài để tải tệp **`WinCareProSetup.exe`**.
2. Chạy file cài đặt để tiến hành cài đặt ứng dụng.

### Cách 2: Tự biên dịch từ mã nguồn (Dành cho Developer)

#### **Yêu cầu môi trường:**

- **Hệ điều hành:** Windows 10 (Build 19041 trở lên) hoặc Windows 11 (**x64**).
- **SDK & Runtime:** **.NET 10.0 SDK**, Windows App SDK 2.2.0 (tự động khôi phục qua NuGet).
- **IDE (tùy chọn):** Visual Studio 2022 / Visual Studio Code.
- **Đóng gói Installer (tùy chọn):** **Inno Setup 6** (`ISCC.exe`) nếu muốn tạo tệp `WinCareProSetup.exe`.
- **Cấu hình môi trường:** Không yêu cầu tệp `.env`; mọi khóa/cấu hình cục bộ được bảo vệ bằng Windows DPAPI và SQLite 3 WAL tại `%APPDATA%\WinCarePro\wincaredb.db` (log tại `%LocalAppData%\WinCarePro\Logs`).

#### **Các bước thực hiện (1-Bước):**

```powershell
# 1. Clone mã nguồn
git clone https://github.com/Nguyen-Trung-Tien/WinCarePro.git
cd WinCarePro

# 2. Khởi chạy ứng dụng ở chế độ Debug (1 bước)
.\run.ps1
# Hoặc: .\run.bat  |  dotnet run --project src/WinCarePro.csproj -p:Platform=x64

# 3. Chạy cổng kiểm định hợp nhất (Preflight + Quiet Build + NuGetAudit + Full xUnit + i18n/Architecture Guards)
.\verify.ps1
# Hoặc: .\verify.bat
```

---

## 📦 Kịch Bản Đóng Gói & Phát Hành Tự Động

- **Bản độc lập Self-Contained x64 (`.\publish.bat`):** Biên dịch bản Release tự cấp runtime .NET 10 (`win-x64`) kèm thư mục `Assets\` tại `.\PublishOutput\WinCarePro.exe` (chạy độc lập ngoài môi trường dev).
- **Bộ cài đặt chuyên nghiệp (`.\publish_installer.bat`):** Tự động gọi **Inno Setup 6** với kịch bản [setup.iss](file:///d:/WinCare/setup.iss) để đóng gói thành tệp `.\PublishOutput\WinCareProSetup.exe`.

---

## 🏆 Đảm Bảo Chất Lượng & Kết Quả Kiểm Thử (100% Passed)

Toàn bộ **492/492 Unit & Audit Tests** trong bộ kiểm thử `WinCarePro.Tests` đều vượt qua thành công qua `.\verify.ps1`:

```text
Test run for WinCarePro.Tests.dll (.NETCoreApp,Version=v10.0)
Passed!  - Failed: 0, Passed: 492, Skipped: 0, Total: 492
```

---

## 📝 Giấy Phép & Đóng Góp

Dự án được phân phối dưới giấy phép mã nguồn mở. Mọi đóng góp, báo cáo lỗi hoặc đề xuất tính năng mới đều được hoan nghênh qua **GitHub Issues** và **Pull Requests**.

> [!NOTE]
>
> - Xem trọn bộ 11 tài liệu kỹ thuật & kiến trúc tại **[Trung Tâm Tài Liệu (docs/README.md)](file:///d:/WinCare/docs/README.md)**.
> - Xem hướng dẫn bắt đầu nhanh cho lập trình viên tại **[Developer Onboarding (docs/10_DEVELOPER_ONBOARDING_GUIDE.md)](file:///d:/WinCare/docs/10_DEVELOPER_ONBOARDING_GUIDE.md)**.
> - Xem nhật ký thay đổi qua từng phiên bản trong **[Nhật ký Phát hành (RELEASE_NOTES.md)](file:///d:/WinCare/RELEASE_NOTES.md)**.

---

<div align="center">
  <sub>Được phát triển và thiết kế bởi <b>Nguyễn Trung Tiến</b></sub>
</div>

