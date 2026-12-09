# 📚 WinCare Pro Suite — Documentation Hub

> **Current Baseline:** v6.2.0 (Codename: Altair) • **Phase 0 Target:** v7.0.0 Brownfield Upgrade  
> **Target Platform:** Windows 10 (Build 19041+) & Windows 11 (x64)  
> **Core Stack:** .NET 10.0 • Windows App SDK (WinUI 3) • SQLite WAL • Modular MVVM  
> **Documentation Standard:** Production-Ready Technical English & Authoritative References

---

## 🗺️ Documentation Architecture Map

This documentation directory is partitioned into **11 specialized technical chapters** and comprehensive reference guides, covering low-level architecture, diagnostic heuristics, security hardening, installer packaging, and operational procedures:

```mermaid
graph TD
    classDef hub fill:#1e1b4b,stroke:#8b5cf6,stroke-width:2px,color:#fff;
    classDef arch fill:#0f172a,stroke:#06b6d4,stroke-width:2px,color:#fff;
    classDef engine fill:#14532d,stroke:#22c55e,stroke-width:2px,color:#fff;
    classDef sec fill:#451a03,stroke:#f59e0b,stroke-width:2px,color:#fff;
    classDef dev fill:#701a75,stroke:#ec4899,stroke-width:2px,color:#fff;
    classDef user fill:#1e3a8a,stroke:#3b82f6,stroke-width:2px,color:#fff;

    Hub["📚 Docs Hub Index (README.md)"]:::hub

    subgraph Core_Architecture ["🏗️ Architecture & Core Modules"]
        Doc01["01. System Architecture (System Architecture)"]:::arch
        Doc02["02. 16 Core Modules (Core Modules Detailed)"]:::arch
        Doc07["07. Aura Glass UI/UX (Design System)"]:::arch
    end

    subgraph Business_And_Data ["⚙️ Business Logic & Storage"]
        Doc03["03. Business Engines (Engines & Logic)"]:::engine
        Doc04["04. Database & Storage (Database & Storage)"]:::engine
        Doc06["06. Services & Infrastructure (Services & Infra)"]:::engine
    end

    subgraph Security_And_Quality ["🔒 Safety & Quality Assurance"]
        Doc05["05. Security Architecture (Security & Safety)"]:::sec
        Doc08["08. Automated Testing (QA & Testing)"]:::sec
    end

    subgraph Delivery_And_Guide ["🚀 Deployment & Operations"]
        Doc09["09. Build & Packaging (Build & CI/CD)"]:::dev
        Doc10["10. Developer Onboarding (Developer Guide)"]:::dev
        Doc11["11. End-User Manual (User Manual)"]:::user
    end

    Hub --> Core_Architecture
    Hub --> Business_And_Data
    Hub --> Security_And_Quality
    Hub --> Delivery_And_Guide
```

---

## 📑 Technical Documentation Chapters

|   #    | Document                                                                             | Scope & Focus                                                                                                                         | Target Audience              |
| :----: | :----------------------------------------------------------------------------------- | :------------------------------------------------------------------------------------------------------------------------------------ | :--------------------------- |
| **00** | [**00. AI Symbol Index & Architecture Map**](00_AI_SYMBOL_INDEX.md)                  | O(1) canonical symbol map, core classes, Safe Guards, Engines, ViewModels, and Tests.                                                 | _AI Agents, Developers_      |
| **01** | [**01. System Architecture**](01_SYSTEM_ARCHITECTURE.md)                             | 4-tier modular architecture, core principles, Dependency Injection, and data flow.                                                    | _Architects, Developers_     |
| **02** | [**02. Core Modules Detailed**](02_CORE_MODULES_DETAILED.md)                         | Technical specifications for 16 feature modules: Dashboard, AI Assistant, Junk Cleaner, Uninstaller, Security, Turbo Game, Widget,... | _Developers, Product Owners_ |
| **03** | [**03. Business Engines & Logic**](03_ENGINES_AND_BUSINESS_LOGIC.md)                 | Heuristic AI diagnostics, RAM booster, health scoring formulas, SFC/DISM wrappers.                                                    | _Engine Developers_          |
| **04** | [**04. Database & Storage**](04_DATABASE_AND_STORAGE.md)                             | SQLite 3 WAL Mode, PRAGMA tuning, 6-table schema, version migrations, and data security.                                              | _Data & Backend Devs_        |
| **05** | [**05. Security & Safety Architecture**](05_SECURITY_AND_SAFETY_ARCHITECTURE.md)     | SafePathGuard, SafeRegistryGuard, Service Safety Whitelist, ProcessRunner ArgumentList, CancellationToken Lifecycle.                  | _Security Engineers_         |
| **06** | [**06. Background Services & Infrastructure**](06_SERVICES_AND_INFRASTRUCTURE.md)    | Background Workers, Theme Studio, bilingual i18n translation engine, UndoManager rollback.                                            | _Core Developers_            |
| **07** | [**07. UI/UX Design System**](07_UI_UX_DESIGN_SYSTEM.md)                             | Fluent Design 2.0, Mica Backdrop, Acrylic, Shimmer Skeleton Loader, Composition 120 FPS Motion.                                       | _UI/UX Designers & Devs_     |
| **08** | [**08. Automated Testing & Quality Assurance**](08_TESTING_AND_QUALITY_ASSURANCE.md) | 465-test xUnit suite (Production Hardening), multithreading, stress tests, mocking, and Zero-Bug policy.                              | _QA & Testers_               |
| **09** | [**09. Build, Deployment & CI/CD**](09_BUILD_DEPLOYMENT_AND_PACKAGING.md)            | Self-Contained x64 compilation, Inno Setup 6 packaging, Auto-Update configuration, and GitHub Actions CI.                             | _DevOps, Release Managers_   |
| **10** | [**10. Developer Onboarding Guide**](10_DEVELOPER_ONBOARDING_GUIDE.md)               | Visual Studio 2022 setup, C# 13 coding standards, step-by-step new module implementation guide.                                       | _New Developers_             |
| **11** | [**11. End-User Manual**](11_USER_MANUAL_VI.md)                                      | End-user operations handbook: PC cleanup, gaming acceleration, system restoration, FAQ.                                               | _End Users, Support Team_    |
| **P0-00** | [**00. Project Brief & Critique (v7.0.0)**](00-project-brief.md)                  | Phase 0 topology (`LOCAL_EMBEDDED`), `.NET 10 LTS` stack, KPIs, SSOT audit, and Architectural Critique & Trade-offs.                  | _Architects, Leads_          |
| **P0-01** | [**01. PRD & Functional Specs (v7.0.0)**](01-prd-functional-specs.md)             | 8 active pages + Desktop HUD + 16 mapped capabilities, `OperationState` machine, acceptance criteria, and edge cases.                 | _Product, Developers_        |
| **P0-02** | [**02. Security, Privilege & Supply Chain**](02-security-privilege-rbac.md)       | `ON_DEMAND_ELEVATION`, DPAPI (`CryptoHelper`), OS guards, append-only `audit_logs`, CPM & `NuGetAudit` policy.                        | _Security Engineers_         |
| **P0-03** | [**03. Database Schema & SQLite WAL**](03-database-storage-schema.md)             | Complete Mermaid ERD (`audit_logs`, `scan_history`, `registry_backups`, `scheduled_tasks`, `app_settings`), WAL PRAGMAs, `.db.bak` migration safety. | _Data & Core Devs_           |
| **P0-04** | [**04. Service Contracts & Error Codes**](04-ipc-api-contract-errors.md)          | `OperationResult<T>` contract, standardized `ERROR_CODES` -> `TranslationManager` 1:1 mapping, `WeakReferenceMessenger`.              | _Engine & VM Developers_     |
| **P0-05** | [**05. Design System: Aura Glass 2.1**](05-design-system-ui-spec.md)              | Bước 0.5 locked hybrid (Option A 60/120fps + Option B Adaptive), Dark/Light/Inactive/High-Contrast HEX, Multi-DPI, 0 Emoji, shortcuts. | _UI/UX Designers & Devs_     |
| **P0-06** | [**06. Page-by-Page Blueprint**](06-page-by-page-blueprint.md)                   | Compact/Medium/Expanded layouts, 5 UI States, Dirty State Guard, Cancelable Progress across all 8 pages + HUD + Dialogs.              | _Frontend & QA Engineers_    |
| **P0-07** | [**07. Implementation Roadmap (Phase 1–5)**](07-roadmap-implementation.md)        | Phase 1–5 execution plan with measurable Definition of Done (DoD) and [v7.0.0 ADRs](adr/).                                            | _Tech Leads, All Devs_       |

---

## 🔍 Supplementary Technical References

- [**DEVELOPER_GUIDE.md**](DEVELOPER_GUIDE.md): Executive technical guide and architecture quick reference.
- [**SYSTEM_OVERVIEW.md**](SYSTEM_OVERVIEW.md): Comprehensive system overview and technical executive summary.

---

## ⚡ Role-Based Reading Pathways

### 👨‍💻 New Developer Pathway

1. Review [**10. Developer Onboarding Guide**](10_DEVELOPER_ONBOARDING_GUIDE.md) for environment configuration and coding invariants.
2. Review [**01. System Architecture**](01_SYSTEM_ARCHITECTURE.md) to understand MVVM boundaries and DI setup.
3. Review [**02. Core Modules Detailed**](02_CORE_MODULES_DETAILED.md) and [**03. Business Engines & Logic**](03_ENGINES_AND_BUSINESS_LOGIC.md) before writing module logic.

### 🛡️ Security & Systems Engineer Pathway

1. Review [**05. Security & Safety Architecture**](05_SECURITY_AND_SAFETY_ARCHITECTURE.md).
2. Review [**04. Database & Storage**](04_DATABASE_AND_STORAGE.md).
3. Review [**08. Automated Testing & Quality Assurance**](08_TESTING_AND_QUALITY_ASSURANCE.md).

### 🎨 Frontend & UI/UX Pathway

1. Review [**07. UI/UX Design System**](07_UI_UX_DESIGN_SYSTEM.md).
2. Review [**02. Core Modules Detailed**](02_CORE_MODULES_DETAILED.md).
3. Review [**06. Background Services & Infrastructure**](06_SERVICES_AND_INFRASTRUCTURE.md) (Theme Studio & Animation).

---

<div align="center">
  <sub>Maintained by the <b>WinCare Pro Suite</b> Engineering Team</sub>
</div>
