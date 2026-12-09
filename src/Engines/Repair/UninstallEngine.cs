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
            string cmd = app.UninstallString.Trim();
            string exe = "";
            string args = "";
            
            // Robust parsing of UninstallString
            if (cmd.StartsWith("\""))
            {
                int index = cmd.IndexOf("\"", 1);
                if (index > 0)
                {
                    exe = cmd.Substring(1, index - 1).Trim();
                    args = cmd.Substring(index + 1).Trim();
                }
                else
                {
                    exe = cmd.Replace("\"", "").Trim();
                }
            }
            else
            {
                // Look for typical executable extensions to split
                string[] extensions = { ".exe", ".msi", ".bat", ".cmd" };
                bool parsed = false;
                foreach (var ext in extensions)
                {
                    int extIndex = cmd.IndexOf(ext, StringComparison.OrdinalIgnoreCase);
                    if (extIndex > 0)
                    {
                        exe = cmd.Substring(0, extIndex + ext.Length).Trim();
                        args = cmd.Substring(extIndex + ext.Length).Trim();
                        parsed = true;
                        break;
                    }
                }
                
                if (!parsed)
                {
                    // Unquoted path with spaces: attempt to resolve by checking files
                    int lastSpace = cmd.Length;
                    while (lastSpace > 0)
                    {
                        string candidate = cmd.Substring(0, lastSpace).Trim();
                        if (File.Exists(candidate))
                        {
                            exe = candidate;
                            args = cmd.Substring(lastSpace).Trim();
                            parsed = true;
                            break;
                        }
                        lastSpace = candidate.LastIndexOf(' ');
                    }
                    
                    if (!parsed)
                    {
                        // Fallback: Check if the whole string is an existing file or simple command name
                        if (File.Exists(cmd.Trim()) || !cmd.Contains(' '))
                        {
                            exe = cmd.Trim();
                            args = "";
                        }
                        else
                        {
                            int spaceIndex = cmd.IndexOf(" ");
                            if (spaceIndex > 0)
                            {
                                string firstToken = cmd.Substring(0, spaceIndex).Trim();
                                if (firstToken.Equals("msiexec", StringComparison.OrdinalIgnoreCase) || 
                                    firstToken.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
                                    File.Exists(firstToken))
                                {
                                    exe = firstToken;
                                    args = cmd.Substring(spaceIndex + 1).Trim();
                                }
                                else
                                {
                                    exe = cmd.Trim();
                                    args = "";
                                }
                            }
                            else
                            {
                                exe = cmd.Trim();
                                args = "";
                            }
                        }
                    }
                }
            }
            
            bool isSystemTool = exe.Equals("msiexec", StringComparison.OrdinalIgnoreCase) ||
                               exe.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
                               exe.StartsWith(Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase);

            if (isSystemTool)
            {
                exe = WinCarePro.Core.Helpers.ProcessRunner.ResolveSafeExecutablePath(Path.GetFileName(exe));
            }

            var argList = new List<string>();
            if (!string.IsNullOrWhiteSpace(args))
            {
                string sanitizedArgs = WinCarePro.Infrastructure.Security.InputSanitizer.Sanitize(args);
                foreach (var token in sanitizedArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    argList.Add(token);
                }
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
}
