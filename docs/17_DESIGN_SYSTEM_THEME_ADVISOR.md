# 05 — Desktop Design System & UI Specification (Theme Advisor Locked)

> **Phase 0 Artifact (Bước 0.5)** | **Locked Theme:** Option A — **WinCare Aura Glass** (`Dark Mode Elevation UI` + `Glassmorphism 2.0`)  
> **Companion Reference:** [07_UI_UX_DESIGN_SYSTEM.md](07_UI_UX_DESIGN_SYSTEM.md)

---

## 1. Bước 0.5 — Desktop Theme Advisor Analysis

### Desktop Context Profile
- **Data Density:** High on operational lists (`JunkPage`, `UninstallPage`, `UpdaterPage`, `NetworkPage` connections); telemetry-heavy on `DashboardPage`.
- **Session Duration:** Continuous/long-lived foreground + minimized System Tray (`<= 15 MB` RAM).
- **OS Material:** Windows 11 Mica Alt (`MicaController`) with Acrylic/Glass card elevation (`#161922`) and solid fallback when OS transparency is disabled.
- **Window Inactive Behavior:** Desaturates ambient glow and drops border/text contrast cleanly so multi-window desktop users immediately distinguish focused vs background windows.

### Two Evaluated Theme Options
- **Option A (LOCKED — Production 60fps & Highest Readability):** `Dark Mode Elevation UI` (Backbone) + `Glassmorphism 2.0` (Accent). Keeps data tables/virtualized lists on flat opaque surfaces (`#12151D` / `#FFFFFF`) to guarantee 60–120fps scrolling and WCAG AA contrast, while reserving translucent glass + specular rim (`SpecularGlassBorderBrush`) for hero telemetry cards, navigation rail, and command overlays.
- **Option B (Alternative — High-Impact Spatial):** `Bento Grid UI` (Backbone) + `Liquid Glass UI` (Accent). Higher GPU shader/blur cost across dense lists; rejected as primary default to protect <= 85 MB RAM and battery life on laptops.

---

## 2. Six Hard Technical Theme Specifications (Option A: WinCare Aura Glass)

### Spec 1: Style Pair & Surface Scope
- **Backbone + Accent:** `Dark Mode Elevation UI` + `Glassmorphism 2.0`.
- **Flat-Surface Rule:** Virtualized data lists (`> 50` items), logs, and form inputs MUST use solid elevation surfaces (NO blur/backdrop filters inside repeating `DataTemplate` rows).

### Spec 2: Complete Color Palette (HEX — Dark, Light, Window Inactive, High-Contrast)

| Token | Dark Mode (Default) | Light Mode | Window Inactive (Dark / Light) |
| :--- | :--- | :--- | :--- |
| **Canvas (Base)** | `#0D0F14` | `#F4F6FA` | `#0F1117` / `#F7F8FB` |
| **Surface Level 0 (Nav/Shell)** | `#11141B` | `#ECEFF5` | `#12141B` / `#F0F2F7` |
| **Surface Level 1 (Card / List)** | `#161922` | `#FFFFFF` | `#161922` / `#FAFAFC` |
| **Surface Level 2 (Elevated/Hover)** | `#1E2330` | `#F8FAFC` | `#1A1E29` / `#F4F6FA` |
| **Surface Level 3 (Modal/Flyout)** | `#242A3A` | `#FFFFFF` | `#202533` / `#FFFFFF` |
| **Border Hairline (`1px`)** | `#262C3D` | `#DCE2EE` | `#1D2230` / `#E5E9F2` |
| **Specular Top Rim** | `#45FFFFFF` -> `#0F1218` | `#80FFFFFF` -> `#DCE2EE` | `#18FFFFFF` -> `#0F1218` |
| **Text Primary** | `#F3F6FC` | `#111827` | `#A6B0C3` / `#4B5563` |
| **Text Secondary** | `#9BA6BD` | `#4B5563` | `#6E788E` / `#6B7280` |
| **Brand Accent (Primary)** | `#00C6FF` (CTA `#0072FF` -> `#00C6FF`) | `#0066CC` | `#4A8BA8` / `#5B8EC9` |
| **Ambient Mesh Glow** | `#00D2FF` & `#7B2CBF` (`Opacity=0.12`) | `#0072FF` & `#6D28D9` (`Opacity=0.06`) | `Opacity=0.04` |
| **Semantic Success / Warn / Error** | `#22C55E` / `#F59E0B` / `#EF4444` | `#15803D` / `#B45309` / `#DC2626` | Desaturated 70% |

*High-Contrast Mode:* Automatically respects Windows `AccessibilitySettings.HighContrast` by falling back to `SystemColorWindowTextColor` / `SystemColorWindowColor` / `SystemColorHighlightColor`.

### Spec 3: Vietnamese-Ready Typography & Numerals
- **Font Family:** `Segoe UI Variable` (Windows 11) with `Segoe UI` fallback (Windows 10) — full diacritic clarity across `100%–200%` DPI.
- **Scale:** Page Title `24px SemiBold`, Section Header `16px SemiBold`, Body `14px Regular`, Caption/Meta `12px Regular`, Hero Metric `28px–36px Bold`.
- **Tabular Numerals:** `Typography.NumeralAlignment="Tabular"` is **MANDATORY** on all CPU/RAM/Disk percentages, byte sizes, latency ms, and countdowns.

### Spec 4: Asymmetric Grid Layouts (Anti-Slop)
- **Dashboard:** `2fr : 1fr` asymmetric hero split (Health Ring Gauge + Live Resource Chart on left; Quick Smart Fix + Active Bottleneck summary on right), followed by `1.4fr : 1fr : 1fr` action strip — **never** 4 identical equal-width cards.
- **Operational Pages (`Cleaner`, `Network`, `Uninstall`, `Updates`):** Filter/Summary sidebar or top command bar (`Auto` height) + virtualized main workspace (`*` height) + contextual detail/action drawer.

### Spec 5: Material, Elevation, Solid Fallback & Motion
- **Backdrop:** `MicaBackdrop (Kind=BaseAlt)` on `MainWindow`; fallback to solid `#0D0F14` (Dark) / `#F4F6FA` (Light) when OS transparency is disabled (`UISettings.AdvancedEffectsEnabled == false`).
- **GPU Motion:** Card Hover Lift `Offset.Y = -3` (`150ms`, `CubicBezierEasingFunction`), Button Click Spring (`DampingRatio = 0.6f`, `Period = 100ms`), Page Entrance (`EntranceNavigationTransitionInfo`, `FromVerticalOffset = 24`).
- **Reduced Motion:** `ThemeManager.Instance.IsReducedMotion` (`!ReducedMotionHelper.AreAnimationsEnabled`) and `MotionPreferenceChanged` MUST be respected; when `true`, disable spring/hover/entrance animations (`0ms`).

### Spec 6: Trade-offs
- **RAM/GPU:** Static Ambient Mesh (`Opacity=0.12`) + `MicaAlt` keeps GPU composition < 2% and Foreground RAM <= 85 MB; pausing LiveCharts Skia canvases on `Unloaded` prevents background GPU drain.

---

## 3. Window, Multi-DPI, Icon & Desktop Ergonomics Contract

- **Window & Multi-DPI:** `PerMonitorV2` in `app.manifest`; `MinWidth="960"`, `MinHeight="640"`; Custom TitleBar (`ExtendsContentIntoTitleBar = true`) with explicit drag region avoiding min/max/close caption buttons. On startup, validate saved window bounds against `DisplayArea.GetFromPoint` so disconnected external monitors never strand the window off-screen.
- **Anti-Double-Scroll & Virtualization:** Pages MUST NOT nest vertical `ScrollViewer`s. Lists > 50 items MUST use virtualized `ListView` / `ItemsRepeater` (`StackLayout` / `UniformGridLayout`).
- **0 Emoji Policy:** **Zero** Unicode emojis in product UI. Use 100% vector `FontIcon` (`Segoe Fluent Icons`) / `PathIcon` inside themed `IconBadge` (`CornerRadius="10"`).
- **Feedback Rules:** Inline validation for inputs, `InfoBar` for non-blocking alerts, `ProgressBar` / Ring with **Cancel** button (`CancellationToken`), `ConfirmDialog` for destructive OS actions, and layout-matched **Loading Skeletons** (never a modal spinner blocking the entire window).
- **Global Keyboard Shortcuts:** `Ctrl+K` (Command Palette / Quick Search), `Ctrl+S` (Save Settings), `Ctrl+,` (Open Settings), `F5` (Refresh current module), `Esc` (Cancel active modal/filter).
- **Single-Instance & System Tray:** Mutex-enforced single instance; optional minimize-to-tray (`<= 15 MB` RAM) with quick-action context menu.
