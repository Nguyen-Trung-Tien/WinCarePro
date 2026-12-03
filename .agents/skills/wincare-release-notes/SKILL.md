---
name: wincare-release-notes
description: >-
  Author and maintain isolated per-version release notes under docs/releases/vX.Y.Z.md while keeping root RELEASE_NOTES.md as a clean index table. Never bundle full multi-version release notes into a single file. Use whenever releasing a new version, documenting release highlights, or running wincare-version-bumper.
---

# 📝 WinCare Pro — Per-Version Release Notes Authoring (`wincare-release-notes`)

WinCare Pro **MUST** isolate every release note in its own standalone file instead of appending full descriptions into a single monolithic file.

> [!IMPORTANT]
> **Strict Isolation Rule:** NEVER write or append multi-paragraph release notes for a new version directly inside root `RELEASE_NOTES.md`. Each release MUST live at `docs/releases/v<Major>.<Minor>.<Patch>.md`, and `RELEASE_NOTES.md` MUST contain only the lookup index table linking to each version file.

---

## 📁 Directory & Naming Standard

```text
WinCare/
├── RELEASE_NOTES.md                  # Lightweight Release Notes Index ONLY (newest version on top)
└── docs/
    └── releases/
        ├── v6.1.0.md                 # Full release notes for v6.1.0 (Vega)
        ├── v6.0.0.md                 # Full release notes for v6.0.0 (Polaris)
        └── v5.2.0.md                 # Full release notes for v5.2.0 (Polaris)
```

---

## 🧰 Skill Assets

- **Scaffold & Index Script:** [`scripts/new-release-note.ps1`](./scripts/new-release-note.ps1)
- **Standard Release Note Template:** [`resources/release-note-template.md`](./resources/release-note-template.md)

---

## 🚀 Workflow for Every New Release

### Step 1: Preview with `-DryRun`
```powershell
powershell -ExecutionPolicy Bypass -File .agents/skills/wincare-release-notes/scripts/new-release-note.ps1 -Version "6.2.0" -Codename "Altair" -Title "Feature & Security Update" -DryRun
```

### Step 2: Generate Isolated Release File & Index Entry
```powershell
powershell -ExecutionPolicy Bypass -File .agents/skills/wincare-release-notes/scripts/new-release-note.ps1 -Version "6.2.0" -Codename "Altair" -Title "Feature & Security Update"
```
This command:
1. Creates `docs/releases/v6.2.0.md` from `resources/release-note-template.md` using UTF-8 (no BOM).
2. Prepends a single row to the index table in root `RELEASE_NOTES.md` right beneath the table header (`| **v6.2.0** | ... | [Feature & Security Update](docs/releases/v6.2.0.md) |`).
3. Never overwrites an existing `docs/releases/vX.Y.Z.md` unless `-Force` is explicitly passed.

### Step 3: Populate Release Sections
Edit `docs/releases/vX.Y.Z.md` with accurate, verified details:
1. Metadata quote bar (`Phiên bản`, `Codename`, `Ngày phát hành`, `Chứng nhận` — e.g. `100% Tests PASS (465/465) · 0 Warnings / 0 Errors`).
2. Concise release overview paragraph.
3. `### 🌟 Điểm Nhấn Trong vX.Y.Z (\`Codename\`):` — architectural, UI/UX, motion, security, and feature highlights.
4. `### 🛡️ Kiểm Chứng & Độ Tin Cậy:` — exact build and xUnit verification summary observed before release.
5. Preserve the back-link `[← Quay lại Danh mục Phát hành](../../RELEASE_NOTES.md)`.

### Step 4: Verify Synchronization
`wincare-version-bumper` automatically triggers `new-release-note.ps1` during `bump-version.ps1`, and `verify-version-sync.ps1` checks that `docs/releases/v<SSOT>.md` exists and is indexed in `RELEASE_NOTES.md`:

```powershell
powershell -ExecutionPolicy Bypass -File .agents/skills/wincare-version-bumper/scripts/verify-version-sync.ps1
```
