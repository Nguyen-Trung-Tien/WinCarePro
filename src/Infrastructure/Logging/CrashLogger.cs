using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace WinCarePro.Infrastructure.Logging;

public static class CrashLogger
{
    private static readonly string LogDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinCarePro", "Logs"
    );

    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private static readonly AsyncLocal<string?> _correlationId = new();

    public static string? CurrentCorrelationId => _correlationId.Value;

    public static IDisposable BeginScope(string? correlationId = null)
    {
        string? previous = _correlationId.Value;
        _correlationId.Value = string.IsNullOrWhiteSpace(correlationId)
            ? Guid.NewGuid().ToString("N")[..12]
            : correlationId.Trim();
        return new CorrelationScope(previous);
    }

    private sealed class CorrelationScope(string? previous) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _correlationId.Value = previous;
        }
    }

    // Regex to redact sensitive patterns (e.g. usernames, passwords, API tokens, file paths, JWTs)
    private static readonly Regex PasswordRegex = new(@"(?:""password""\s*:\s*""[^""]+""|password\s*[:=]\s*[^;\s&]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TokenRegex = new(@"(?:""(?:bearer|token|secret)""\s*:\s*""[^""]+""|(bearer|token|secret)\s*[:=]\s*[^;\s&]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ApiKeyRegex = new(@"(api[_\-]?key|apikey|x-api-key)\s*[:=]\s*[^;\s&]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex JwtRegex = new(@"eyJ[a-zA-Z0-9_\-]{10,}\.[a-zA-Z0-9_\-]{10,}\.[a-zA-Z0-9_\-]+", RegexOptions.Compiled);
    private static readonly Regex UserPathRegex = new(@"(C:\\Users\\|/home/)[^\\\s/]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new(@"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}", RegexOptions.Compiled);

    public static void LogException(string context, Exception ex) =>
        LogException(context, ex, null);

    public static void LogException(string context, Exception ex, string? correlationId)
    {
        string? cid = string.IsNullOrWhiteSpace(correlationId) ? _correlationId.Value : correlationId.Trim();
        string cidTag = string.IsNullOrEmpty(cid) ? "" : $" [cid:{cid}]";
        string sanitizedMessage = Sanitize(ex.ToString());
        string logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [ERROR]{cidTag} [{context}]\n{sanitizedMessage}\n{new string('-', 60)}\n";
        WriteRotatingLogLine("crash_log.txt", logEntry);
    }

    public static void LogMessage(string category, string message) =>
        LogMessage(category, message, null);

    public static void LogMessage(string category, string message, string? correlationId)
    {
        string? cid = string.IsNullOrWhiteSpace(correlationId) ? _correlationId.Value : correlationId.Trim();
        string cidTag = string.IsNullOrEmpty(cid) ? "" : $" [cid:{cid}]";
        string sanitizedMessage = Sanitize(message);
        string logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [INFO]{cidTag} [{category}] {sanitizedMessage}\n";
        WriteRotatingLogLine("app.log", logEntry);
    }

    private static void WriteRotatingLogLine(string fileName, string logEntry)
    {
        try
        {
            EnsureDirectoryExists();
            string filePath = Path.Combine(LogDir, fileName);

            if (!FileLock.Wait(2000)) return;
            try
            {
                const long MaxLogSize = 5 * 1024 * 1024;
                try
                {
                    if (File.Exists(filePath) && new FileInfo(filePath).Length > MaxLogSize)
                    {
                        string oldPath = filePath + ".old";
                        File.Move(filePath, oldPath, true);
                    }
                }
                catch (Exception rotEx)
                {
                    System.Diagnostics.Debug.WriteLine($"[CrashLogger] Log rotation skipped: {rotEx.Message}");
                }

                File.AppendAllText(filePath, logEntry);
            }
            finally
            {
                FileLock.Release();
            }
        }
        catch (Exception writeEx)
        {
            System.Diagnostics.Debug.WriteLine($"[CrashLogger] Failed to write log ({fileName}): {writeEx.Message}");
        }
    }

    public static string Sanitize(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        string result = PasswordRegex.Replace(input, "password=***REDACTED***");
        result = TokenRegex.Replace(result, m =>
        {
            string key = m.Groups[1].Success && !string.IsNullOrEmpty(m.Groups[1].Value) ? m.Groups[1].Value : "token";
            return $"{key}=***REDACTED***";
        });
        result = ApiKeyRegex.Replace(result, "$1=***REDACTED***");
        result = JwtRegex.Replace(result, "***REDACTED***");
        result = UserPathRegex.Replace(result, "$1***REDACTED***");
        result = EmailRegex.Replace(result, "***REDACTED_EMAIL***");
        return result;
    }

    private static void EnsureDirectoryExists()
    {
        if (!Directory.Exists(LogDir))
        {
            Directory.CreateDirectory(LogDir);
        }
    }
}
