using System;
using System.Buffers;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WinCarePro.Core.Helpers;

public class ProcessResult
{
    public int ExitCode { get; set; }
    public string Output { get; set; } = "";
    public string Error { get; set; } = "";
    public string? ErrorCode { get; set; }
    public bool TimedOut { get; set; }
    public bool Success => ExitCode == 0 && !TimedOut;
}

public static class ProcessRunner
{
    /// <summary>
    /// Checks if the current application process is running with elevated Administrator privileges.
    /// </summary>
    public static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Executes a system process with elevated Administrator privileges (triggers UAC elevation prompt if not already admin).
    /// </summary>
    public static async Task<ProcessResult> RunElevatedAsync(
        string fileName,
        System.Collections.Generic.IEnumerable<string> argumentList,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var result = new ProcessResult();
        string resolvedPath = ResolveSafeExecutablePath(fileName);

        var psi = new ProcessStartInfo
        {
            FileName = resolvedPath,
            UseShellExecute = true,
            Verb = "runas",
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        foreach (var arg in argumentList)
        {
            psi.ArgumentList.Add(arg);
        }

        try
        {
            using var process = Process.Start(psi);
            if (process == null)
            {
                result.ExitCode = -1;
                result.Error = "Failed to launch elevated process.";
                return result;
            }

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(timeout);

            try
            {
                await process.WaitForExitAsync(linkedCts.Token);
                result.ExitCode = process.ExitCode;
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); }
                catch (Exception killEx) when (killEx is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    // Process already exited or cannot be terminated
                }
                if (cancellationToken.IsCancellationRequested) throw;
                result.TimedOut = true;
                result.ExitCode = -1;
                result.ErrorCode = Models.ErrorCodes.NetTimeout;
                result.Error = "Elevated process execution timed out.";
            }
        }
        catch (System.ComponentModel.Win32Exception w32Ex) when (w32Ex.NativeErrorCode == 1223)
        {
            // ERROR_CANCELLED (User cancelled the UAC prompt)
            result.ExitCode = 1223;
            result.ErrorCode = Models.ErrorCodes.OsPermUacCancelled;
            result.Error = Models.ErrorCodes.ToI18nKey(Models.ErrorCodes.OsPermUacCancelled);
        }
        catch (Exception ex)
        {
            result.ExitCode = -1;
            result.Error = ex.Message;
        }

        return result;
    }

    /// <summary>
    /// Resolves common Windows system executables to their canonical, fully qualified paths
    /// in System32 / Windows directory to prevent DLL/EXE search-order and PATH hijacking.
    /// </summary>
    public static string ResolveSafeExecutablePath(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return fileName;
        if (Path.IsPathRooted(fileName)) return fileName;

        string baseName = fileName.Trim();
        string systemDir = Environment.SystemDirectory;
        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        if (baseName.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase) || baseName.Equals("powershell", StringComparison.OrdinalIgnoreCase))
        {
            string psPath = Path.Combine(systemDir, @"WindowsPowerShell\v1.0\powershell.exe");
            if (File.Exists(psPath)) return psPath;
        }

        if (baseName.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) || baseName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
        {
            string expPath = Path.Combine(winDir, "explorer.exe");
            if (File.Exists(expPath)) return expPath;
        }

        string exeName = baseName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || baseName.EndsWith(".msc", StringComparison.OrdinalIgnoreCase)
            ? baseName
            : baseName + ".exe";

        string candidate = Path.Combine(systemDir, exeName);
        if (File.Exists(candidate))
        {
            return candidate;
        }

        string winCandidate = Path.Combine(winDir, exeName);
        if (File.Exists(winCandidate))
        {
            return winCandidate;
        }

        return fileName;
    }

    /// <summary>
    /// Executes a system process asynchronously with structured arguments (safe against command injection).
    /// </summary>
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        System.Collections.Generic.IEnumerable<string> argumentList,
        TimeSpan timeout,
        string? workingDirectory = null,
        Action<string>? onOutput = null,
        Action<string>? onError = null,
        CancellationToken cancellationToken = default)
    {
        var result = new ProcessResult();
        var outputBuilder = new StringBuilder();
        var errorBuilder = new StringBuilder();

        Encoding encoding = Encoding.UTF8;
        try
        {
            encoding = Encoding.GetEncoding(Console.OutputEncoding.CodePage);
        }
        catch
        {
            encoding = Encoding.UTF8;
        }

        var psi = new ProcessStartInfo
        {
            FileName = ResolveSafeExecutablePath(fileName),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = encoding,
            StandardErrorEncoding = encoding,
            CreateNoWindow = true,
            WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory) ? Environment.SystemDirectory : workingDirectory
        };

        if (argumentList != null)
        {
            foreach (var arg in argumentList)
            {
                psi.ArgumentList.Add(arg);
            }
        }

        using var process = new Process { StartInfo = psi };
        return await ExecuteProcessCoreAsync(process, timeout, outputBuilder, errorBuilder, onOutput, onError, cancellationToken);
    }

    /// <summary>
    /// Executes a system process asynchronously with strict timeout and output capturing.
    /// </summary>
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan timeout,
        string? workingDirectory = null,
        Action<string>? onOutput = null,
        Action<string>? onError = null,
        CancellationToken cancellationToken = default)
    {
        var outputBuilder = new StringBuilder();
        var errorBuilder = new StringBuilder();

        Encoding encoding = Encoding.UTF8;
        try
        {
            encoding = Encoding.GetEncoding(Console.OutputEncoding.CodePage);
        }
        catch
        {
            encoding = Encoding.UTF8;
        }

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ResolveSafeExecutablePath(fileName),
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = encoding,
                StandardErrorEncoding = encoding,
                CreateNoWindow = true,
                WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory) ? Environment.SystemDirectory : workingDirectory
            }
        };

        return await ExecuteProcessCoreAsync(process, timeout, outputBuilder, errorBuilder, onOutput, onError, cancellationToken);
    }

    private static async Task<ProcessResult> ExecuteProcessCoreAsync(
        Process process,
        TimeSpan timeout,
        StringBuilder outputBuilder,
        StringBuilder errorBuilder,
        Action<string>? onOutput,
        Action<string>? onError,
        CancellationToken cancellationToken)
    {
        var result = new ProcessResult();

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!process.Start())
            {
                result.ExitCode = -1;
                result.Error = "Failed to start process.";
                return result;
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);

            var outputTask = ReadStreamAsync(process.StandardOutput, outputBuilder, onOutput, cts.Token);
            var errorTask = ReadStreamAsync(process.StandardError, errorBuilder, onError, cts.Token);

            try
            {
                await process.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    try { process.Kill(true); process.WaitForExit(1000); }
                    catch (Exception killEx) when (killEx is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                    {
                        // Process already exited
                    }
                    throw;
                }

                // If cancelled because of timeout
                result.TimedOut = true;
                try
                {
                    process.Kill(true);
                    process.WaitForExit(1000);
                }
                catch (Exception killEx) when (killEx is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    // Process already exited during timeout cleanup
                }
                result.ExitCode = -1;
                result.Error = "Process execution timed out.";
            }

            if (!result.TimedOut)
            {
                result.ExitCode = process.ExitCode;

                // Allow stream readers to read the final buffered output to EOF
                var streamReadTasks = Task.WhenAll(outputTask, errorTask);
                if (await Task.WhenAny(streamReadTasks, Task.Delay(2000)) != streamReadTasks)
                {
                    try { cts.Cancel(); }
                    catch (ObjectDisposedException) { /* Token source already disposed */ }
                }
            }
            else
            {
                try { cts.Cancel(); }
                catch (ObjectDisposedException) { /* Token source already disposed */ }
                await Task.WhenAll(
                    Task.WhenAny(outputTask, Task.Delay(500)),
                    Task.WhenAny(errorTask, Task.Delay(500))
                );
            }
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                    process.WaitForExit(1000);
                }
            }
            catch (Exception killEx) when (killEx is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                // Process already exited during cancellation
            }
            throw;
        }
        catch (Exception ex)
        {
            result.ExitCode = -1;
            result.Error = ex.Message;
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                    process.WaitForExit(1000);
                }
            }
            catch (Exception killEx) when (killEx is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                // Process already exited during error cleanup
            }
        }

        result.Output = outputBuilder.ToString();
        string capturedErr = errorBuilder.ToString();
        if (!string.IsNullOrWhiteSpace(capturedErr))
        {
            result.Error = string.IsNullOrWhiteSpace(result.Error)
                ? capturedErr
                : $"{result.Error}{Environment.NewLine}{capturedErr}";
        }
        return result;
    }

    /// <summary>
    /// Fast helper to execute short-lived commands with structured arguments without throwing exceptions on non-zero exit code.
    /// </summary>
    public static Task<ProcessResult> RunHiddenAsync(
        string fileName,
        System.Collections.Generic.IEnumerable<string> argumentList,
        int timeoutSeconds = 5,
        CancellationToken cancellationToken = default)
    {
        return RunAsync(fileName, argumentList, TimeSpan.FromSeconds(timeoutSeconds), null, null, null, cancellationToken);
    }

    /// <summary>
    /// Fast helper to execute short-lived commands without throwing exceptions on non-zero exit code.
    /// </summary>
    public static Task<ProcessResult> RunHiddenAsync(
        string fileName,
        string arguments,
        int timeoutSeconds = 5,
        CancellationToken cancellationToken = default)
    {
        return RunAsync(fileName, arguments, TimeSpan.FromSeconds(timeoutSeconds), null, null, null, cancellationToken);
    }

    private static async Task ReadStreamAsync(
        StreamReader reader,
        StringBuilder fullBuilder,
        Action<string>? onLine,
        CancellationToken cancellationToken)
    {
        char[] rentedBuffer = ArrayPool<char>.Shared.Rent(2048);
        var currentLine = new StringBuilder();

        try
        {
            int read;
            while ((read = await reader.ReadAsync(rentedBuffer.AsMemory(0, 2048), cancellationToken)) > 0)
            {
                for (int i = 0; i < read; i++)
                {
                    char c = rentedBuffer[i];
                    fullBuilder.Append(c);

                    if (c == '\r' || c == '\n')
                    {
                        if (currentLine.Length > 0)
                        {
                            string line = currentLine.ToString().Trim();
                            if (!string.IsNullOrWhiteSpace(line))
                            {
                                onLine?.Invoke(line);
                            }
                            currentLine.Clear();
                        }
                    }
                    else
                    {
                        currentLine.Append(c);
                    }
                }
            }

            if (currentLine.Length > 0)
            {
                string line = currentLine.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(line))
                {
                    onLine?.Invoke(line);
                }
            }
        }
        catch (OperationCanceledException) { /* Expected cancellation */ }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error reading process stream: {ex.Message}");
        }
        finally
        {
            ArrayPool<char>.Shared.Return(rentedBuffer);
        }
    }

    /// <summary>
    /// Escapes command line arguments safely to prevent command injection risks.
    /// Strips dangerous shell metacharacters that enable command chaining or injection.
    /// </summary>
    public static string SanitizeArgument(string argument)
    {
        if (string.IsNullOrEmpty(argument))
            return "\"\"";

        // Remove dangerous command chaining and shell injection characters
        string sanitized = argument
            .Replace("\r", "").Replace("\n", "")
            .Replace("|", "").Replace("&", "")
            .Replace(";", "").Replace("`", "")
            .Replace("$(", "").Replace("${", "")
            .Replace("<", "").Replace(">", "");
        
        // Wrap in quotes if contains whitespace or special chars
        if (sanitized.Contains(' ') || sanitized.Contains('\t') || sanitized.Contains('\"'))
        {
            sanitized = "\"" + sanitized.Replace("\"", "\\\"") + "\"";
        }

        return sanitized;
    }

    /// <summary>
    /// Validates that a service name contains only safe alphanumeric characters and underscores.
    /// Returns true if the name is safe, false if it contains potential injection characters.
    /// </summary>
    public static bool IsValidServiceName(string serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName)) return false;
        return System.Text.RegularExpressions.Regex.IsMatch(serviceName, @"^[a-zA-Z0-9_\-\.]+$");
    }

    /// <summary>
    /// Safely opens Windows File Explorer targeting the specified directory or selecting the specified file.
    /// Guarantees ArgumentList isolation and prevents .NET ArgumentList InvalidOperationExceptions.
    /// </summary>
    public static bool OpenInExplorer(string path, bool selectFile = false)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            if (!Infrastructure.Security.InputSanitizer.IsValidLocalPath(path))
            {
                Infrastructure.Logging.CrashLogger.LogMessage("ProcessRunner.Warning", $"OpenInExplorer blocked invalid path: {path}");
                return false;
            }

            string explorerPath = ResolveSafeExecutablePath("explorer.exe") ?? "explorer.exe";
            var psi = new ProcessStartInfo
            {
                FileName = explorerPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Environment.SystemDirectory
            };

            if (selectFile)
            {
                psi.ArgumentList.Add($"/select,{path}");
            }
            else
            {
                psi.ArgumentList.Add(path);
            }

            using var proc = Process.Start(psi);
            return proc != null;
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("ProcessRunner.OpenInExplorer", ex);
            return false;
        }
    }
}

