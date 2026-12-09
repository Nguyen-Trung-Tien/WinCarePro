using System;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using WinCarePro.Database;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;
using WinCarePro.Services.Implementations;
using Xunit;

namespace WinCarePro.Tests;

[Collection("Database Tests")]
public class Phase1FoundationTests
{
    [Fact]
    public void CrashLogger_BeginScope_TracksAndRestoresCorrelationId()
    {
        Assert.Null(CrashLogger.CurrentCorrelationId);

        using (CrashLogger.BeginScope("req-outer-123"))
        {
            Assert.Equal("req-outer-123", CrashLogger.CurrentCorrelationId);

            using (CrashLogger.BeginScope("req-inner-456"))
            {
                Assert.Equal("req-inner-456", CrashLogger.CurrentCorrelationId);
            }

            Assert.Equal("req-outer-123", CrashLogger.CurrentCorrelationId);
        }

        Assert.Null(CrashLogger.CurrentCorrelationId);
    }

    [Fact]
    public void CrashLogger_Sanitize_RedactsSensitiveValues()
    {
        string raw = @"User C:\Users\Alice\secret.txt failed with password=MySecret123; token=abcxyz; email=alice@example.com";
        string sanitized = CrashLogger.Sanitize(raw);

        Assert.DoesNotContain("Alice", sanitized);
        Assert.DoesNotContain("MySecret123", sanitized);
        Assert.DoesNotContain("abcxyz", sanitized);
        Assert.DoesNotContain("alice@example.com", sanitized);
        Assert.Contains("***REDACTED***", sanitized);
    }

    [Fact]
    public void SettingsProfile_ValidateAndNormalize_ClampsOutOfRangeValues()
    {
        var profile = new SettingsProfile
        {
            SchemaVersion = 0,
            Theme = "   ",
            LanguageIndex = 99,
            TransparencyLevel = 250.0,
            ConfirmationAlertsLevel = -5.0,
            NotificationThreshold = 0.0
        };

        profile.ValidateAndNormalize();

        Assert.Equal(SettingsProfile.CurrentSchemaVersion, profile.SchemaVersion);
        Assert.Equal("Dark", profile.Theme);
        Assert.Equal(0, profile.LanguageIndex);
        Assert.Equal(100.0, profile.TransparencyLevel);
        Assert.Equal(0.0, profile.ConfirmationAlertsLevel);
        Assert.Equal(1.0, profile.NotificationThreshold);
    }

    [Fact]
    public void SettingsService_BackupCorruptSettings_WritesBackupFile()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"WinCarePro_SettingsTest_{Guid.NewGuid():N}");
        try
        {
            string corruptPayload = "{ invalid json ::: ";
            string? backupPath = SettingsService.BackupCorruptSettings(corruptPayload, tempDir);

            Assert.NotNull(backupPath);
            Assert.True(File.Exists(backupPath));
            Assert.Equal(corruptPayload, File.ReadAllText(backupPath!));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void DbManager_InitializeDatabase_IsIdempotentAndConfiguresWal()
    {
        // Idempotent consecutive initialization
        DbManager.InitializeDatabase();
        DbManager.InitializeDatabase();

        using var conn = DbManager.CreateAndOpenConnection();

        using var jmCmd = new SqliteCommand("PRAGMA journal_mode;", conn);
        string journalMode = jmCmd.ExecuteScalar()?.ToString() ?? string.Empty;

        using var fkCmd = new SqliteCommand("PRAGMA foreign_keys;", conn);
        long foreignKeys = Convert.ToInt64(fkCmd.ExecuteScalar() ?? 0L);

        using var btCmd = new SqliteCommand("PRAGMA busy_timeout;", conn);
        long busyTimeout = Convert.ToInt64(btCmd.ExecuteScalar() ?? 0L);

        Assert.Equal("wal", journalMode, ignoreCase: true);
        Assert.Equal(1L, foreignKeys);
        Assert.Equal(5000L, busyTimeout);
    }

    [Fact]
    public void DbManager_ApplyMigrations_CreatesPreMigrationBackup_WhenUpgradingVersion()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"WinCarePro_MigTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string tempDbPath = Path.Combine(tempDir, "test_wincare.db");

        try
        {
            using (var conn = new SqliteConnection($"Data Source={tempDbPath}"))
            {
                conn.Open();
                using (var setupCmd = new SqliteCommand(@"
                    PRAGMA journal_mode=WAL;
                    CREATE TABLE IF NOT EXISTS Users (Id INTEGER PRIMARY KEY AUTOINCREMENT, Username TEXT NOT NULL, Settings TEXT, CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP);
                    CREATE TABLE IF NOT EXISTS Logs (Id INTEGER PRIMARY KEY AUTOINCREMENT, Action TEXT NOT NULL, Module TEXT NOT NULL, Status TEXT NOT NULL, CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP);
                    CREATE TABLE IF NOT EXISTS StateSnapshots (Id INTEGER PRIMARY KEY AUTOINCREMENT, Category TEXT NOT NULL, KeyName TEXT NOT NULL, OriginalValue TEXT, NewValue TEXT, CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP);
                    PRAGMA user_version = 1;
                ", conn))
                {
                    setupCmd.ExecuteNonQuery();
                }

                DbManager.ApplyMigrations(conn);
                // Consecutive second call must be idempotent
                DbManager.ApplyMigrations(conn);

                using var verCmd = new SqliteCommand("PRAGMA user_version;", conn);
                long newVersion = Convert.ToInt64(verCmd.ExecuteScalar() ?? 0L);
                Assert.Equal(4L, newVersion);

                using var migCountCmd = new SqliteCommand("SELECT COUNT(*) FROM schema_migrations WHERE Version BETWEEN 1 AND 4;", conn);
                long migCount = Convert.ToInt64(migCountCmd.ExecuteScalar() ?? 0L);
                Assert.Equal(4L, migCount);
            }

            string[] backups = Directory.GetFiles(tempDir, "test_wincare.db.pre_v1.*.bak");
            Assert.Single(backups);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void DbManager_RotatePreMigrationBackups_KeepsAtMostFiveBackups()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"WinCarePro_BackupRotTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string tempDbPath = Path.Combine(tempDir, "wincaredb.db");

        try
        {
            File.WriteAllText(tempDbPath, "db");
            for (int i = 1; i <= 7; i++)
            {
                string bak = Path.Combine(tempDir, $"wincaredb.db.pre_v3.20261209_12000{i}_000.bak");
                File.WriteAllText(bak, $"backup-{i}");
                File.SetCreationTimeUtc(bak, DateTime.UtcNow.AddMinutes(i));
            }

            DbManager.RotatePreMigrationBackups(tempDbPath, maxToKeep: 5);

            string[] remaining = Directory.GetFiles(tempDir, "wincaredb.db.pre_v*.bak");
            Assert.Equal(5, remaining.Length);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void DbManager_AuditLogs_InsertAndRead_AppendOnlyWithCorrelationId()
    {
        DbManager.InitializeDatabase();
        string testCid = $"audit-cid-{Guid.NewGuid():N}"[..16];

        using (CrashLogger.BeginScope(testCid))
        {
            DbManager.InsertAuditLog(
                module: "REGISTRY",
                action: "DeleteKey",
                targetSanitized: @"HKCU\Software\WinCareTest",
                outcome: "Success",
                privilegeMode: "Elevated",
                correlationId: CrashLogger.CurrentCorrelationId,
                detailsJson: "{\"backedUp\":true}");
        }

        var logs = DbManager.GetRecentAuditLogs(20);
        var match = logs.FirstOrDefault(l => l.CorrelationId == testCid);
        Assert.NotNull(match);
        Assert.Equal("REGISTRY", match!.Module);
        Assert.Equal("DeleteKey", match.Action);
        Assert.Equal("Elevated", match.PrivilegeMode);
        Assert.Equal("Success", match.Outcome);
    }
}
