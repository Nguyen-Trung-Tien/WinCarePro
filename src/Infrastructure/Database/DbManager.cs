using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Data.Sqlite;
using WinCarePro.Models;

namespace WinCarePro.Database;

public class DbManager
{
    private static readonly object DbLock = new();

    public static event Action<WinCarePro.Models.NotificationItem>? OnNotificationAdded;
    public static event Action? OnNotificationsChanged;
    public static event Action<LogEntry>? OnLogAdded;

    private static readonly string AppDataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "WinCarePro"
    );
    private static readonly string DbPath = Path.Combine(AppDataPath, "wincaredb.db");
    private static readonly string ConnectionString = $"Data Source={DbPath};";

    private static volatile bool _isWalModeConfigured;

    public static SqliteConnection CreateAndOpenConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        try
        {
            connection.Open();
            string pragmaSql = _isWalModeConfigured
                ? "PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000; PRAGMA cache_size=-1000; PRAGMA temp_store=MEMORY; PRAGMA mmap_size=268435456; PRAGMA foreign_keys=ON;"
                : "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000; PRAGMA cache_size=-1000; PRAGMA temp_store=MEMORY; PRAGMA mmap_size=268435456; PRAGMA foreign_keys=ON;";
            using (var cmd = new SqliteCommand(pragmaSql, connection))
            {
                try
                {
                    cmd.ExecuteNonQuery();
                    _isWalModeConfigured = true;
                }
                catch (Exception ex)
                {
                    Infrastructure.Logging.CrashLogger.LogException("DbManager.PragmaInit", ex);
                }
            }
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static T ExecuteWithConnection<T>(Func<SqliteConnection, T> operation, T defaultValue = default!)
    {
        int maxRetries = 3;
        for (int attempt = 0; attempt < maxRetries; attempt++)
        {
            try
            {
                lock (DbLock)
                {
                    using var connection = CreateAndOpenConnection();
                    return operation(connection);
                }
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 5 || ex.Message.Contains("locked", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("busy", StringComparison.OrdinalIgnoreCase))
            {
                if (attempt == maxRetries - 1)
                {
                    Infrastructure.Logging.CrashLogger.LogException($"DbManager.ExecuteWithConnection (Locked/Busy after {maxRetries} attempts)", ex);
                    return defaultValue;
                }
                Thread.Sleep(50 * (attempt + 1));
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("DbManager.ExecuteWithConnection", ex);
                return defaultValue;
            }
        }
        return defaultValue;
    }

    public static void ExecuteInTransaction(Action<SqliteConnection, SqliteTransaction> operation)
    {
        int maxRetries = 3;
        for (int attempt = 0; attempt < maxRetries; attempt++)
        {
            try
            {
                lock (DbLock)
                {
                    using var connection = CreateAndOpenConnection();
                    using var transaction = connection.BeginTransaction();
                    try
                    {
                        operation(connection, transaction);
                        transaction.Commit();
                        return;
                    }
                    catch (Exception ex)
                    {
                        Infrastructure.Logging.CrashLogger.LogException("DbManager.ExecuteInTransaction: Rolled back due to error", ex);
                        try { transaction.Rollback(); } catch (Exception rbEx) { Infrastructure.Logging.CrashLogger.LogException("DbManager.TransactionRollback", rbEx); }
                        throw;
                    }
                }
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 5 || ex.Message.Contains("locked", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("busy", StringComparison.OrdinalIgnoreCase))
            {
                if (attempt == maxRetries - 1)
                {
                    Infrastructure.Logging.CrashLogger.LogException($"DbManager.ExecuteInTransaction (Locked/Busy after {maxRetries} attempts)", ex);
                    throw;
                }
                Thread.Sleep(50 * (attempt + 1));
            }
        }
    }

    private static void ExecuteWithConnection(Action<SqliteConnection> operation)
    {
        int maxRetries = 3;
        for (int attempt = 0; attempt < maxRetries; attempt++)
        {
            try
            {
                lock (DbLock)
                {
                    using var connection = CreateAndOpenConnection();
                    operation(connection);
                    return;
                }
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 5 || ex.Message.Contains("locked", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("busy", StringComparison.OrdinalIgnoreCase))
            {
                if (attempt == maxRetries - 1)
                {
                    Infrastructure.Logging.CrashLogger.LogException($"DbManager.ExecuteWithConnection (Locked/Busy after {maxRetries} attempts)", ex);
                    return;
                }
                Thread.Sleep(50 * (attempt + 1));
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("DbManager.ExecuteWithConnection(Action)", ex);
                return;
            }
        }
    }

    private static volatile string? _cachedSettings;

    private const int CurrentSchemaVersion = 5;
    private const int MaxPreMigrationBackups = 5;

    public static string? BackupBeforeMigration(SqliteConnection connection, long currentVersion)
    {
        if (currentVersion <= 0 || currentVersion >= CurrentSchemaVersion) return null;

        string dbFile = connection.DataSource;
        if (string.IsNullOrWhiteSpace(dbFile) ||
            dbFile.Equals(":memory:", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(dbFile))
        {
            return null;
        }

        try
        {
            using (var walCmd = new SqliteCommand("PRAGMA wal_checkpoint(TRUNCATE);", connection))
            {
                walCmd.ExecuteNonQuery();
            }

            string backupPath = $"{dbFile}.pre_v{currentVersion}.{DateTime.Now:yyyyMMdd_HHmmss_fff}.bak";
            File.Copy(dbFile, backupPath, overwrite: true);
            Infrastructure.Logging.CrashLogger.LogMessage("DbManager.MigrationBackup", $"Created pre-migration backup: {backupPath}");
            RotatePreMigrationBackups(dbFile, MaxPreMigrationBackups);
            return backupPath;
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("DbManager.MigrationBackup", ex);
            return null;
        }
    }

    public static void RotatePreMigrationBackups(string dbFilePath, int maxToKeep = MaxPreMigrationBackups)
    {
        try
        {
            string? dir = Path.GetDirectoryName(dbFilePath);
            string fileName = Path.GetFileName(dbFilePath);
            if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(fileName) || !Directory.Exists(dir))
            {
                return;
            }

            var backups = new DirectoryInfo(dir)
                .GetFiles($"{fileName}.pre_v*.bak")
                .OrderByDescending(f => f.CreationTimeUtc)
                .ThenByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Skip(Math.Max(1, maxToKeep));

            foreach (var oldBackup in backups)
            {
                if (Core.Helpers.SafePathGuard.IsSafeToDelete(oldBackup.FullName))
                {
                    oldBackup.Delete();
                }
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("DbManager.RotatePreMigrationBackups", ex);
        }
    }

    private static void EnsureSchemaMigrationsTable(SqliteConnection connection)
    {
        using var cmd = new SqliteCommand(@"
            CREATE TABLE IF NOT EXISTS schema_migrations (
                Version INTEGER PRIMARY KEY,
                Name TEXT NOT NULL,
                AppliedAtUtc TEXT NOT NULL
            );", connection);
        cmd.ExecuteNonQuery();
    }

    private static void RecordMigration(SqliteConnection connection, int version, string name, SqliteTransaction? transaction = null)
    {
        using var cmd = new SqliteCommand(
            "INSERT OR IGNORE INTO schema_migrations (Version, Name, AppliedAtUtc) VALUES ($version, $name, $appliedAtUtc);",
            connection,
            transaction);
        cmd.Parameters.AddWithValue("$version", version);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$appliedAtUtc", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public static void ApplyMigrations(SqliteConnection connection)
    {
        long currentVersion = 0;
        using (var cmd = new SqliteCommand("PRAGMA user_version;", connection))
        {
            var res = cmd.ExecuteScalar();
            if (res != null && long.TryParse(res.ToString(), out long v))
            {
                currentVersion = v;
            }
        }

        BackupBeforeMigration(connection, currentVersion);
        EnsureSchemaMigrationsTable(connection);

        if (currentVersion >= 1) RecordMigration(connection, 1, "InitialBaseline");
        if (currentVersion >= 2) RecordMigration(connection, 2, "SnapshotAndLogIndexes");
        if (currentVersion >= 3) RecordMigration(connection, 3, "ResourceSnapshots");

        if (currentVersion < 1)
        {
            // Initial baseline schema (Version 1)
            using (var cmd = new SqliteCommand(@"
                CREATE TABLE IF NOT EXISTS Users (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Username TEXT NOT NULL,
                    Settings TEXT,
                    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
                );
                CREATE TABLE IF NOT EXISTS Logs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Action TEXT NOT NULL,
                    Module TEXT NOT NULL,
                    Status TEXT NOT NULL,
                    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
                );
                CREATE INDEX IF NOT EXISTS idx_logs_module_createdat ON Logs (Module, CreatedAt DESC);
                CREATE TABLE IF NOT EXISTS Reports (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ReportName TEXT NOT NULL,
                    FilePath TEXT NOT NULL,
                    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
                );
                CREATE TABLE IF NOT EXISTS UpdatedApps (
                    AppId TEXT PRIMARY KEY,
                    Version TEXT NOT NULL,
                    UpdatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
                );
                CREATE TABLE IF NOT EXISTS Notifications (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Title TEXT NOT NULL,
                    Message TEXT NOT NULL,
                    Level TEXT NOT NULL,
                    IsRead INTEGER DEFAULT 0,
                    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
                );
                CREATE TABLE IF NOT EXISTS StateSnapshots (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Category TEXT NOT NULL,
                    KeyName TEXT NOT NULL,
                    OriginalValue TEXT,
                    NewValue TEXT,
                    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
                );
                CREATE INDEX IF NOT EXISTS idx_notifications_isread_createdat ON Notifications (IsRead, CreatedAt DESC);
                PRAGMA user_version = 1;
            ", connection))
            {
                cmd.ExecuteNonQuery();
            }
            currentVersion = 1;
            RecordMigration(connection, 1, "InitialBaseline");
        }

        if (currentVersion < 2)
        {
            // Migration to Version 2: Index on StateSnapshots and Logs
            using (var cmd = new SqliteCommand(@"
                CREATE INDEX IF NOT EXISTS idx_snapshots_cat_key ON StateSnapshots (Category, KeyName, CreatedAt DESC);
                CREATE INDEX IF NOT EXISTS idx_logs_createdat ON Logs (CreatedAt DESC);
                PRAGMA user_version = 2;
            ", connection))
            {
                cmd.ExecuteNonQuery();
            }
            currentVersion = 2;
            RecordMigration(connection, 2, "SnapshotAndLogIndexes");
        }

        if (currentVersion < 3)
        {
            // Migration to Version 3: ResourceSnapshots table and index
            using (var cmd = new SqliteCommand(@"
                CREATE TABLE IF NOT EXISTS ResourceSnapshots (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    CpuPercent REAL NOT NULL,
                    RamPercent REAL NOT NULL,
                    DiskPercent REAL NOT NULL,
                    GpuPercent REAL NOT NULL,
                    BottleneckReason TEXT,
                    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP
                );
                CREATE INDEX IF NOT EXISTS idx_resourcesnapshots_createdat ON ResourceSnapshots (CreatedAt DESC);
                PRAGMA user_version = 3;
            ", connection))
            {
                cmd.ExecuteNonQuery();
            }
            currentVersion = 3;
            RecordMigration(connection, 3, "ResourceSnapshots");
        }

        if (currentVersion < 4)
        {
            // Migration to Version 4: Append-only audit_logs table for sensitive OS operations
            using var tx = connection.BeginTransaction();
            using (var cmd = new SqliteCommand(@"
                CREATE TABLE IF NOT EXISTS audit_logs (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    timestamp_utc TEXT NOT NULL,
                    correlation_id TEXT,
                    module TEXT NOT NULL,
                    action TEXT NOT NULL,
                    target_sanitized TEXT,
                    privilege_mode TEXT NOT NULL DEFAULT 'Standard',
                    outcome TEXT NOT NULL,
                    error_code TEXT,
                    details_json TEXT
                );
                CREATE INDEX IF NOT EXISTS idx_audit_logs_timestamp ON audit_logs (timestamp_utc DESC);
                CREATE INDEX IF NOT EXISTS idx_audit_logs_module_action ON audit_logs (module, action, timestamp_utc DESC);
                PRAGMA user_version = 4;
            ", connection, tx))
            {
                cmd.ExecuteNonQuery();
            }
            RecordMigration(connection, 4, "AuditLogsAppendOnly", tx);
            tx.Commit();
            currentVersion = 4;
        }

        if (currentVersion < 5)
        {
            using var tx = connection.BeginTransaction();
            using (var cmd = new SqliteCommand(@"
                CREATE TABLE IF NOT EXISTS speed_test_history (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    timestamp_utc TEXT NOT NULL,
                    ping_ms REAL NOT NULL,
                    jitter_ms REAL NOT NULL,
                    download_mbps REAL NOT NULL,
                    upload_mbps REAL NOT NULL,
                    server_name TEXT NOT NULL,
                    isp_name TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS idx_speed_test_history_ts ON speed_test_history (timestamp_utc DESC);
                PRAGMA user_version = 5;
            ", connection, tx))
            {
                cmd.ExecuteNonQuery();
            }
            RecordMigration(connection, 5, "SpeedTestHistory", tx);
            tx.Commit();
            currentVersion = 5;
        }
    }

    public static void InitializeDatabase()
    {
        _cachedSettings = null; // Clear cache on database initialization
        _isWalModeConfigured = false;
        if (!Directory.Exists(AppDataPath))
        {
            try
            {
                Directory.CreateDirectory(AppDataPath);
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("DbManager.CreateAppDataDir", ex);
            }
        }

        ExecuteWithConnection(connection =>
        {
            ApplyMigrations(connection);

            // Check if default user exists, if not, create one
            var checkUser = "SELECT COUNT(*) FROM Users";
            long userCount = 0;
            using (var command = new SqliteCommand(checkUser, connection))
            {
                userCount = (long)(command.ExecuteScalar() ?? 0L);
            }

            if (userCount == 0)
            {
                var insertUser = "INSERT INTO Users (Id, Username, Settings) VALUES (1, $username, $settings) ON CONFLICT(Id) DO NOTHING;";
                using var command = new SqliteCommand(insertUser, connection);
                command.Parameters.AddWithValue("$username", Environment.UserName);
                command.Parameters.AddWithValue("$settings", "{\"Theme\":\"Dark\",\"LanguageIndex\":0,\"AccentColor\":\"Default\",\"AutoScan\":false,\"ReportFormat\":\"TXT\",\"TransparencyLevel\":10.0,\"EnableAnimations\":true}");
                command.ExecuteNonQuery();
            }
        });

        // Warmup: Pre-populate settings cache to avoid first cold DB hit on startup
        GetSettings();
    }

    public static (string? OriginalValue, string? NewValue)? GetLastSnapshot(string category, string keyName)
    {
        return ExecuteWithConnection(connection =>
        {
            var query = "SELECT OriginalValue, NewValue FROM StateSnapshots WHERE Category = $cat AND KeyName = $key ORDER BY Id DESC LIMIT 1;";
            using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("$cat", category);
            command.Parameters.AddWithValue("$key", keyName);
            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                string? orig = reader.IsDBNull(0) ? null : reader.GetString(0);
                string? neu = reader.IsDBNull(1) ? null : reader.GetString(1);
                return ((string?, string?)?)(orig, neu);
            }
            return null;
        });
    }

    public static void LogAction(string action, string module, string status)
    {
        ExecuteWithConnection(connection =>
        {
            var insertLog = "INSERT INTO Logs (Action, Module, Status) VALUES ($action, $module, $status)";
            using var command = new SqliteCommand(insertLog, connection);
            command.Parameters.AddWithValue("$action", action);
            command.Parameters.AddWithValue("$module", module);
            command.Parameters.AddWithValue("$status", status);
            command.ExecuteNonQuery();
        });

        try
        {
            OnLogAdded?.Invoke(new LogEntry
            {
                Action = action,
                Module = module,
                Status = status,
                CreatedAt = DateTime.Now
            });
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("DbManager.OnLogAdded", ex);
        }
    }

    public static List<LogEntry> GetLogs(string? module = null, string? search = null)
    {
        return ExecuteWithConnection(connection =>
        {
            var logs = new List<LogEntry>();
            var query = "SELECT Id, Action, Module, Status, CreatedAt FROM Logs";
            var conditions = new List<string>();

            if (!string.IsNullOrEmpty(module))
            {
                conditions.Add("Module = $module");
            }
            if (!string.IsNullOrEmpty(search))
            {
                conditions.Add("(Action LIKE $search OR Module LIKE $search OR Status LIKE $search)");
            }

            if (conditions.Count > 0)
            {
                query += " WHERE " + string.Join(" AND ", conditions);
            }
            query += " ORDER BY CreatedAt DESC LIMIT 200";

            using var command = new SqliteCommand(query, connection);
            if (!string.IsNullOrEmpty(module))
            {
                command.Parameters.AddWithValue("$module", module);
            }
            if (!string.IsNullOrEmpty(search))
            {
                command.Parameters.AddWithValue("$search", $"%{search}%");
            }

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                logs.Add(new LogEntry
                {
                    Id = reader.GetInt32(0),
                    Action = reader.GetString(1),
                    Module = reader.GetString(2),
                    Status = reader.GetString(3),
                    CreatedAt = DateTime.TryParse(reader.GetValue(4)?.ToString(), out var dt) ? dt : DateTime.Now
                });
            }
            return logs;
        }, new List<LogEntry>());
    }

    public static void SaveReport(string name, string filePath)
    {
        ExecuteWithConnection(connection =>
        {
            var insertReport = "INSERT INTO Reports (ReportName, FilePath) VALUES ($name, $filePath)";
            using var command = new SqliteCommand(insertReport, connection);
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$filePath", filePath);
            command.ExecuteNonQuery();
        });
    }

    public static List<ReportEntry> GetReports()
    {
        return ExecuteWithConnection(connection =>
        {
            var reports = new List<ReportEntry>();
            var query = "SELECT Id, ReportName, FilePath, CreatedAt FROM Reports ORDER BY CreatedAt DESC";
            using var command = new SqliteCommand(query, connection);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                reports.Add(new ReportEntry
                {
                    Id = reader.GetInt32(0),
                    ReportName = reader.GetString(1),
                    FilePath = reader.GetString(2),
                    CreatedAt = DateTime.TryParse(reader.GetValue(3)?.ToString(), out var dt) ? dt : DateTime.Now
                });
            }
            return reports;
        }, new List<ReportEntry>());
    }

    public static string GetSettings()
    {
        // Thread-safe cache read: capture volatile reference once
        var cached = _cachedSettings;
        if (cached != null) return cached;

        return ExecuteWithConnection(connection =>
        {
            var query = "SELECT Settings FROM Users ORDER BY Id ASC LIMIT 1";
            using var command = new SqliteCommand(query, connection);
            var result = command.ExecuteScalar();
            var value = result?.ToString() ?? "";
            _cachedSettings = value; // Atomic volatile write
            return value;
        }, "");
    }

    public static void SaveSettings(string settings)
    {
        // Validate JSON structure before persisting — prevents corrupt settings from crashing all callers
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(settings);
        }
        catch
        {
            System.Diagnostics.Debug.WriteLine("[DbManager] SaveSettings rejected: invalid JSON");
            return; // Reject invalid JSON silently
        }

        _cachedSettings = settings;
        ExecuteWithConnection(connection =>
        {
            var updateSettings = "INSERT INTO Users (Id, Username, Settings) VALUES (1, 'DefaultUser', $settings) ON CONFLICT(Id) DO UPDATE SET Settings = $settings;";
            using var command = new SqliteCommand(updateSettings, connection);
            command.Parameters.AddWithValue("$settings", settings);
            command.ExecuteNonQuery();
        });
    }

    public static void SaveUpdatedApp(string appId, string version)
    {
        ExecuteWithConnection(connection =>
        {
            var query = "INSERT OR REPLACE INTO UpdatedApps (AppId, Version) VALUES ($appId, $version)";
            using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("$appId", appId);
            command.Parameters.AddWithValue("$version", version);
            command.ExecuteNonQuery();
        });
    }

    public static Dictionary<string, string> GetUpdatedApps()
    {
        return ExecuteWithConnection(connection =>
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var query = "SELECT AppId, Version FROM UpdatedApps";
            using var command = new SqliteCommand(query, connection);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                dict[reader.GetString(0)] = reader.GetString(1);
            }
            return dict;
        }, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }

    public static int CleanupOldLogs(int retentionDays = 90)
    {
        return ExecuteWithConnection(connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM Logs WHERE CreatedAt < @cutoff";
            cmd.Parameters.AddWithValue("@cutoff", DateTime.UtcNow.AddDays(-retentionDays).ToString("yyyy-MM-dd HH:mm:ss"));
            return cmd.ExecuteNonQuery();
        }, 0);
    }

    public static void ClearAllLogs()
    {
        ExecuteWithConnection(connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM Logs";
            cmd.ExecuteNonQuery();
        });
    }

    public static void ClearAllReports()
    {
        ExecuteWithConnection(connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM Reports";
            cmd.ExecuteNonQuery();
        });
    }

    public static List<LogEntry> GetRecentLogs(int limit = 50)
    {
        return ExecuteWithConnection(connection =>
        {
            var logs = new List<LogEntry>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Id, Action, Module, Status, CreatedAt FROM Logs ORDER BY Id DESC LIMIT @limit";
            cmd.Parameters.AddWithValue("@limit", limit);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                logs.Add(new LogEntry
                {
                    Id = reader.GetInt32(0),
                    Action = reader.GetString(1),
                    Module = reader.GetString(2),
                    Status = reader.GetString(3),
                    CreatedAt = DateTime.TryParse(reader.GetValue(4)?.ToString(), out var dt) ? dt : DateTime.Now
                });
            }
            return logs;
        }, new List<LogEntry>());
    }

    public static void AddNotification(string title, string message, string level = "Info", bool showToast = true)
    {
        ExecuteWithConnection(connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "INSERT INTO Notifications (Title, Message, Level, IsRead) VALUES (@title, @message, @level, 0)";
            cmd.Parameters.AddWithValue("@title", title);
            cmd.Parameters.AddWithValue("@message", message);
            cmd.Parameters.AddWithValue("@level", level);
            cmd.ExecuteNonQuery();
        });

        try
        {
            OnNotificationAdded?.Invoke(new WinCarePro.Models.NotificationItem
            {
                Title = title,
                Message = message,
                Level = level,
                IsRead = false,
                ShowToast = showToast,
                CreatedAt = DateTime.Now
            });
            OnNotificationsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("DbManager.AddNotification.OnNotificationAdded", ex);
        }
    }

    public static List<WinCarePro.Models.NotificationItem> GetRecentNotifications(int limit = 50)
    {
        return ExecuteWithConnection(connection =>
        {
            var list = new List<WinCarePro.Models.NotificationItem>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Id, Title, Message, Level, IsRead, CreatedAt FROM Notifications ORDER BY Id DESC LIMIT @limit";
            cmd.Parameters.AddWithValue("@limit", limit);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new WinCarePro.Models.NotificationItem
                {
                    Id = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    Message = reader.GetString(2),
                    Level = reader.GetString(3),
                    IsRead = reader.GetInt32(4) != 0,
                    CreatedAt = DateTime.TryParse(reader.GetValue(5)?.ToString(), out var dt) ? dt : DateTime.Now
                });
            }
            return list;
        }, new List<WinCarePro.Models.NotificationItem>());
    }

    public static void MarkAllNotificationsAsRead()
    {
        ExecuteWithConnection(connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Notifications SET IsRead = 1 WHERE IsRead = 0";
            cmd.ExecuteNonQuery();
        });

        try
        {
            OnNotificationsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("DbManager.MarkAllNotificationsAsRead.OnNotificationsChanged", ex);
        }
    }

    public static int GetUnreadNotificationsCount()
    {
        return ExecuteWithConnection(connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Notifications WHERE IsRead = 0";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }, 0);
    }

    public static void ClearAllNotifications()
    {
        ExecuteWithConnection(connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM Notifications";
            cmd.ExecuteNonQuery();
        });

        try
        {
            OnNotificationsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("DbManager.ClearAllNotifications.OnNotificationsChanged", ex);
        }
    }

    public static void DeleteNotification(int id)
    {
        ExecuteWithConnection(connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM Notifications WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        });

        try
        {
            OnNotificationsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("DbManager.DeleteNotification.OnNotificationsChanged", ex);
        }
    }

    public static void RunDatabaseMaintenance()
    {
        // Check if database maintenance was run in the last 7 days to avoid heavy VACUUM on every launch
        bool shouldRun = false;
        try
        {
            var logs = GetLogs("Database", "Database maintenance completed.");
            if (logs.Count == 0)
            {
                shouldRun = true;
            }
            else
            {
                var lastRun = logs[0].CreatedAt;
                if ((DateTime.Now - lastRun).TotalDays >= 7)
                {
                    shouldRun = true;
                }
            }
        }
        catch
        {
            shouldRun = true; // Safe fallback
        }

        if (!shouldRun) return;

        int retentionDays = 30; // Default fallback
        try
        {
            string raw = GetSettings();
            if (!string.IsNullOrEmpty(raw))
            {
                using var doc = System.Text.Json.JsonDocument.Parse(raw);
                if (doc.RootElement.TryGetProperty("PerformanceHistoryDurationIndex", out var durationProp))
                {
                    int index = durationProp.GetInt32();
                    retentionDays = index switch
                    {
                        0 => 7,   // 7 Days
                        1 => 30,  // 30 Days
                        2 => 90,  // 90 Days
                        _ => 30
                    };
                }
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("DbManager.RunDatabaseMaintenance.Settings", ex);
        }

        ExecuteWithConnection(connection =>
        {

            // 1. Auto clean logs older than retentionDays days before compaction
            try
            {
                using var cleanCmd = connection.CreateCommand();
                cleanCmd.CommandText = "DELETE FROM Logs WHERE CreatedAt < @cutoff";
                cleanCmd.Parameters.AddWithValue("@cutoff", DateTime.Now.AddDays(-retentionDays).ToString("yyyy-MM-dd HH:mm:ss"));
                cleanCmd.ExecuteNonQuery();
            }
            catch (Exception ex) { WinCarePro.Infrastructure.Logging.CrashLogger.LogException("DbManager.Maintenance.CleanLogs", ex); }

            // 2. Auto clean state snapshots older than 30 days
            try
            {
                using var cleanSnapCmd = connection.CreateCommand();
                cleanSnapCmd.CommandText = "DELETE FROM StateSnapshots WHERE CreatedAt < @cutoff";
                cleanSnapCmd.Parameters.AddWithValue("@cutoff", DateTime.Now.AddDays(-30).ToString("yyyy-MM-dd HH:mm:ss"));
                cleanSnapCmd.ExecuteNonQuery();
            }
            catch (Exception ex) { WinCarePro.Infrastructure.Logging.CrashLogger.LogException("DbManager.Maintenance.CleanSnapshots", ex); }

            // 3. Reclaim freed disk space, defragment tables, and truncate WAL logs
            try
            {
                using var cmd = new SqliteCommand("PRAGMA optimize; VACUUM; ANALYZE; PRAGMA wal_checkpoint(TRUNCATE);", connection);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { WinCarePro.Infrastructure.Logging.CrashLogger.LogException("DbManager.Maintenance.Vacuum", ex); }
        });

        // Log the completion of database maintenance to schedule the next run in 7 days
        LogAction("Database maintenance completed.", "Database", "Success");
    }

    #region DPAPI Security & Snapshot Methods

    public static string EncryptProtectedData(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return string.Empty;
        try
        {
            return Infrastructure.Security.CryptoHelper.ProtectString(plainText);
        }
        catch (Exception ex)
        {
            // Never expose plaintext on encryption failure — log and return empty
            Infrastructure.Logging.CrashLogger.LogException("DPAPI_ENCRYPT", ex);
            return string.Empty;
        }
    }

    public static string DecryptProtectedData(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return string.Empty;
        try
        {
            return Infrastructure.Security.CryptoHelper.UnprotectString(cipherText);
        }
        catch (Exception ex)
        {
            // Never expose ciphertext as plaintext fallback — log and return empty
            Infrastructure.Logging.CrashLogger.LogException("DPAPI_DECRYPT", ex);
            return string.Empty;
        }
    }

    public static void SaveSnapshot(string category, string keyName, string? originalValue, string? newValue)
    {
        ExecuteWithConnection(connection =>
        {
            var sql = "INSERT INTO StateSnapshots (Category, KeyName, OriginalValue, NewValue) VALUES ($cat, $key, $orig, $new)";
            using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("$cat", category);
            cmd.Parameters.AddWithValue("$key", keyName);
            cmd.Parameters.AddWithValue("$orig", (object?)originalValue ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$new", (object?)newValue ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        });
    }

    public static List<StateSnapshotEntry> GetSnapshots(string? category = null)
    {
        return ExecuteWithConnection(connection =>
        {
            var list = new List<StateSnapshotEntry>();
            var sql = "SELECT Id, Category, KeyName, OriginalValue, NewValue, CreatedAt FROM StateSnapshots";
            if (!string.IsNullOrEmpty(category))
            {
                sql += " WHERE Category = $cat";
            }
            sql += " ORDER BY CreatedAt DESC LIMIT 100";

            using var cmd = new SqliteCommand(sql, connection);
            if (!string.IsNullOrEmpty(category))
            {
                cmd.Parameters.AddWithValue("$cat", category);
            }

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new StateSnapshotEntry
                {
                    Id = reader.GetInt32(0),
                    Category = reader.GetString(1),
                    KeyName = reader.GetString(2),
                    OriginalValue = reader.IsDBNull(3) ? null : reader.GetString(3),
                    NewValue = reader.IsDBNull(4) ? null : reader.GetString(4),
                    CreatedAt = reader.IsDBNull(5) ? DateTime.Now : reader.GetDateTime(5)
                });
            }
            return list;
        }, new List<StateSnapshotEntry>());
    }

    #region Resource History & Bottleneck Insights

    private static int _resourceSnapshotCounter = 0;

    public static void SaveResourceSnapshot(double cpu, double ram, double disk, double gpu, string? bottleneckReason)
    {
        ExecuteWithConnection(connection =>
        {
            var query = "INSERT INTO ResourceSnapshots (CpuPercent, RamPercent, DiskPercent, GpuPercent, BottleneckReason) VALUES ($cpu, $ram, $disk, $gpu, $reason);";
            using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("$cpu", Math.Round(cpu, 1));
            command.Parameters.AddWithValue("$ram", Math.Round(ram, 1));
            command.Parameters.AddWithValue("$disk", Math.Round(disk, 1));
            command.Parameters.AddWithValue("$gpu", Math.Round(gpu, 1));
            command.Parameters.AddWithValue("$reason", (object?)bottleneckReason ?? DBNull.Value);
            command.ExecuteNonQuery();

            // Auto-purge old snapshots every 50 inserts to maintain zero database bloat
            if (Interlocked.Increment(ref _resourceSnapshotCounter) % 50 == 0)
            {
                using var purgeCmd = new SqliteCommand("DELETE FROM ResourceSnapshots WHERE CreatedAt < datetime('now', '-7 days');", connection);
                purgeCmd.ExecuteNonQuery();
            }
        });
    }

    public static List<ResourceSnapshotEntry> GetRecentResourceSnapshots(int limit = 60)
    {
        return ExecuteWithConnection(connection =>
        {
            var list = new List<ResourceSnapshotEntry>();
            var query = "SELECT Id, CpuPercent, RamPercent, DiskPercent, GpuPercent, BottleneckReason, CreatedAt FROM ResourceSnapshots ORDER BY CreatedAt DESC LIMIT $limit;";
            using var command = new SqliteCommand(query, connection);
            command.Parameters.AddWithValue("$limit", limit);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new ResourceSnapshotEntry
                {
                    Id = reader.GetInt32(0),
                    CpuPercent = reader.GetDouble(1),
                    RamPercent = reader.GetDouble(2),
                    DiskPercent = reader.GetDouble(3),
                    GpuPercent = reader.GetDouble(4),
                    BottleneckReason = reader.IsDBNull(5) ? null : reader.GetString(5),
                    CreatedAt = reader.IsDBNull(6) ? DateTime.Now : reader.GetDateTime(6)
                });
            }
            return list;
        }, new List<ResourceSnapshotEntry>());
    }

    public static ResourceInsightsSummary GetResourceInsights()
    {
        var snapshots = GetRecentResourceSnapshots(120);
        if (snapshots.Count == 0)
        {
            return new ResourceInsightsSummary();
        }

        double avgCpu = System.Linq.Enumerable.Average(snapshots, s => s.CpuPercent);
        double avgRam = System.Linq.Enumerable.Average(snapshots, s => s.RamPercent);
        double avgDisk = System.Linq.Enumerable.Average(snapshots, s => s.DiskPercent);
        double peakCpu = System.Linq.Enumerable.Max(snapshots, s => s.CpuPercent);
        double peakRam = System.Linq.Enumerable.Max(snapshots, s => s.RamPercent);

        var bottlenecks = System.Linq.Enumerable.FirstOrDefault(
            System.Linq.Enumerable.OrderByDescending(
                System.Linq.Enumerable.GroupBy(
                    System.Linq.Enumerable.Where(snapshots, s => !string.IsNullOrEmpty(s.BottleneckReason)),
                    s => s.BottleneckReason!),
                g => System.Linq.Enumerable.Count(g)));

        string dominant = bottlenecks?.Key ?? "None";
        string insight = "System resource headroom is optimal with stable average load.";
        if (peakCpu > 90 || avgCpu > 70)
        {
            insight = "High processor demand observed. Optimize background services and startup applications.";
        }
        else if (peakRam > 85 || avgRam > 80)
        {
            insight = "Memory pressure detected. Recommend working set optimization and clearing memory standby lists.";
        }
        else if (avgDisk > 75)
        {
            insight = "Heavy storage I/O detected. Check for active background disk indexing or duplicate file scans.";
        }

        return new ResourceInsightsSummary
        {
            AverageCpu = Math.Round(avgCpu, 1),
            AverageRam = Math.Round(avgRam, 1),
            AverageDisk = Math.Round(avgDisk, 1),
            PeakCpu = Math.Round(peakCpu, 1),
            PeakRam = Math.Round(peakRam, 1),
            DominantBottleneck = dominant,
            TotalSnapshotsRecorded = snapshots.Count,
            HealthInsight = insight
        };
    }

    #endregion

    #region Append-Only Audit Logs

    public static void InsertAuditLog(
        string module,
        string action,
        string? targetSanitized,
        string outcome,
        string privilegeMode = "Standard",
        string? correlationId = null,
        string? errorCode = null,
        string? detailsJson = null)
    {
        ExecuteWithConnection(connection =>
        {
            InsertAuditLog(connection, module, action, targetSanitized, outcome, privilegeMode, correlationId, errorCode, detailsJson);
        });
    }

    public static void InsertAuditLog(
        SqliteConnection connection,
        string module,
        string action,
        string? targetSanitized,
        string outcome,
        string privilegeMode = "Standard",
        string? correlationId = null,
        string? errorCode = null,
        string? detailsJson = null)
    {
        using var cmd = new SqliteCommand(@"
            INSERT INTO audit_logs (
                timestamp_utc, correlation_id, module, action,
                target_sanitized, privilege_mode, outcome, error_code, details_json
            ) VALUES (
                $ts, $cid, $module, $action,
                $target, $priv, $outcome, $err, $details
            );", connection);

        cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$cid", (object?)correlationId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$module", module);
        cmd.Parameters.AddWithValue("$action", action);
        cmd.Parameters.AddWithValue("$target", (object?)targetSanitized ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$priv", string.IsNullOrWhiteSpace(privilegeMode) ? "Standard" : privilegeMode);
        cmd.Parameters.AddWithValue("$outcome", outcome);
        cmd.Parameters.AddWithValue("$err", (object?)errorCode ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$details", (object?)detailsJson ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public static List<AuditLogRecord> GetRecentAuditLogs(int limit = 100)
    {
        return ExecuteWithConnection(connection => GetRecentAuditLogs(connection, limit), new List<AuditLogRecord>());
    }

    public static List<AuditLogRecord> GetRecentAuditLogs(SqliteConnection connection, int limit = 100)
    {
        var results = new List<AuditLogRecord>();
        using var cmd = new SqliteCommand(@"
            SELECT id, timestamp_utc, correlation_id, module, action,
                   target_sanitized, privilege_mode, outcome, error_code, details_json
            FROM audit_logs
            ORDER BY id DESC
            LIMIT $limit;", connection);
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 1000));
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new AuditLogRecord(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9)
            ));
        }
        return results;
    }

    #endregion

    public static long GetLogCount()
    {
        return ExecuteWithConnection(connection =>
        {
            using var cmd = new SqliteCommand("SELECT COUNT(*) FROM Logs;", connection);
            var result = cmd.ExecuteScalar();
            return result is long l ? l : Convert.ToInt64(result ?? 0L);
        }, 0L);
    }

    public static void SaveSpeedTestHistory(WinCarePro.Models.NetworkSpeedTestResult result)
    {
        if (result == null) return;
        ExecuteWithConnection(connection =>
        {
            using var cmd = new SqliteCommand(@"
                INSERT INTO speed_test_history (timestamp_utc, ping_ms, jitter_ms, download_mbps, upload_mbps, server_name, isp_name)
                VALUES ($ts, $ping, $jitter, $dl, $ul, $server, $isp);", connection);
            cmd.Parameters.AddWithValue("$ts", result.Timestamp.ToUniversalTime().ToString("O"));
            cmd.Parameters.AddWithValue("$ping", result.PingMs);
            cmd.Parameters.AddWithValue("$jitter", result.JitterMs);
            cmd.Parameters.AddWithValue("$dl", result.DownloadMbps);
            cmd.Parameters.AddWithValue("$ul", result.UploadMbps);
            cmd.Parameters.AddWithValue("$server", result.ServerName ?? "Unknown");
            cmd.Parameters.AddWithValue("$isp", result.IspName ?? "Unknown");
            cmd.ExecuteNonQuery();
        });
    }

    public static List<WinCarePro.Models.NetworkSpeedTestResult> GetSpeedTestHistory(int limit = 20)
    {
        var list = new List<WinCarePro.Models.NetworkSpeedTestResult>();
        ExecuteWithConnection(connection =>
        {
            using var cmd = new SqliteCommand(@"
                SELECT id, timestamp_utc, ping_ms, jitter_ms, download_mbps, upload_mbps, server_name, isp_name
                FROM speed_test_history
                ORDER BY id DESC
                LIMIT $limit;", connection);
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                DateTime ts = DateTime.Now;
                if (DateTime.TryParse(reader.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind, out var parsed))
                {
                    ts = parsed.ToLocalTime();
                }
                list.Add(new WinCarePro.Models.NetworkSpeedTestResult
                {
                    Id = reader.GetInt64(0),
                    Timestamp = ts,
                    PingMs = reader.GetDouble(2),
                    JitterMs = reader.GetDouble(3),
                    DownloadMbps = reader.GetDouble(4),
                    UploadMbps = reader.GetDouble(5),
                    ServerName = reader.GetString(6),
                    IspName = reader.GetString(7)
                });
            }
        });
        return list;
    }

    #region Database Lifecycle & Graceful Shutdown

    public static void ShutdownDatabase()
    {
        lock (DbLock)
        {
            try
            {
                using var connection = new SqliteConnection(ConnectionString);
                connection.Open();
                using var cmd = new SqliteCommand("PRAGMA wal_checkpoint(TRUNCATE);", connection);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("DbManager.ShutdownDatabase.Checkpoint", ex);
            }
            finally
            {
                try
                {
                    SqliteConnection.ClearAllPools();
                }
                catch (Exception ex)
                {
                    Infrastructure.Logging.CrashLogger.LogException("DbManager.ShutdownDatabase.ClearAllPools", ex);
                }
            }
        }
    }

    #endregion

    #endregion
}
