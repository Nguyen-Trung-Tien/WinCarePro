---
name: i18n-sync
description: Maintain 100% vi-VN and en-US translation parity in TranslationManager.Translations.cs with zero hardcoded UI strings.
---

# i18n Sync (Phase 0 Companion Skill)

This skill delegates to WinCare Pro's canonical localization playbook:
- [wincare-i18n-sync](../wincare-i18n-sync/SKILL.md) — `TranslationManager.Translations.cs` (`vi-VN` & `en-US`), `TranslationConverter`, `verify-i18n-parity.ps1`

## Quick Checklist
1. Never hardcode Vietnamese or English display strings in XAML or ViewModels.
2. Register every new key in BOTH `vi-VN` and `en-US` dictionaries in `TranslationManager.Translations.cs`.
3. Map Engine `ErrorCode` values 1:1 to i18n keys (`docs/16_SERVICE_CONTRACTS_AND_ERROR_CODES.md`).
4. Run `.\.agents\skills\wincare-i18n-sync\scripts\verify-i18n-parity.ps1` before handoff.
