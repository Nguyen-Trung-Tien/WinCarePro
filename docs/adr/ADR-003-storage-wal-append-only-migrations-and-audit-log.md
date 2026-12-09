# ADR-003: SQLite WAL, Append-Only Migrations & Immutable Audit Log

- **Status:** Accepted (Phase 0 — WinCare Pro v7.0.0)
- **Context:** WinCare Pro persists high-frequency telemetry (`ResourceSnapshots`), user settings, registry backup metadata, and security audit trails locally without an external database server.
- **Decision:**
  1. **SQLite 3 WAL Mode:** Enforce `PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;` on every `DbManager` connection.
  2. **Lock Discipline:** All SQLite reads/writes acquire `lock (_dbLock)` with zero external file/network/Win32 I/O inside the lock.
  3. **Append-Only Migrations & Pre-Migration Backup:** Shipped `PRAGMA user_version` steps (`1..3`) are immutable. v7.0.0 schema additions (`audit_logs`, `scan_history`, `registry_backups`, `scheduled_tasks`, `app_settings`) MUST be added as `user_version >= 4` inside transactions, preceded by an automatic `.db.bak` snapshot.
  4. **DPAPI over SQLCipher:** Keep standard SQLite WAL for sub-millisecond telemetry performance; encrypt sensitive `app_settings` values with `CryptoHelper` (Windows DPAPI).
  5. **Auto-Recovery:** Track `schemaVersion` for user config; corrupt config payloads are quarantined/logged via `CrashLogger` and reset safely.
- **Consequences:**
  - *Positive:* Zero migration data loss, sub-millisecond telemetry writes, and full auditability via append-only `audit_logs`.
  - *Trade-off:* Non-sensitive telemetry/history tables are not full-file encrypted at rest (mitigated by OS NTFS profile permissions + DPAPI on secrets).
