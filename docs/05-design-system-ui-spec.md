# 05 — Design System & UI Specification: Aura Glass 2.1 (`WinCare Pro v7.0.0`)

> **Phase:** Phase 0 — Bước 0.5 (Theme Audit & Hardening)  
> **Locked Theme:** **Option A (Production 60/120fps) + Option B Adaptive Fallbacks** (`WinCare Aura Glass 2.1`)  
> **Companion:** [07_UI_UX_DESIGN_SYSTEM.md](07_UI_UX_DESIGN_SYSTEM.md) • [src/Presentation/Styles/Fluent2DesignTokens.xaml](../src/Presentation/Styles/Fluent2DesignTokens.xaml)

---

## 1. Bước 0.5 — Audit of Existing Aura Glass System

### Risk Analysis (Long-Lived Windows, HUD Widget & Window Inactive)
1. **GPU & Battery Drain:** Running `LiveChartsCore` Skia repaints at 60–120 FPS + Acrylic/Composition blur layers over large virtualized lists (`JunkPage`, `UninstallPage`, `NetworkPage`) spikes GPU composition memory and laptop battery drain.
2. **Readability & WCAG 2.1 AA Contrast:** Translucent glass over busy wallpapers or scrolling text drops contrast below `4.5:1` for Vietnamese diacritics (`ă, â, đ, ê, ô, ơ, ư`) and secondary labels.
3. **Window Inactive Ambiguity:** Without explicit inactive token desaturation, multi-window desktop users cannot distinguish focused vs background WinCare windows.
4. **OS Accessibility Overrides:** Ignoring Windows `Transparency effects = Off` or `Animation effects (Reduce Motion) = Off` causes visual glitches or accessibility violations.

### Evaluated Options & Locked Decision
- **Phương án A (Production 60/120fps):** Keep Aura Glass (`Obsidian #0D0F14` + `Precision Glass #161922` + Specular Rim) on Shell, Header, and KPI/Hero Cards; enforce flat `Surface Elevation` (opaque) on all large data lists (`Junk Scan`, `App Uninstaller`, `Registry`, `Startup/Services`, `Duplicate Files`) to sustain 60–120 FPS and WCAG 2.1 AA.
- **Phương án B (High-Contrast Adaptive):** Full Dark/Light/High-Contrast parity with automatic solid-color fallback when OS disables Transparency Effects, and automatic animation bypass when OS enables Reduce Motion.
- **LOCKED DECISION:** **Option A (Production 60/120fps) as primary backbone + Option B Adaptive mechanisms** — preserves WinCare Pro's signature Aura Glass identity while guaranteeing production A11y, `<= 85 MB` foreground RAM, and `<= 0.3%` idle CPU.

---

## 2. Six Hard Technical Specifications (Aura Glass 2.1)

### Spec 1: Style Pair & Strict No-Glass Zones
- **Backbone + Accent:** `Dark Mode Elevation UI` + `Glassmorphism 2.0`.
- **Glass-Allowed Zones:** `MainWindow` TitleBar + Navigation Rail (Mica Alt), `DashboardPage` Hero/KPI Cards, `CommandPaletteOverlay`, `Desktop HUD Widget`, `ToastNotification`.
- **No-Glass Zones (Mandatory Flat Surface Elevation):** All repeating `DataTemplate` rows in `ListView` / `ItemsRepeater` (`> 50` items), log viewers, `JunkPage` tree/list, `UninstallPage` app table, `UpdaterPage` package list, `NetworkPage` connections table, and `RepairPage` registry/service lists.

### Spec 2: Complete Color Palette (Dark / Light / Window Inactive / High Contrast)

| Token | Dark Mode (Default) | Light Mode | Window Inactive (Dark / Light) |
| :--- | :--- | :--- | :--- |
| **Canvas (Base)** | `#0D0F14` | `#F4F6FA` | `#0F1117` / `#F7F8FB` |
| **Surface Level 0 (Shell/Nav)** | `#11141B` | `#ECEFF5` | `#12141B` / `#F0F2F7` |
| **Surface Level 1 (Glass/Card)** | `#161922` | `#FFFFFF` | `#161922` / `#FAFAFC` |
| **Surface Level 2 (Hover/List Alt)** | `#1E2330` | `#F8FAFC` | `#1A1E29` / `#F4F6FA` |
| **Surface Level 3 (Modal/Flyout)** | `#242A3A` | `#FFFFFF` | `#202533` / `#FFFFFF` |
| **Border Hairline (`1px`)** | `#262C3D` | `#DCE2EE` | `#1D2230` / `#E5E9F2` |
| **Specular Top-Edge Rim** | `#45FFFFFF` -> `#0F1218` | `#80FFFFFF` -> `#DCE2EE` | `#18FFFFFF` -> `#0F1218` |
| **Text Primary** | `#F3F6FC` | `#111827` | `#A6B0C3` / `#4B5563` |
| **Text Secondary** | `#9BA6BD` | `#4B5563` | `#6E788E` / `#6B7280` |
| **Brand Accent / Primary CTA** | `#00C6FF` (`#0072FF` -> `#00C6FF`) | `#0066CC` | `#4A8BA8` / `#5B8EC9` |
| **Ambient Mesh Glow** | `#00D2FF` & `#7B2CBF` (`Opacity=0.12`) | `#0072FF` & `#6D28D9` (`Opacity=0.06`) | `Opacity=0.03` |
| **Semantic Success / Warn / Error** | `#22C55E` / `#F59E0B` / `#EF4444` | `#15803D` / `#B45309` / `#DC2626` | Desaturated 70% |

- **High-Contrast Mode:** Automatically detects `AccessibilitySettings.HighContrast` and binds to Windows system resources (`SystemColorWindowColor`, `SystemColorWindowTextColor`, `SystemColorHighlightColor`), disabling translucent overlays and ambient glow.

### Spec 3: Vietnamese-Ready Typography & Tabular Numerals
- **Font Family:** `Segoe UI Variable` (Windows 11) with `Segoe UI` fallback (Windows 10) — crisp Vietnamese diacritics across `100%–200%` DPI.
- **Scale:** Hero Metric `28px–36px Bold`, Page Title `24px SemiBold`, Section Header `16px SemiBold`, Body `14px Regular`, Caption `12px Regular`.
- **Tabular Numerals:** `Typography.NumeralAlignment="Tabular"` is **MANDATORY** on all CPU/RAM/Disk percentages, byte counters, ping latencies, and HUD chips.

### Spec 4: Asymmetric Grids, Window Bounds & Multi-Monitor Safety
- **Dashboard Asymmetric Grid:** 12-column responsive layout (8-col Hero Health Score + Live Telemetry Charts / 4-col AI Diagnostics & Quick Boost; collapses to 1-col at Compact width).
- **Operational Modules Grid:** Sticky `AuraPageHeader` + Action Toolbar + single-scroll Virtualized `ListView`/`ItemsRepeater` (`> 50` rows) or `AuraDataTable`.
- **Window Constraints:** `MinWidth = 960px`, `MinHeight = 640px` (Compact `< 1024px`, Medium `1024–1365px`, Expanded `>= 1366px`).
- **Multi-Monitor Coordinate Restore:** On startup, validate saved `(X, Y, Width, Height)` against `DisplayArea.FindAll()` work areas; if the previous monitor is disconnected, clamp/center onto the primary `DisplayArea`.
- **Zero Scroll Bugs:** **0 double vertical scrollbars** (outer `ScrollViewer` forbidden around virtualized lists) and **0 horizontal overflow**.

### Spec 5: Material Formula, GPU Motion & OS Fallbacks
- **Shell Material:** `MicaAlt` (`MicaController`) with `Acrylic` (`LuminosityOpacity=0.85`, `TintOpacity=0.60`) for `CommandPaletteOverlay` and `Desktop HUD Widget`.
- **GPU Composition Motion:** Hover Lift `Offset.Y = -3` in `150ms` (`CubicBezierEasingFunction`), Spring Click (`DampingRatio = 0.6f`, `Period = 100ms`), Page Entrance (`EntranceNavigationTransitionInfo` with `FromVerticalOffset = 24`).
- **OS Fallbacks:**
  - When `UISettings.AdvancedEffectsEnabled == false` (Transparency Off): switch Glass/Acrylic cards to solid `Surface Level 1` (`#161922` / `#FFFFFF`).
  - When `UISettings.AnimationsEnabled == false` (Reduce Motion): bypass Spring/Hover/Shimmer animations and switch to instant state transitions.
  - When minimized to Tray or Window Inactive: pause `LiveChartsCore` & Composition loops.

### Spec 6: RAM/GPU Trade-offs & UI Hygiene Rules
- **Trade-off:** Disabling blur on repeating list rows trades minor visual flair in dense tables for **0 dropped frames** during 1,000+ item junk/app scrolls and **~30% lower GPU memory**.
- **0 Emoji in UI:** Emojis are strictly forbidden in XAML, ViewModels, and `TranslationManager` strings. Use `FontIcon` (`Segoe Fluent Icons` / `Segoe MDL2 Assets`) or vector `Path` inside themed `IconBadge` (`CornerRadius="10"`).
- **Mandatory 5 UI States:** `Loading` (`SkeletonCardControl`), `Empty` (`EmptyStateCard`), `Error` (`ErrorStateCard` + retry), `Content` (virtualized), `Busy/Cancelling` (`ExecutionProgressBanner` + Cancel).
- **Global Keyboard Shortcuts:** `Ctrl+K` (Command Palette), `Ctrl+,` (Settings), `F5` (Refresh/Rescan active module), `Esc` (Close overlay / Cancel active scan).
- **Custom TitleBar & HUD Chip:** Drag-region aware `AppWindowTitleBar`, inline live CPU/RAM HUD chip (`Tabular`), and `Window Inactive` titlebar dimming.
