# 03 — Database Storage & SQLite WAL Schema (`WinCare Pro v7.0.0`)

> **Phase:** Phase 0 (Docs-First) | **Engine:** `Microsoft.Data.Sqlite 10.0.9` + `SQLitePCLRaw.bundle_e_sqlite3 3.0.5`  
> **Companion:** [04_DATABASE_AND_STORAGE.md](04_DATABASE_AND_STORAGE.md) • [ADR-003](adr/ADR-003-storage-wal-append-only-migrations-and-audit-log.md)

---

## 1. Mandatory SQLite WAL PRAGMAs & Concurrency Rules

All connections opened by `DbManager` MUST apply these PRAGMAs immediately upon open:

```sql
PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
PRAGMA foreign_keys = ON;
PRAGMA busy_timeout = 5000;
PRAGMA cache_size = -1000;
PRAGMA temp_store = MEMORY;
```

- **Synchronization Invariant:** Every SQLite read/write in `DbManager.cs` MUST acquire `lock (_dbLock)`.
- **Zero-I/O Inside Lock:** NEVER perform filesystem scans, registry calls, Win32 P/Invoke, or network I/O while holding `lock (_dbLock)`.
- **xUnit Isolation:** All database tests MUST be decorated with `[Collection(nameof(DatabaseTestCollection))]`.

---

## 2. Target v7.0.0 Entity-Relationship Diagram (Mermaid)

```mermaid
erDiagram
    audit_logs {
        INTEGER id PK
        TEXT timestamp_utc
        TEXT correlation_id
        TEXT module
        TEXT action
        TEXT target_sanitized
        TEXT privilege_mode
        TEXT outcome
        TEXT error_code
        TEXT details_json
    }
    scan_history {
        INTEGER id PK
        TEXT scan_id UK
        TEXT module
        TEXT started_at_utc
        TEXT completed_at_utc
        TEXT status
        INTEGER items_found
        INTEGER bytes_reclaimed
        INTEGER duration_ms
    }
    registry_backups {
        INTEGER id PK
        TEXT backup_id UK
        TEXT created_at_utc
        TEXT hive_path
        TEXT backup_file_path
        TEXT sha256_hash
        INTEGER is_restored
    }
    scheduled_tasks {
        INTEGER id PK
        TEXT task_key UK
        TEXT module
        TEXT cron_or_interval
        INTEGER is_enabled
        TEXT last_run_utc
        TEXT last_status
    }
    app_settings {
        TEXT key PK
        TEXT value_plain_or_dpapi
        INTEGER is_encrypted
        INTEGER schema_version
        TEXT updated_at_utc
    }
    notifications {
        INTEGER id PK
        TEXT created_at_utc
        TEXT severity
        TEXT title_key
        TEXT message_key
        INTEGER is_read
        TEXT action_route
    }
    resource_snapshots {
        INTEGER id PK
        TEXT captured_at_utc
        REAL cpu_percent
        REAL ram_percent
        REAL disk_percent
        INTEGER health_score
    }

    scan_history ||--o{ audit_logs : "correlates via scan_id/correlation_id"
    registry_backups ||--o{ audit_logs : "logs backup/restore events"
```

> **Legacy v3 Compatibility:** Existing `DbManager.cs` (`PRAGMA user_version = 3`) tables (`Users`, `Logs`, `Reports`, `UpdatedApps`, `Notifications`, `StateSnapshots`, `ResourceSnapshots`) will be preserved and migrated forward via **append-only** `user_version >= 4` steps in Phase 1.

---

## 3. Append-Only Migrations, Pre-Migration Backup & Config Auto-Recovery

1. **Append-Only Migration Rule:** NEVER edit shipped migration steps (`user_version` 1, 2, 3). New tables/columns MUST be added in `user_version = 4, 5, ...` inside a single `SqliteTransaction`.
2. **Automatic Pre-Migration `.db` Backup:** Before executing any migration where `currentVersion < TargetSchemaVersion`:
   - Checkpoint WAL (`PRAGMA wal_checkpoint(TRUNCATE);`).
   - Copy `wincare.db` to `backups/wincare_v{currentVersion}_{yyyyMMddHHmmss}.db.bak`.
   - Retain the last 5 pre-migration backups; if migration fails, roll back transaction and restore `.db.bak` automatically.
3. **`schemaVersion` & User Config Auto-Recovery:**
   - `app_settings` (and optional `settings.json` export) tracks `schema_version`.
   - If `app_settings` fails deserialization or integrity check (`PRAGMA integrity_check`), archive the corrupted payload to `CrashLogger`, reset only the corrupted key/config to safe defaults, and surface a non-blocking localized `InfoBar` notice.
4. **Encryption Policy:** Database remains standard SQLite WAL for sub-millisecond telemetry speed, while sensitive values stored in `app_settings` (`is_encrypted = 1`) are protected with `CryptoHelper.Protect()` (DPAPI) before insertion (`ADR-003`).
