using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WinCarePro.Services.Implementations;

public class AuditLogService
{
    private readonly string _logFilePath;
    private readonly SemaphoreSlim _logSemaphore = new(1, 1);

    public AuditLogService()
    {
        string logsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WinCarePro",
            "Logs"
        );

        try
        {
            if (!Directory.Exists(logsDir))
            {
                Directory.CreateDirectory(logsDir);
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("AuditLogService.ctor", ex);
        }

        _logFilePath = Path.Combine(logsDir, "audit.log");
    }

    private static string SanitizeForLog(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        return input.Replace("\r", " ").Replace("\n", " ").Trim();
    }

    private void EnsureLogRotation()
    {
        try
        {
            if (File.Exists(_logFilePath))
            {
                var fileInfo = new FileInfo(_logFilePath);
                // Rotate if log exceeds 10MB
                if (fileInfo.Length > 10 * 1024 * 1024)
                {
                    string oldPath = _logFilePath + ".old";
                    if (File.Exists(oldPath) && Core.Helpers.SafePathGuard.IsSafeToDelete(oldPath))
                    {
                        File.Delete(oldPath);
                    }
                    File.Move(_logFilePath, oldPath);
                }
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("AuditLogService.RotateLogIfNeeded", ex);
        }
    }

    public void LogAction(string category, string actionName, string target, string result, string details = "")
    {
        try
        {
            string cat = SanitizeForLog(category).ToUpperInvariant();
            string act = SanitizeForLog(actionName);
            string tgt = SanitizeForLog(target);
            string res = SanitizeForLog(result);
            string det = SanitizeForLog(details);

            string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{cat}] Action: {act} | Target: {tgt} | Result: {res} | Details: {det}";
            
            if (!_logSemaphore.Wait(2000))
            {
                System.Diagnostics.Debug.WriteLine($"[AuditLogService] Timeout acquiring semaphore for {act}");
                return;
            }
            try
            {
                EnsureLogRotation();
                File.AppendAllText(_logFilePath, entry + Environment.NewLine);
            }
            finally
            {
                _logSemaphore.Release();
            }

            PersistAuditRecord(cat, act, tgt, res, det);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AuditLogService] LogAction error: {ex.Message}");
        }
    }

    public async Task LogActionAsync(string category, string actionName, string target, string result, string details = "")
    {
        try
        {
            string cat = SanitizeForLog(category).ToUpperInvariant();
            string act = SanitizeForLog(actionName);
            string tgt = SanitizeForLog(target);
            string res = SanitizeForLog(result);
            string det = SanitizeForLog(details);

            string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{cat}] Action: {act} | Target: {tgt} | Result: {res} | Details: {det}";
            
            byte[] encodedText = Encoding.UTF8.GetBytes(entry + Environment.NewLine);
            if (!await _logSemaphore.WaitAsync(2000))
            {
                System.Diagnostics.Debug.WriteLine($"[AuditLogService] Timeout acquiring semaphore async for {act}");
                return;
            }
            try
            {
                EnsureLogRotation();
                using (var sourceStream = new FileStream(_logFilePath, FileMode.Append, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true))
                {
                    await sourceStream.WriteAsync(encodedText.AsMemory(0, encodedText.Length));
                }
            }
            finally
            {
                _logSemaphore.Release();
            }

            PersistAuditRecord(cat, act, tgt, res, det);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AuditLogService] LogActionAsync error: {ex.Message}");
        }
    }

    private static void PersistAuditRecord(string category, string actionName, string target, string result, string details)
    {
        try
        {
            string? sanitizedTarget = string.IsNullOrWhiteSpace(target)
                ? null
                : Infrastructure.Logging.CrashLogger.Sanitize(target);
            string? sanitizedDetails = string.IsNullOrWhiteSpace(details)
                ? null
                : Infrastructure.Logging.CrashLogger.Sanitize(details);

            Database.DbManager.InsertAuditLog(
                module: category,
                action: actionName,
                targetSanitized: sanitizedTarget,
                outcome: result,
                correlationId: Infrastructure.Logging.CrashLogger.CurrentCorrelationId,
                detailsJson: sanitizedDetails);
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("AuditLogService.PersistAuditRecord", ex);
        }
    }

    public static void RecordAction(string action, string module, string status)
        => Database.DbManager.LogAction(action, module, status);

    public static void RecordAudit(string module, string action, string? targetSanitized, string outcome, string privilegeMode = "Standard", string? correlationId = null, string? errorCode = null, string? detailsJson = null)
        => Database.DbManager.InsertAuditLog(module, action, targetSanitized, outcome, privilegeMode, correlationId, errorCode, detailsJson);

    public static System.Collections.Generic.List<Database.LogEntry> GetLogs(string? module = null, string? search = null)
        => Database.DbManager.GetLogs(module, search);

    public static long GetLogCount()
        => Database.DbManager.GetLogCount();

    public static void ClearAllLogs()
        => Database.DbManager.ClearAllLogs();

    public static void ClearAllReports()
        => Database.DbManager.ClearAllReports();

    public static void RunDatabaseMaintenance()
        => Database.DbManager.RunDatabaseMaintenance();

    public static void ShutdownDatabase()
        => Database.DbManager.ShutdownDatabase();
}
