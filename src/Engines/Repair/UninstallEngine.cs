using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Concurrency;
using WinCarePro.Core.Models;
using WinCarePro.Models;

namespace WinCarePro.Engines;

public partial class UninstallEngine
{
    public event Action<string>? OutputReceived;
    public event Action<int>? ProgressChanged;
    
    private void Log(string msg) => OutputReceived?.Invoke($"[{DateTime.Now:HH:mm:ss}] {msg}");

    public async Task<OperationResult<bool>> RunStandardUninstallerWithResultAsync(InstalledAppInfo app, CancellationToken cancellationToken = default)
    {
        using var lease = await SystemMaintenanceMutex.Instance.TryAcquireAsync("AppUninstaller", cancellationToken).ConfigureAwait(false);
        if (lease == null)
        {
            Log($"Maintenance conflict ({ErrorCodes.ConflictMaintenanceBusy}): {SystemMaintenanceMutex.Instance.ActiveOperation} is currently running.");
            return OperationResult<bool>.Fail(
                $"Another maintenance task ({SystemMaintenanceMutex.Instance.ActiveOperation}) is currently running.",
                ErrorCodes.ConflictMaintenanceBusy,
                ErrorCodes.ToI18nKey(ErrorCodes.ConflictMaintenanceBusy));
        }

        bool ok = await RunStandardUninstallerCoreAsync(app, cancellationToken).ConfigureAwait(false);
        return ok
            ? OperationResult<bool>.Ok(true)
            : OperationResult<bool>.Fail("Uninstaller returned non-zero exit code.", ErrorCodes.InternalUnexpected);
    }

    public async Task<bool> RunStandardUninstallerAsync(InstalledAppInfo app, CancellationToken cancellationToken = default)
    {
        using var lease = await SystemMaintenanceMutex.Instance.TryAcquireAsync("AppUninstaller", cancellationToken).ConfigureAwait(false);
        if (lease == null)
        {
            Log($"Maintenance conflict ({ErrorCodes.ConflictMaintenanceBusy}): {SystemMaintenanceMutex.Instance.ActiveOperation} is currently running.");
            return false;
        }

        return await RunStandardUninstallerCoreAsync(app, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> RunStandardUninstallerCoreAsync(InstalledAppInfo app, CancellationToken cancellationToken = default)
    {
        if (app.IsStoreApp)
        {
            return await UninstallStoreAppAsync(app.UninstallString);
        }

        Log($"Launching standard uninstaller for: {app.DisplayName}");
        ProgressChanged?.Invoke(25);
        try
        {
            var (exe, argList) = ParseUninstallCommand(app.UninstallString);

            if (string.IsNullOrWhiteSpace(exe))
            {
                return false;
            }

            bool isSystemTool = exe.Equals("msiexec", StringComparison.OrdinalIgnoreCase) ||
                               exe.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
                               exe.StartsWith(Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase);

            if (isSystemTool)
            {
                exe = WinCarePro.Core.Helpers.ProcessRunner.ResolveSafeExecutablePath(Path.GetFileName(exe));
            }

            ProgressChanged?.Invoke(50);
            Log("Standard uninstaller launched. Please follow the prompt/UI instruction to finish uninstallation.");
            var procResult = await WinCarePro.Core.Helpers.ProcessRunner.RunElevatedAsync(
                exe,
                argList,
                TimeSpan.FromMinutes(10),
                cancellationToken);

            Log($"Standard uninstaller exited. Exit Code: {procResult.ExitCode}");
            WinCarePro.Database.DbManager.InsertAuditLog(
                "AppUninstaller",
                "RunStandardUninstaller",
                WinCarePro.Infrastructure.Logging.CrashLogger.Sanitize(app.DisplayName),
                procResult.Success ? "SUCCESS" : "FAILED",
                privilegeMode: "Elevated",
                errorCode: procResult.ErrorCode,
                correlationId: WinCarePro.Infrastructure.Logging.CrashLogger.CurrentCorrelationId,
                detailsJson: $"{{\"exitCode\":{procResult.ExitCode}}}");
            ProgressChanged?.Invoke(100);
            return procResult.Success;
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallEngine.RunStandardUninstaller", ex);
            Log($"Error launching standard uninstaller: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Parses a Windows registry UninstallString into an executable path and argument list,
    /// preserving quoted paths and quoted arguments containing spaces.
    /// </summary>
    public static (string Executable, IReadOnlyList<string> Arguments) ParseUninstallCommand(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
            return (string.Empty, Array.Empty<string>());

        string cmd = commandLine.Trim();
        string exe = string.Empty;
        string args = string.Empty;

        if (cmd.StartsWith('"'))
        {
            int endQuote = cmd.IndexOf('"', 1);
            if (endQuote > 0)
            {
                exe = cmd[1..endQuote].Trim();
                args = cmd[(endQuote + 1)..].Trim();
            }
            else
            {
                exe = cmd.Replace("\"", string.Empty).Trim();
            }
        }
        else
        {
            string[] extensions = { ".exe", ".msi", ".bat", ".cmd" };
            bool parsed = false;
            foreach (var ext in extensions)
            {
                int searchStart = 0;
                while (searchStart < cmd.Length)
                {
                    int extIndex = cmd.IndexOf(ext, searchStart, StringComparison.OrdinalIgnoreCase);
                    if (extIndex <= 0) break;

                    int afterExt = extIndex + ext.Length;
                    if (afterExt == cmd.Length || char.IsWhiteSpace(cmd[afterExt]))
                    {
                        exe = cmd[..afterExt].Trim();
                        args = cmd[afterExt..].Trim();
                        parsed = true;
                        break;
                    }
                    searchStart = afterExt;
                }
                if (parsed) break;
            }

            if (!parsed)
            {
                int lastSpace = cmd.Length;
                while (lastSpace > 0)
                {
                    string candidate = cmd[..lastSpace].Trim();
                    if (File.Exists(candidate))
                    {
                        exe = candidate;
                        args = cmd[lastSpace..].Trim();
                        parsed = true;
                        break;
                    }
                    lastSpace = candidate.LastIndexOf(' ');
                }
            }

            if (!parsed)
            {
                int spaceIndex = cmd.IndexOf(' ');
                if (spaceIndex > 0)
                {
                    string firstToken = cmd[..spaceIndex].Trim();
                    if (firstToken.Equals("msiexec", StringComparison.OrdinalIgnoreCase) ||
                        firstToken.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
                        File.Exists(firstToken))
                    {
                        exe = firstToken;
                        args = cmd[(spaceIndex + 1)..].Trim();
                    }
                    else
                    {
                        exe = cmd;
                    }
                }
                else
                {
                    exe = cmd;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(args))
            return (exe, Array.Empty<string>());

        var rawTokens = SplitCommandLineArgs(args);
        var sanitizedTokens = new List<string>(rawTokens.Count);
        foreach (var token in rawTokens)
        {
            string clean = WinCarePro.Infrastructure.Security.InputSanitizer.Sanitize(token);
            if (!string.IsNullOrWhiteSpace(clean))
            {
                sanitizedTokens.Add(clean);
            }
        }
        return (exe, sanitizedTokens);
    }

    private static List<string> SplitCommandLineArgs(string args)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(args)) return result;

        var current = new System.Text.StringBuilder();
        bool inQuotes = false;

        foreach (char c in args)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(c);
            }
        }

        if (current.Length > 0)
        {
            result.Add(current.ToString());
        }

        return result;
    }
}
