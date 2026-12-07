---
name: db-migration-safe
description: Author append-only SQLite WAL schema migrations with pre-migration .db backup and lock (_dbLock) synchronization.
---

# DB Migration Safe (Phase 0 Companion Skill)

This skill delegates to WinCare Pro's canonical persistence playbook and schema spec:
- [wincare-db-wal](../wincare-db-wal/SKILL.md) — `DbManager.cs`, `lock (_dbLock)`, parameterized SQL, `DatabaseTestCollection`
- [15_DATABASE_SCHEMA_AND_WAL.md](../../../docs/15_DATABASE_SCHEMA_AND_WAL.md) — `PRAGMA user_version`, WAL PRAGMAs, DPAPI vs SQLCipher

## Quick Checklist
1. Never modify or delete already-shipped `PRAGMA user_version` migration blocks (Tier 2 Create-Only).
2. Create a timestamped `.db.bak` backup before executing a new schema migration.
3. Wrap all SQLite reads/writes in `lock (_dbLock)` with zero external I/O inside the lock.
4. Run `WinCarePro.Tests` using `[Collection("DatabaseTestCollection")]`.
