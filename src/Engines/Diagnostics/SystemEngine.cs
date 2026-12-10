using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using WinCarePro.Core.Concurrency;
using WinCarePro.Core.Helpers;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Engines;

public class SystemEngine
{
    public event Action<string>? OutputReceived;
    public event Action<int>? ProgressChanged;

    private static readonly Regex PercentRegex = new(@"(\d{1,3}(?:\.\d+)?)%", RegexOptions.Compiled);

    private void Log(string message) => OutputReceived?.Invoke($"[{DateTime.Now:HH:mm:ss}] {message}");

    public static bool IsUserAnAdmin()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public async Task<OperationResult<bool>> RunSfcScanWithResultAsync(bool repair = false, CancellationToken cancellationToken = default)
    {
        using var lease = await SystemMaintenanceMutex.Instance.TryAcquireAsync("SFC", cancellationToken).ConfigureAwait(false);
        if (lease == null)
        {
            Log($"Maintenance conflict ({ErrorCodes.ConflictMaintenanceBusy}): {SystemMaintenanceMutex.Instance.ActiveOperation} is currently running.");
            return OperationResult<bool>.Fail(
                $"Another maintenance task ({SystemMaintenanceMutex.Instance.ActiveOperation}) is currently running.",
                ErrorCodes.ConflictMaintenanceBusy,
                ErrorCodes.ToI18nKey(ErrorCodes.ConflictMaintenanceBusy));
        }

        return await RunSfcScanCoreAsync(repair, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> RunSfcScanAsync(bool repair = false, CancellationToken cancellationToken = default)
    {
        var res = await RunSfcScanWithResultAsync(repair, cancellationToken).ConfigureAwait(false);
        return res.IsSuccess;
    }

    private async Task<OperationResult<bool>> RunSfcScanCoreAsync(bool repair = false, CancellationToken cancellationToken = default)
    {
        string arguments = repair ? "/scannow" : "/verifyonly";
        Log($"Starting SFC tool (sfc {arguments})...");
        var preflight = SafePreflightGuard.VerifyPrerequisites(requireAdmin: true);
        if (!preflight.CanProceed)
        {
            Log($"PREFLIGHT WARNING: {preflight.WarningMessage} {preflight.ActionSuggestion}");
        }
        else if (!IsUserAnAdmin())
        {
            Log("WARNING: System Repair Center is not running with Administrator privileges. SFC scan may require elevation.");
        }
        ProgressChanged?.Invoke(5);

        string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string sfcPath = Path.Combine(systemDir, "sfc.exe");
        if (!File.Exists(sfcPath)) sfcPath = "sfc.exe";

        using var heartbeatTimer = new System.Threading.Timer(_ =>
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                Log("SFC scan active... Verifying system files and DLL integrity.");
            }
        }, null, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(15));

        try
        {
            var result = await ProcessRunner.RunAsync(
                sfcPath,
                arguments,
                TimeSpan.FromMinutes(25),
                onOutput: line =>
                {
                    Log(line);
                    var match = PercentRegex.Match(line);
                    if (match.Success && double.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out double pct))
                    {
                        int p = (int)Math.Clamp(pct, 0, 100);
                        ProgressChanged?.Invoke(p);
                    }
                },
                onError: err => Log($"ERROR: {err}"),
                cancellationToken: cancellationToken
            );
            ProgressChanged?.Invoke(100);

            Log($"SFC finished with exit code {result.ExitCode}");
            Database.DbManager.LogAction($"SFC {arguments}", "System Repair", result.Success ? "Success" : "Issues Found");
            return result.Success
                ? OperationResult<bool>.Ok(true)
                : MapProcessFailure("SFC", result);
        }
        catch (OperationCanceledException)
        {
            Log("SFC operation was cancelled by user.");
            return OperationResult<bool>.Fail("SFC operation was cancelled.", ErrorCodes.OpCancelled, ErrorCodes.ToI18nKey(ErrorCodes.OpCancelled));
        }
        catch (Exception ex)
        {
            Log($"Failed to run SFC: {ex.Message}");
            CrashLogger.LogException("SystemEngine.RunSfcScanCoreAsync", ex);
            return OperationResult<bool>.Fail(ex.Message, ErrorCodes.InternalUnexpected, ErrorCodes.ToI18nKey(ErrorCodes.InternalUnexpected));
        }
    }

    public async Task<OperationResult<bool>> RunDismWithResultAsync(string mode, CancellationToken cancellationToken = default)
    {
        using var lease = await SystemMaintenanceMutex.Instance.TryAcquireAsync($"DISM:{mode}", cancellationToken).ConfigureAwait(false);
        if (lease == null)
        {
            Log($"Maintenance conflict ({ErrorCodes.ConflictMaintenanceBusy}): {SystemMaintenanceMutex.Instance.ActiveOperation} is currently running.");
            return OperationResult<bool>.Fail(
                $"Another maintenance task ({SystemMaintenanceMutex.Instance.ActiveOperation}) is currently running.",
                ErrorCodes.ConflictMaintenanceBusy,
                ErrorCodes.ToI18nKey(ErrorCodes.ConflictMaintenanceBusy));
        }

        return await RunDismCoreAsync(mode, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> RunDismAsync(string mode, CancellationToken cancellationToken = default)
    {
        var res = await RunDismWithResultAsync(mode, cancellationToken).ConfigureAwait(false);
        return res.IsSuccess;
    }

    private async Task<OperationResult<bool>> RunDismCoreAsync(string mode, CancellationToken cancellationToken = default)
    {
        string modeClean = (mode ?? "").ToLowerInvariant().Trim();
        string arguments = modeClean switch
        {
            "check" or "checkhealth" => "/online /cleanup-image /checkhealth",
            "scan" or "scanhealth" => "/online /cleanup-image /scanhealth",
            "restore" or "restorehealth" => "/online /cleanup-image /restorehealth",
            "clean" or "cleancomponent" or "startcomponentcleanup" or "cleanup" => "/online /cleanup-image /startcomponentcleanup",
            _ => "/online /cleanup-image /checkhealth"
        };

        Log($"Starting DISM tool (dism {arguments})...");
        var preflight = SafePreflightGuard.VerifyPrerequisites(requireAdmin: true);
        if (!preflight.CanProceed)
        {
            Log($"PREFLIGHT WARNING: {preflight.WarningMessage} {preflight.ActionSuggestion}");
        }
        else if (!IsUserAnAdmin())
        {
            Log("WARNING: System Repair Center is not running with Administrator privileges. DISM requires elevation.");
        }
        ProgressChanged?.Invoke(5);

        string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string dismPath = Path.Combine(systemDir, "dism.exe");
        if (!File.Exists(dismPath)) dismPath = "dism.exe";

        using var heartbeatTimer = new System.Threading.Timer(_ =>
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                Log("DISM operation active... Processing component store and servicing package state.");
            }
        }, null, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(15));

        try
        {
            var result = await ProcessRunner.RunAsync(
                dismPath,
                arguments,
                TimeSpan.FromMinutes(35),
                onOutput: line =>
                {
                    Log(line);
                    var match = PercentRegex.Match(line);
                    if (match.Success && double.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out double pct))
                    {
                        int p = (int)Math.Clamp(pct, 0, 100);
                        ProgressChanged?.Invoke(p);
                    }
                },
                onError: err => Log($"ERROR: {err}"),
                cancellationToken: cancellationToken
            );
            ProgressChanged?.Invoke(100);

            Log($"DISM finished with exit code {result.ExitCode}");
            Database.DbManager.LogAction($"DISM {mode}", "System Repair", result.Success ? "Success" : "Failed");
            return result.Success
                ? OperationResult<bool>.Ok(true)
                : MapProcessFailure($"DISM {mode}", result);
        }
        catch (OperationCanceledException)
        {
            Log("DISM operation was cancelled by user.");
            return OperationResult<bool>.Fail("DISM operation was cancelled.", ErrorCodes.OpCancelled, ErrorCodes.ToI18nKey(ErrorCodes.OpCancelled));
        }
        catch (Exception ex)
        {
            Log($"Failed to run DISM: {ex.Message}");
            CrashLogger.LogException("SystemEngine.RunDismCoreAsync", ex);
            return OperationResult<bool>.Fail(ex.Message, ErrorCodes.InternalUnexpected, ErrorCodes.ToI18nKey(ErrorCodes.InternalUnexpected));
        }
    }

    private static OperationResult<bool> MapProcessFailure(string opName, ProcessResult result)
    {
        if (result.TimedOut)
        {
            return OperationResult<bool>.Fail($"{opName} timed out.", ErrorCodes.NetTimeout, ErrorCodes.ToI18nKey(ErrorCodes.NetTimeout));
        }

        string combined = $"{result.Error}\n{result.Output}";
        bool needsElevation = result.ExitCode == 740
            || (!ProcessRunner.IsRunningAsAdministrator() &&
                (combined.Contains("administrator", StringComparison.OrdinalIgnoreCase)
                 || combined.Contains("elevated", StringComparison.OrdinalIgnoreCase)
                 || combined.Contains("access is denied", StringComparison.OrdinalIgnoreCase)
                 || combined.Contains("740", StringComparison.Ordinal)));

        if (needsElevation)
        {
            return OperationResult<bool>.Fail(
                $"{opName} requires Administrator privileges (ExitCode {result.ExitCode}).",
                ErrorCodes.OsPermElevationRequired,
                ErrorCodes.ToI18nKey(ErrorCodes.OsPermElevationRequired));
        }

        string detail = !string.IsNullOrWhiteSpace(result.Error) ? result.Error.Trim() : $"ExitCode {result.ExitCode}";
        return OperationResult<bool>.Fail(
            $"{opName} failed (ExitCode {result.ExitCode}): {detail}",
            ErrorCodes.InternalUnexpected,
            ErrorCodes.ToI18nKey(ErrorCodes.InternalUnexpected));
    }

    public async Task<bool> RepairWindowsUpdateAsync(CancellationToken cancellationToken = default)
    {
        return await Task.Run(async () =>
        {
            Log("Initializing Windows Update components reset...");
            ProgressChanged?.Invoke(10);

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                // 1. Stop Windows Update Services
                string[] services = { "wuauserv", "cryptSvc", "bits", "msiserver" };
                foreach (var svc in services)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Log($"Stopping service: {svc}...");
                    await RunDirectAsync("net.exe", new[] { "stop", svc, "/y" }, cancellationToken);
                    await Task.Delay(1000, cancellationToken);
                }
                ProgressChanged?.Invoke(40);

                cancellationToken.ThrowIfCancellationRequested();

                // 2. Rename SoftwareDistribution & Catroot2 folder
                Log("Renaming SoftwareDistribution & catroot2 directories...");
                string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string softDist = Path.Combine(windir, "SoftwareDistribution");
                string softDistOld = softDist + ".old";

                if (Directory.Exists(softDistOld))
                {
                    try
                    {
                        if (SafePathGuard.IsPathSafeForDeletion(softDistOld))
                        {
                            SafePathGuard.SafeCleanDirectoryWithStats(softDistOld, true);
                            Directory.Delete(softDistOld, true);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log($"Notice: Could not remove previous SoftwareDistribution.old: {ex.Message}");
                    }
                }

                if (Directory.Exists(softDist))
                {
                    try
                    {
                        Directory.Move(softDist, softDistOld);
                        Log("SoftwareDistribution successfully renamed to SoftwareDistribution.old");
                    }
                    catch (Exception ex)
                    {
                        Log($"Could not rename SoftwareDistribution folder: {ex.Message}");
                    }
                }

                string catroot2 = Path.Combine(windir, @"System32\catroot2");
                string catroot2Old = catroot2 + ".old";

                if (Directory.Exists(catroot2Old))
                {
                    try
                    {
                        if (SafePathGuard.IsPathSafeForDeletion(catroot2Old))
                        {
                            SafePathGuard.SafeCleanDirectoryWithStats(catroot2Old, true);
                            Directory.Delete(catroot2Old, true);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log($"Notice: Could not remove previous catroot2.old: {ex.Message}");
                    }
                }

                if (Directory.Exists(catroot2))
                {
                    try
                    {
                        Directory.Move(catroot2, catroot2Old);
                        Log("catroot2 successfully renamed to catroot2.old");
                    }
                    catch (Exception ex)
                    {
                        Log($"Could not rename catroot2 folder: {ex.Message}");
                    }
                }
                ProgressChanged?.Invoke(70);

                cancellationToken.ThrowIfCancellationRequested();

                // 3. Start services again
                foreach (var svc in services)
                {
                    Log($"Starting service: {svc}...");
                    await RunDirectAsync("net.exe", new[] { "start", svc }, cancellationToken);
                    await Task.Delay(1000, cancellationToken);
                }
                ProgressChanged?.Invoke(100);

                Log("Windows Update components have been reset.");
                Database.DbManager.LogAction("Reset Windows Update", "System Repair", "Success");
                return true;
            }
            catch (OperationCanceledException)
            {
                Log("Windows Update Repair operation was cancelled.");
                return false;
            }
            catch (Exception ex)
            {
                Log($"Windows Update Repair failed: {ex.Message}");
                return false;
            }
        }, cancellationToken);
    }

    public async Task<bool> RepairServicesConfigAsync(System.Collections.Generic.IEnumerable<string> servicesToRepair, CancellationToken cancellationToken = default)
    {
        return await Task.Run(async () =>
        {
            Log("Restoring default configuration for selected services...");
            ProgressChanged?.Invoke(20);

            try
            {
                var serviceList = new System.Collections.Generic.List<string>(servicesToRepair);
                if (serviceList.Count == 0)
                {
                    Log("No services selected for restoration.");
                    ProgressChanged?.Invoke(100);
                    return true;
                }

                int count = 0;
                foreach (var svc in serviceList)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Validate service name and critical-service guard to prevent command injection and OS lockups
                    if (!Core.Helpers.ProcessRunner.IsValidServiceName(svc) || !SafePreflightGuard.IsSafeToTouchService(svc))
                    {
                        Log($"Skipping protected or invalid service name: {svc}");
                        continue;
                    }

                    Log($"Setting service {svc} startup type to Automatic...");
                    await RunDirectAsync("sc.exe", new[] { "config", svc, "start=", "auto" }, cancellationToken);
                    await RunDirectAsync("sc.exe", new[] { "start", svc }, cancellationToken);
                    count++;
                    ProgressChanged?.Invoke(20 + (80 * count / serviceList.Count));
                    await Task.Delay(500, cancellationToken);
                }
                ProgressChanged?.Invoke(100);

                Log("Selected services configuration restored.");
                Database.DbManager.LogAction($"Restore Services Config ({string.Join(", ", serviceList)})", "System Repair", "Success");
                return true;
            }
            catch (OperationCanceledException)
            {
                Log("Services Config Repair operation was cancelled.");
                return false;
            }
            catch (Exception ex)
            {
                Log($"Services Config Repair failed: {ex.Message}");
                return false;
            }
        }, cancellationToken);
    }

    public async Task<bool> CreateRestorePointAsync(CancellationToken cancellationToken = default)
    {
        return await Task.Run(async () =>
        {
            Log("Initializing System Restore Point creation...");
            ProgressChanged?.Invoke(10);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                Log("Enabling System Restore and creating checkpoint (PowerShell)...");
                ProgressChanged?.Invoke(40);

                var result = await ProcessRunner.RunAsync(
                    "powershell.exe",
                    new[]
                    {
                        "-NoProfile",
                        "-NonInteractive",
                        "-ExecutionPolicy", "Bypass",
                        "-Command", "Enable-ComputerRestore -Drive 'C:'; Checkpoint-Computer -Description 'WinCarePro Pre-Repair Restore Point' -RestorePointType 'MODIFY_SETTINGS' -Confirm:$false"
                    },
                    TimeSpan.FromMinutes(10),
                    onOutput: Log,
                    onError: err => Log($"ERROR: {err}"),
                    cancellationToken: cancellationToken
                );
                ProgressChanged?.Invoke(100);

                if (result.ExitCode == 0)
                {
                    Log("System Restore Point created successfully.");
                    Database.DbManager.LogAction("Create Restore Point", "System Repair", "Success");
                    return true;
                }
                else
                {
                    Log($"Restore point finished with code {result.ExitCode}. If failed, verify System Protection is enabled on C: drive.");
                    Database.DbManager.LogAction("Create Restore Point", "System Repair", "Failed");
                    return false;
                }
            }
            catch (OperationCanceledException)
            {
                Log("Create Restore Point operation was cancelled.");
                return false;
            }
            catch (Exception ex)
            {
                Log($"Failed to create restore point: {ex.Message}");
                return false;
            }
        }, cancellationToken);
    }

    public async Task<bool> RepairRegistryPoliciesAsync(CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            Log("Scanning for system policy registry restrictions...");
            ProgressChanged?.Invoke(10);
            int fixedCount = 0;

            try
            {
                string[] policyKeys = {
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\System",
                    @"Software\Policies\Microsoft\Windows\System",
                    @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer"
                };

                string[] policyValues = {
                    "DisableTaskMgr",
                    "DisableRegistryTools",
                    "DisableCMD",
                    "NoRun",
                    "NoControlPanel"
                };

                RegistryKey[] rootKeys = { Registry.CurrentUser, Registry.LocalMachine };
                int totalSteps = rootKeys.Length * policyKeys.Length;
                int step = 0;

                foreach (var root in rootKeys)
                {
                    foreach (var path in policyKeys)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        step++;
                        ProgressChanged?.Invoke(10 + (70 * step / totalSteps));
                        try
                        {
                            using var key = root.OpenSubKey(path, true);
                            if (key != null)
                            {
                                foreach (var val in policyValues)
                                {
                                    if (key.GetValue(val) != null)
                                    {
                                        string hivePrefix = root == Registry.LocalMachine ? "HKLM" : "HKCU";
                                        string fullKeyPath = $@"{hivePrefix}\{path}";
                                        if (!SafeRegistryGuard.IsSafeToDeleteValue(fullKeyPath, val))
                                        {
                                            Log($"Safety Warning: Skipped protected registry value: {fullKeyPath}\\{val}");
                                            continue;
                                        }

                                        try { RegistryBackupEngine.BackupKey(fullKeyPath); }
                                        catch (Exception bkpEx) { WinCarePro.Infrastructure.Logging.CrashLogger.LogException("SystemEngine.BackupPolicyKey", bkpEx); }

                                        Log($"Policy restriction found: {fullKeyPath}\\{val}. Removing limit...");
                                        key.DeleteValue(val);
                                        fixedCount++;
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            // Permissions check failed for specific key (common in HKLM if not full admin), log and skip
                            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("SystemEngine.FixPolicyRestrictions", ex);
                        }
                    }
                }

                ProgressChanged?.Invoke(85);

                // Fix file extensions default association setup
                try
                {
                    using var exeKey = Registry.ClassesRoot.OpenSubKey(".exe", true);
                    if (exeKey != null && exeKey.GetValue("")?.ToString() != "exefile")
                    {
                        Log("Repairing corrupted .exe association entry to 'exefile'...");
                        exeKey.SetValue("", "exefile");
                        fixedCount++;
                    }
                }
                catch (Exception ex)
                {
                    Log($"Notice: Failed to repair .exe association: {ex.Message}");
                }

                try
                {
                    using var lnkKey = Registry.ClassesRoot.OpenSubKey(".lnk", true);
                    if (lnkKey != null && lnkKey.GetValue("")?.ToString() != "lnkfile")
                    {
                        Log("Repairing corrupted .lnk association entry to 'lnkfile'...");
                        lnkKey.SetValue("", "lnkfile");
                        fixedCount++;
                    }
                }
                catch (Exception ex)
                {
                    Log($"Notice: Failed to repair .lnk association: {ex.Message}");
                }

                ProgressChanged?.Invoke(100);
                if (fixedCount > 0)
                {
                    Log($"Successfully repaired {fixedCount} registry restrictions and system policies.");
                }
                else
                {
                    Log("All core system policies and shell associations are in standard clean state.");
                }

                Database.DbManager.LogAction($"Repair Registry Policies (Fixed {fixedCount})", "System Repair", "Success");
                return true;
            }
            catch (OperationCanceledException)
            {
                Log("Registry policy repair was cancelled.");
                return false;
            }
            catch (Exception ex)
            {
                Log($"Registry Policies repair failed: {ex.Message}");
                return false;
            }
        }, cancellationToken);
    }

    public async Task<bool> RepairNetworkStackAsync(CancellationToken cancellationToken = default)
    {
        return await Task.Run(async () =>
        {
            Log("Beginning Network interface and Winsock stack cleanup...");
            ProgressChanged?.Invoke(10);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                Log("1/5 Flushing DNS Cache...");
                await RunDirectAsync("ipconfig.exe", new[] { "/flushdns" }, cancellationToken);
                ProgressChanged?.Invoke(30);
                await Task.Delay(300, cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();
                Log("2/5 Registering DNS...");
                await RunDirectAsync("ipconfig.exe", new[] { "/registerdns" }, cancellationToken);
                ProgressChanged?.Invoke(50);
                await Task.Delay(300, cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();
                Log("3/5 Releasing current DHCP lease...");
                await RunDirectAsync("ipconfig.exe", new[] { "/release" }, cancellationToken);
                ProgressChanged?.Invoke(70);
                await Task.Delay(300, cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();
                Log("4/5 Renewing DHCP network interface configs...");
                await RunDirectAsync("ipconfig.exe", new[] { "/renew" }, cancellationToken);
                ProgressChanged?.Invoke(85);
                await Task.Delay(300, cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();
                Log("5/5 Resetting Winsock catalog and IP routes...");
                await RunDirectAsync("netsh.exe", new[] { "winsock", "reset" }, cancellationToken);
                await RunDirectAsync("netsh.exe", new[] { "int", "ip", "reset" }, cancellationToken);
                ProgressChanged?.Invoke(100);

                Log("Network Stack and local DNS resolvers successfully repaired.");
                Database.DbManager.LogAction("Repair Network Stack", "System Repair", "Success");
                return true;
            }
            catch (OperationCanceledException)
            {
                Log("Network stack repair was cancelled.");
                return false;
            }
            catch (Exception ex)
            {
                Log($"Network repair failed: {ex.Message}");
                return false;
            }
        }, cancellationToken);
    }

    private async Task<bool> RunDirectAsync(string fileName, System.Collections.Generic.IEnumerable<string> arguments, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await ProcessRunner.RunAsync(
                fileName,
                arguments,
                TimeSpan.FromSeconds(20),
                onOutput: Log,
                onError: err => Log($"[{fileName}] {err}"),
                cancellationToken: cancellationToken
            );
            return result.ExitCode == 0;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log($"Failed to execute {fileName}: {ex.Message}");
            return false;
        }
    }
}
