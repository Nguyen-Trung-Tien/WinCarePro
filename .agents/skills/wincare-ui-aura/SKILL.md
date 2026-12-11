---
name: wincare-ui-aura
description: >-
  Guidelines for building WinUI 3 Fluent 2.0 Aura Glass interfaces, styling cards, binding Tabular numerals, hooking WeakReferenceMessenger, avoiding memory leaks via Unloaded events, and registering dual vi-VN/en-US translations. Use when editing or creating XAML views and ViewModels.
---

# 🎨 WinCare Pro — Aura Glass (Fluent 2.0) UI Design System

WinCare Pro features a premium Fluent 2.0 design system codenamed **Aura Glass** (inspired by Raycast, Linear, and CleanMyMac X), powered by WinUI 3 with Deep Obsidian canvas (`#0D0F14`), static Ambient Mesh Glow (`#00D2FF` & `#7B2CBF`), Precision Glass cards with Specular Top-Edge Rim borders (`SpecularGlassBorderBrush`), Custom Circular Ring Gauges, and GPU Composition physics.

## 📁 Skill Assets & Helpers
- **Core Styles Dictionary:** [`src/Presentation/Styles/AppStyles.xaml`](../../../src/Presentation/Styles/AppStyles.xaml)
- **Fluid Animation Helper:** [`src/Presentation/Styles/Animations/FluidAnimationHelper.cs`](../../../src/Presentation/Styles/Animations/FluidAnimationHelper.cs)
- **UI Linter Script:** [`scripts/verify-ui-conventions.ps1`](./scripts/verify-ui-conventions.ps1)
- **Reference Examples:**
  - Aura Page XAML: [`examples/SampleAuraPage.xaml`](./examples/SampleAuraPage.xaml)
  - Memory Safe Code-Behind: [`examples/SampleAuraPage.xaml.cs`](./examples/SampleAuraPage.xaml.cs)
- **Resource Dictionaries:**
  - Aura Glass Card Styles: [`resources/AuraGlassResourceDictionary.xaml`](./resources/AuraGlassResourceDictionary.xaml)

---

## 🏛️ 1. Aura Glass Design Invariants

1. **Canvas & Ambient Lighting:**
   - Base background: Deep Obsidian `#0D0F14` (`AppDeepObsidianBackground`).
   - Ambient Mesh Glow: Layer static radial gradient glow (`Opacity="0.12"`, Cyan `#00D2FF` to Indigo `#7B2CBF`) via `AppAmbientMeshGlowBrush`.
2. **Card Geometry & Balanced 4-Side Specular Borders:**
   - Card Background: High-density obsidian glass `#161922` (`GlassCardBackgroundBrush`).
   - Balanced Specular Rim: MUST declare `BorderBrush="{ThemeResource SpecularGlassBorderBrush}"` maintaining visible alpha on all 4 sides (`#3CFFFFFF` → `#1BFFFFFF` in Dark; `#24000000` in Light) — never fade to near-zero opacity at the bottom edge.
   - Radius: `CornerRadius="10"` or `"12"`.
3. **Data Visualization (Zero Generic ProgressBars):**
   - Telemetry (CPU, RAM, Disk, Health Score) MUST render via **Custom Circular Ring Gauges** (`Microsoft.UI.Xaml.Shapes.Path` with round end-caps and dynamic load aura glow).
4. **Themed Icon Badges:**
   - Feature blocks MUST declare rounded `IconBadge` (`CornerRadius="10"`), translucent themed gradient background, and sharp glyph.
5. **GPU Composition Physics & Translucent Button Hover Overlay:**
   - Cards: Attach `FluidAnimationHelper.ApplyCardHoverElevation(card, -3f)` (or `FluidAnimationHelper.EnableHoverLift="True"` in XAML). Resolve `ThemeDictionaries` hover brushes via `ThemeManager.ResolveThemeResource<Brush>(key, element.ActualTheme)` rather than `Application.Current.Resources.TryGetValue`.
   - Buttons: Attach `FluidAnimationHelper.ApplyButtonPressPhysics(button)` (SpringVector3, DampingRatio 0.6f, Period 100ms). Interactive buttons (`PrimaryGradientButtonStyle`, `SecondaryGlassButtonStyle`, `InteractiveCardButtonStyle`) MUST include a translucent state overlay (`ButtonTranslucentHoverOverlayBrush`) on `PointerOver` and `Pressed` so selection/hover is immediately legible.
   - Primary CTA: Use `PrimaryGradientButtonStyle` (`#0072FF` -> `#00C6FF`) with shimmer sweep overlay.
6. **Typography for Metrics:** All numeric telemetry displays (CPU, RAM, Disk, Temperature, FPS) MUST apply:
   ```xml
   Typography.NumeralAlignment="Tabular"
   ```
   This prevents horizontal UI jittering during real-time value updates.
7. **No Hardcoded Display Strings:** ALL visible text must bind through `TranslationConverter`:
   ```xml
   <TextBlock Text="{Binding Source='Nav_Optimization', Converter={StaticResource TranslationConverter}}"/>
   ```
8. **Lifecycle & Memory Discipline:**
   - Detach all event handlers (`Loaded`, `Unloaded`, `PointerMoved`, etc.) in the `Unloaded` event.
   - Pause or stop canvas/composition animations when navigating away from the page.
9. **Window Shell, Inactive & Reduced Motion:**
   - Enforce DPI-aware `MinWidth=960, MinHeight=640` via `WM_GETMINMAXINFO` and clamp restored window bounds against `DisplayArea`.
   - Support `Dark / Light / System` themes, solid fallback when `UISettings.AdvancedEffectsEnabled == false`, and `Window Inactive` tokens when `WindowActivationState.Deactivated`.
   - Always check `ReducedMotionHelper.AreAnimationsEnabled` (both OS `UISettings.AnimationsEnabled` and app setting) and collapse transitions to `0ms` when disabled.
10. **0-Emoji & ErrorStateCard Contract:**
   - Never use Unicode emojis in product UI; use `FontIcon` (`Segoe Fluent Icons`) or `PathIcon` inside `IconBadge`.
   - Surface operational errors via `ErrorStateCard` with localized `ErrorCode`, copyable `CorrelationId`, and `Retry` action.

---

## 📐 2. Precision Glass Card Pattern

```xml
<Border Background="{StaticResource GlassCardBackgroundBrush}"
        BorderBrush="{StaticResource SpecularGlassBorderBrush}"
        BorderThickness="1"
        CornerRadius="12"
        Padding="16">
    <!-- Card Content with Themed Icon Badge & Tabular Numerals -->
</Border>
```

---

## 🧩 3. Phase 3 Standardized Shared Controls & Adaptive Shell

1. **5-State UI (`StateViewContainer`):**
   - Wrap page/section content in `controls:StateViewContainer` (`UiViewState`: `Loading`, `Empty`, `FilteredEmpty`, `Error`, `Populated`).
   - `FilteredEmpty` provides a 1-click `ResetFilterCommand`; `Error` displays localized `ErrorCode`, copyable `CorrelationId`, and `RetryCommand`.
2. **Cancelable Background Progress (`ActionProgressBanner`):**
   - Bind `CancellationSource="{x:Bind ViewModel.ActiveCts, Mode=OneWay}"` (or `CancelCommand`) so clicking **Cancel** immediately cancels the active `CancellationTokenSource` and displays `"Cancelling..."`.
3. **Destructive Action Confirmation (`ConfirmDangerDialog`):**
   - Use `await ConfirmDangerDialog.ShowAsync(XamlRoot, DangerActionCategory.*, ...)` for file deletion, registry modification, app uninstallation, and service control — always displaying the auto-backup status banner when a restore point/backup is created.
4. **Window Inactive & OS Solid Fallback:**
   - `ThemeManager.Instance.SetWindowActive(isActive)` notifies views/VMs (`DashboardViewModel.Monitoring`) to pause `LiveChartsCore` and sensor polling when inactive.
   - `ThemeManager.Instance.ApplySolidSurfaceFallback()` switches `GlassCardBackgroundBrush` to opaque `SolidFallbackCardBrush` (`#FF161922` / `#FFFFFFFF`) when `UISettings.AdvancedEffectsEnabled == false`.
5. **Anti-Scroll & Virtualization:**
   - Never nest a `ListView`/`ItemsRepeater` inside an outer vertical `ScrollViewer`; enforce `HorizontalScrollBarVisibility="Disabled"` and `ItemsStackPanel` for lists `> 50` items.

---

## 🛡️ 4. Phase 4 Vertical Slice Contract (Mandatory for Every Module)

1. **5 UI States (`StateViewContainer`):** Bind `UiViewState` (`Loading`, `Empty`, `FilteredEmpty` + `ResetFilterCommand`, `Error` + `CorrelationId` + `RetryCommand`, `Populated`).
2. **Cancelable `IsBusy`:** Lock long-running commands with `IsBusy`, reset deterministically in `finally`, and wire **Cancel** (`Esc`) to `CancellationTokenSource.Cancel()`.
3. **Virtualization & Single Scroll:** Use virtualized `ListView` for large lists; never apply heavy blur inside row templates; never nest vertical `ScrollViewer`s.
4. **Destructive Guard & Native UX:** Gate system/destructive actions with `ConfirmDangerDialog.ShowAsync(...)` + `AuditLogService.LogAction(...)`; implement `IDirtyStateGuard` on settings/edit forms; provide right-click `ContextFlyout` and `F5` / `Esc` / `Delete` shortcuts.
5. **Lifecycle Cleanup:** In both `OnNavigatedFrom` and `Unloaded`, detach handlers (`-=`), cancel/dispose `CancellationTokenSource`, and pause Composition / `LiveChartsCore` animations.
6. **100% i18n & 0 Emoji:** Zero hardcoded display strings; register both `vi-VN` and `en-US` in `TranslationManager.Translations.*.cs`.

---

## 🧩 5. 6+1 Workspace Tab, Button, Card Depth & Overlay Hygiene

1. **Compact Segmented Pill Tab Bars:**
   - NEVER stretch tab-switcher buttons across `Width="*"` full-width grids.
   - Wrap tab buttons in `<Border HorizontalAlignment="Left" CornerRadius="9" Padding="4">` with `<StackPanel Orientation="Horizontal" Spacing="4">` and compact buttons (`Height="32"`, `Padding="14,0"`, `CornerRadius="7"`).
2. **3-Tier Button & Spacing Standardization:**
   - Standardize Primary, Secondary Glass, and Danger action buttons to `MinHeight="34"` (`Height="34"` in toolbars), `CornerRadius="8"`, `Padding="14,0"` (or `14,7`), `FontSize="12"`, `FontFamily="Segoe UI Variable Display"`.
   - Use `Padding="20,12,20,16"` and `RowSpacing="8"` on top-level workspace pages, with `AuraPageHeader` bottom margin `Margin="0,0,0,4"`.
3. **Nested Sub-Pages Inside Tabbed Workspaces:**
   - Hosted child `<Frame>` pages MUST use `Background="Transparent"` (no opaque `AppDeepObsidianBackground` or duplicate `AmbientMeshGlowGrid`), `Padding="0,2,0,0"`, and a compact single-row action bar. Keep `<controls:AuraPageHeader Visibility="Collapsed" />` if required by regression tests.
   - NEVER call `Dispose()` on cached `<Frame>` tab pages during tab switching; only cancel active work and dispose in `Unloaded`.
4. **Overlay Hit-Testing & Opacity Safety:**
   - Idle/empty overlay containers (e.g., `ToastScrollViewer` at high `Canvas.ZIndex`) MUST set `IsHitTestVisible="False"`.
   - Modal/loading overlays (`LoadingOverlayGrid`, `StepOverlayGrid`) MUST toggle `IsHitTestVisible` with visibility and deterministically reset `Opacity = 0; Visibility = Visibility.Collapsed;` in `Unloaded`.
   - Entrance animations (`FluidAnimationHelper.ApplyStaggeredEntrance`) MUST restore `visual.Opacity = 1f` when Reduced Motion is active.
5. **Subtle Hover Tint (No Hover Jump):**
   - Do NOT animate `Translation.Y` upward or `Scale > 1.0` on `PointerEntered` / `PointerOver` for buttons, icon chips, or cards.
   - Use subtle `Opacity` dim/tint (`0.82`–`0.88`) and border/background brush transitions (`150ms`) on hover, reserving `Scale` (`0.985f`) strictly for active `PointerPressed` feedback.
6. **Bounded Log/Terminal Containers & Subtle Card Depth:**
   - Terminal/console log viewports MUST declare a fixed `Height` (e.g., `Height="360"`) with internal `ScrollViewer` so logs never stretch parent pages.
   - Apply subtle card depth using `ThemeShadow` (`AuraCardShadow`) + `animations:FluidAnimationHelper.CardElevationDepth="12"` (`"16"` for elevated cards) — never set `UIElement.Translation` directly inside a XAML `<Style>` `<Setter>` (`WMC0095`).

7. **GPU Page/Tab Transitions, Virtualization & Progress Throttling:**
   - Do NOT set `FromVerticalOffset` on `<EntranceNavigationTransitionInfo />` in XAML (`WMC0011`); use `FluidAnimationHelper.AnimatePageEntrance` / `AnimateTabSwitch` instead.
   - Always bound `ListView`s nested inside outer `ScrollViewer`s with an explicit `MaxHeight` and `ScrollViewer.VerticalScrollMode="Enabled"` so UI virtualization stays active.
   - Wrap high-frequency `ProgressChanged` callbacks in `ProgressThrottle` (`120ms`) before calling `DispatcherQueue.TryEnqueue`.
8. **Toolbar & Export Action Restraint (No Redundant Export CSV Buttons):**
   - Do NOT add "Export CSV" buttons to utility, cleaner, or list toolbars (`JunkPage`, `UninstallPage`, etc.) unless explicitly requested by the user.
   - Reserve data/log export actions strictly for dedicated audit/log or backup/diagnostics views where exporting is a core workflow (e.g., `NotificationPage` audit logs, `SettingsPage` JSON backup/diagnostics).
