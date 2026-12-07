# ADR-003: SQLite WAL Concurrency, Encryption & Migration Safety

- **Status:** Accepted (Phase 0)
- **Date:** 2026-12-07

## Context
WinCare Pro persists operational logs, resource snapshots, notifications, state snapshots, and updated app history locally (`DbManager.cs`). Background telemetry writes must not lock out UI reads, and schema upgrades must never corrupt user history.

## Decision
1. **SQLite WAL Configuration:** Enable `PRAGMA journal_mode=WAL;`, `PRAGMA synchronous=NORMAL;`, `PRAGMA foreign_keys=ON;`, and `PRAGMA busy_timeout=5000;`.
2. **Synchronization:** All SQLite reads/writes in `DbManager.cs` are serialized via `lock (_dbLock)`. External I/O and UI dispatching are forbidden inside `_dbLock`.
3. **Encryption Strategy (WAL + DPAPI vs SQLCipher):** Keep standard `SQLitePCLRaw.bundle_e_sqlite3` for telemetry/logs and encrypt any sensitive secrets/tokens via Windows DPAPI (`CryptoHelper.cs`) before storage.
4. **Append-Only Migrations & Backups:** Track schema via `PRAGMA user_version` (`1 -> 2 -> 3 -> ...`), never edit shipped migrations, and create a timestamped `.db.bak` before applying any new migration.

## Consequences
- **Positive:** Concurrent-safe telemetry, minimal RAM footprint in tray mode, and zero-dependency xUnit testing via `DatabaseTestCollection`.
- **Trade-off:** Operational telemetry tables (`Logs`, `ResourceSnapshots`) are not encrypted at rest; if future features store PII or credentials in SQLite, `CryptoHelper` field-level DPAPI or SQLCipher must be introduced.
