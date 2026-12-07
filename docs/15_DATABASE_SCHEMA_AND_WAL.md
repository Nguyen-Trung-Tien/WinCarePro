# 03 — Database & Local Storage Schema

> **Phase 0 Artifact** | **Engine:** SQLite 3 (WAL Mode) | **Owner:** [DbManager.cs](../src/Infrastructure/Database/DbManager.cs)

---

## 1. Entity-Relationship Diagram (Current v6.1.0 + Planned Hardening)

```mermaid
erDiagram
    Users {
        INTEGER Id PK
        TEXT Username
        TEXT Settings
        DATETIME CreatedAt
    }
    Logs {
        INTEGER Id PK
        TEXT Action
        TEXT Module
        TEXT Status
        DATETIME CreatedAt
    }
    Reports {
        INTEGER Id PK
        TEXT ReportName
        TEXT FilePath
        DATETIME CreatedAt
    }
    UpdatedApps {
        TEXT AppId PK
        TEXT Version
        DATETIME UpdatedAt
    }
    Notifications {
        INTEGER Id PK
        TEXT Title
        TEXT Message
        TEXT Level
        INTEGER IsRead
        DATETIME CreatedAt
    }
    StateSnapshots {
        INTEGER Id PK
        TEXT Category
        TEXT KeyName
        TEXT OriginalValue
        TEXT NewValue
        DATETIME CreatedAt
    }
    ResourceSnapshots {
        INTEGER Id PK
        REAL CpuPercent
        REAL RamPercent
        REAL DiskPercent
        REAL GpuPercent
        TEXT BottleneckReason
        DATETIME CreatedAt
    }
```

---

## 2. Table & Index Specifications

| Table | Primary Key | Key Columns & Constraints | Indexes |
| :--- | :--- | :--- | :--- |
| `Users` | `Id` (AI) | `Username TEXT NOT NULL`, `Settings TEXT` (non-secret JSON), `CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP` | PK |
| `Logs` | `Id` (AI) | `Action TEXT NOT NULL`, `Module TEXT NOT NULL`, `Status TEXT NOT NULL`, `CreatedAt` | `idx_logs_module_createdat (Module, CreatedAt DESC)`, `idx_logs_createdat (CreatedAt DESC)` |
| `Reports` | `Id` (AI) | `ReportName TEXT NOT NULL`, `FilePath TEXT NOT NULL`, `CreatedAt` | PK |
| `UpdatedApps` | `AppId` (TEXT) | `Version TEXT NOT NULL`, `UpdatedAt` | PK |
| `Notifications` | `Id` (AI) | `Title TEXT NOT NULL`, `Message TEXT NOT NULL`, `Level TEXT NOT NULL`, `IsRead INTEGER DEFAULT 0`, `CreatedAt` | `idx_notifications_isread_createdat (IsRead, CreatedAt DESC)` |
| `StateSnapshots` | `Id` (AI) | `Category TEXT NOT NULL`, `KeyName TEXT NOT NULL`, `OriginalValue TEXT`, `NewValue TEXT`, `CreatedAt` | `idx_snapshots_cat_key (Category, KeyName, CreatedAt DESC)` |
| `ResourceSnapshots` | `Id` (AI) | `CpuPercent REAL NOT NULL`, `RamPercent REAL NOT NULL`, `DiskPercent REAL NOT NULL`, `GpuPercent REAL NOT NULL`, `BottleneckReason TEXT`, `CreatedAt` | `idx_resourcesnapshots_createdat (CreatedAt DESC)` |

> [!NOTE]
> WinCare Pro does not store financial/currency values in SQLite. If future modules add financial/quota counters, they MUST use `INTEGER` (minor units) or `TEXT`/`NUMERIC` — never `REAL`/`FLOAT` for currency.

---

## 3. Production SQLite WAL & Concurrency Rules

1. **Mandatory PRAGMAs on Connection Open:**
   - `PRAGMA journal_mode=WAL;`
   - `PRAGMA synchronous=NORMAL;`
   - `PRAGMA foreign_keys=ON;`
   - `PRAGMA busy_timeout=5000;`
2. **Thread Synchronization (`lock (_dbLock)`):** Every read/write in `DbManager.cs` MUST acquire `lock (_dbLock)`. External I/O, network calls, or `RunOnUI()` MUST NOT execute inside `_dbLock`.
3. **Encryption Decision (SQLCipher vs WAL + DPAPI):**
   - **Decision:** Keep standard `SQLitePCLRaw.bundle_e_sqlite3` (WAL) + Windows DPAPI (`CryptoHelper.cs`) for any sensitive tokens/secrets.
   - **Rationale:** `Logs`, `ResourceSnapshots`, and `StateSnapshots` contain operational telemetry, not PII or credentials. Avoiding SQLCipher keeps RAM <= 15 MB in tray mode and prevents native crypto binary overhead.
4. **Migration & Backup Safety:**
   - Schema versions are tracked via `PRAGMA user_version` (`1 -> 2 -> 3 -> ...`), **strictly append-only** (never edit already-shipped migration blocks).
   - Before executing a newer schema migration (`currentVersion < targetVersion`), `DbManager` MUST copy the `.db` file to a timestamped `.bak` backup.
5. **Local JSON Config Recovery:**
   - User profile JSON files MUST include `schemaVersion`. On JSON corruption (`JsonException`), back up the corrupt file as `.corrupt.bak` and restore safe defaults cleanly.
6. **xUnit Isolation:** All database tests in `WinCarePro.Tests` MUST use `[Collection("DatabaseTestCollection")]` and isolated temp/in-memory DB paths.
