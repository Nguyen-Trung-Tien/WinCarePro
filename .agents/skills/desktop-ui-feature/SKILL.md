---
name: desktop-ui-feature
description: Build WinUI 3 Aura Glass views and ViewModels with 5 UI states, RunOnUI(), virtualization, and zero memory leaks.
---

# Desktop UI Feature (Phase 0 Companion Skill)

This skill delegates to WinCare Pro's canonical playbooks and Phase 0 UI spec:
- [wincare-ui-aura](../wincare-ui-aura/SKILL.md) — Aura Glass Fluent 2.0, `SpecularGlassBorderBrush`, `IconBadge`, `tabular-nums`, `Unloaded` cleanup
- [wincare-concurrency-guard](../wincare-concurrency-guard/SKILL.md) — `RunOnUI()`, `[RelayCommand(IncludeCancelCommand = true)]`, `finally { IsBusy = false; }`
- [17_DESIGN_SYSTEM_THEME_ADVISOR.md](../../../docs/17_DESIGN_SYSTEM_THEME_ADVISOR.md) & [18_PAGE_BY_PAGE_BLUEPRINT.md](../../../docs/18_PAGE_BY_PAGE_BLUEPRINT.md)

## Quick Checklist
1. Implement all 5 UI states: Loading Skeleton, Empty, Filtered Empty (+ Reset), Error (+ `CorrelationId` + Retry), Populated + Progress (+ Cancel).
2. Zero Emoji in product UI; use vector `FontIcon` / `PathIcon`.
3. Virtualize any list > 50 items; avoid nested vertical `ScrollViewer`s.
4. Detach event handlers and pause Skia/canvas animations in `Unloaded`.
