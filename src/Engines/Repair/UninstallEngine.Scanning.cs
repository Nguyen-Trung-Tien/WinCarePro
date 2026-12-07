using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;
using WinCarePro.Models;

namespace WinCarePro.Engines;

public partial class UninstallEngine
{
    public List<InstalledAppInfo> ScanInstalledApps(System.Threading.CancellationToken cancellationToken = default)
    {
        var appList = new List<InstalledAppInfo>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        string[] registryPaths = 
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        };
        
        var hives = new[] 
        {
            (Registry.LocalMachine, "HKLM"),
            (Registry.CurrentUser, "HKCU")
        };
        
        foreach (var (baseKey, hiveName) in hives)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var path in registryPaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    using var uninstallKey = baseKey.OpenSubKey(path);
                    if (uninstallKey == null) continue;
                    
                    var subkeys = uninstallKey.GetSubKeyNames();
                    foreach (var subkeyName in subkeys)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            using var subkey = uninstallKey.OpenSubKey(subkeyName);
                            if (subkey == null) continue;
                            
                            var displayName = subkey.GetValue("DisplayName")?.ToString();
                            if (string.IsNullOrWhiteSpace(displayName)) continue;
                            
                            var systemComponent = subkey.GetValue("SystemComponent");
                            if (systemComponent != null && Convert.ToInt32(systemComponent) == 1) continue;
                            
                            var parentKeyName = subkey.GetValue("ParentKeyName")?.ToString();
                            if (!string.IsNullOrEmpty(parentKeyName)) continue;
                            
                            var uninstallString = subkey.GetValue("UninstallString")?.ToString();
                            if (string.IsNullOrWhiteSpace(uninstallString)) continue;
                            
                            var publisher = subkey.GetValue("Publisher")?.ToString() ?? "Unknown Publisher";
                            var version = subkey.GetValue("DisplayVersion")?.ToString() ?? "Unknown";
                            var installDateRaw = subkey.GetValue("InstallDate")?.ToString() ?? "";
                            var installLocation = subkey.GetValue("InstallLocation")?.ToString() ?? "";
                            var displayIcon = subkey.GetValue("DisplayIcon")?.ToString() ?? "";
                            
                            long sizeBytes = 0;
                            var estimatedSizeVal = subkey.GetValue("EstimatedSize");
                            if (estimatedSizeVal != null)
                            {
                                if (long.TryParse(estimatedSizeVal.ToString(), out long sizeKb))
                                {
                                    sizeBytes = sizeKb * 1024;
                                }
                            }
                            
                            string installDate = "";
                            if (!string.IsNullOrEmpty(installDateRaw) && installDateRaw.Length == 8)
                            {
                                installDate = $"{installDateRaw.Substring(0, 4)}-{installDateRaw.Substring(4, 2)}-{installDateRaw.Substring(6, 2)}";
                            }
                            else if (!string.IsNullOrEmpty(installDateRaw) && DateTime.TryParse(installDateRaw, out var parsedDt))
                            {
                                installDate = parsedDt.ToString("yyyy-MM-dd");
                            }

                            if (sizeBytes == 0 && !string.IsNullOrWhiteSpace(installLocation) && Directory.Exists(installLocation))
                            {
                                try
                                {
                                    sizeBytes = GetDirectorySize(installLocation);
                                    if (string.IsNullOrEmpty(installDate))
                                    {
                                        installDate = Directory.GetCreationTime(installLocation).ToString("yyyy-MM-dd");
                                    }
                                }
                                catch (Exception ex)
                                {
                                    WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallEngine.GetDirectorySize", ex);
                                }
                            }
                            
                            string iconPath = "";
                            if (!string.IsNullOrWhiteSpace(displayIcon))
                            {
                                iconPath = ExtractIconFile(displayIcon, subkeyName);
                            }
                            
                            var appInfo = new InstalledAppInfo
                            {
                                DisplayName = displayName,
                                Publisher = publisher,
                                Version = version,
                                InstallDate = installDate,
                                InstallLocation = installLocation,
                                UninstallString = uninstallString,
                                RegistryKeyName = subkeyName,
                                Hive = hiveName,
                                RegistryPath = Path.Combine(path, subkeyName),
                                SizeBytes = sizeBytes,
                                DisplayIcon = displayIcon,
                                IsStoreApp = false,
                                IconPath = iconPath
                            };
                            
                            if (seenNames.Add(displayName + "_" + version))
                            {
                                appList.Add(appInfo);
                            }
                        }
                        catch (Exception ex)
                        {
                            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallEngine.ScanSubkey", ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallEngine.ScanRegistryPath", ex);
                }
            }
        }
        
        // 2. Scan Microsoft Store (packaged) applications
        try
        {
            var packageManager = new Windows.Management.Deployment.PackageManager();
            var packages = packageManager.FindPackagesForUser("");
            
            foreach (var package in packages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (package.IsFramework || package.IsResourcePackage) 
                        continue;
                    
                    if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
                        continue;

                    var appEntries = package.GetAppListEntries();
                    if (appEntries == null || appEntries.Count == 0) 
                        continue;
                    
                    string displayName = package.DisplayName;
                    if (string.IsNullOrWhiteSpace(displayName))
                    {
                        displayName = appEntries[0].DisplayInfo.DisplayName;
                    }
                    if (string.IsNullOrWhiteSpace(displayName)) continue;
                    
                    if (displayName.StartsWith("Microsoft.") || displayName.StartsWith("Windows."))
                    {
                        if (package.SignatureKind == Windows.ApplicationModel.PackageSignatureKind.System) continue;
                    }
                    
                    string publisher = package.PublisherDisplayName;
                    if (string.IsNullOrWhiteSpace(publisher))
                    {
                        publisher = "Microsoft Corporation";
                    }
                    
                    var v = package.Id.Version;
                    string version = $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}";
                    
                    string installLocation = "";
                    try
                    {
                        installLocation = package.InstalledLocation?.Path ?? "";
                    }
                    catch (Exception ex)
                    {
                        WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallEngine.PackageInstalledLocation", ex);
                    }
                    
                    string iconPath = "";
                    try
                    {
                        iconPath = package.Logo?.ToString() ?? "";
                    }
                    catch (Exception ex)
                    {
                        WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallEngine.PackageLogo", ex);
                    }
                    
                    var appInfo = new InstalledAppInfo
                    {
                        DisplayName = displayName,
                        Publisher = publisher,
                        Version = version,
                        InstallLocation = installLocation,
                        UninstallString = package.Id.FullName, // Store FullName for uninstall
                        RegistryKeyName = package.Id.Name,
                        Hive = "Store",
                        RegistryPath = "",
                        SizeBytes = 0,
                        IsStoreApp = true,
                        IconPath = iconPath
                    };
                    
                    if (seenNames.Add("Store_" + displayName + "_" + version))
                    {
                        appList.Add(appInfo);
                    }
                }
                catch (Exception ex)
                {
                    WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallEngine.ScanStorePackage", ex);
                }
            }
        }
        catch (Exception ex)
        {
            Log($"Error scanning Microsoft Store apps: {ex.Message}");
        }
        
        return appList.OrderBy(x => x.DisplayName).ToList();
    }

    public async Task<bool> UninstallStoreAppAsync(string packageFullName, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log($"Removing Microsoft Store package: {packageFullName}");
        bool uwpSuccess = false;
        try
        {
            var packageManager = new Windows.Management.Deployment.PackageManager();
            var result = await packageManager.RemovePackageAsync(packageFullName);
            
            if (result.ExtendedErrorCode == null || result.ExtendedErrorCode.HResult == 0)
            {
                Log($"Successfully uninstalled Microsoft Store package.");
                uwpSuccess = true;
            }
            else
            {
                Log($"Deployment result error: {result.ErrorText}");
            }
        }
        catch (Exception ex)
        {
            Log($"PackageManager direct uninstall failed: {ex.Message}");
        }

        if (uwpSuccess) return true;

        Log("Attempting fallback uninstallation via PowerShell...");
        try
        {
            var safePackage = WinCarePro.Infrastructure.Security.InputSanitizer.Sanitize(packageFullName);
            if (string.IsNullOrWhiteSpace(safePackage))
            {
                Log("Package name failed sanitization. Aborting PowerShell uninstall.");
                return false;
            }

            string psExe = WinCarePro.Core.Helpers.ProcessRunner.ResolveSafeExecutablePath("powershell.exe");
            var args = new[]
            {
                "-NoProfile",
                "-NonInteractive",
                "-WindowStyle", "Hidden",
                "-Command", $"Remove-AppxPackage -Package '{safePackage}'"
            };

            var runResult = await WinCarePro.Core.Helpers.ProcessRunner.RunAsync(psExe, args, TimeSpan.FromSeconds(30), cancellationToken: ct);
            if (runResult.Success && runResult.ExitCode == 0)
            {
                Log("Successfully uninstalled Microsoft Store package via PowerShell fallback.");
                return true;
            }
            else
            {
                Log($"PowerShell fallback exited with code: {runResult.ExitCode}, Error: {runResult.Error}");
            }
        }
        catch (Exception ex)
        {
            Log($"PowerShell fallback failed: {ex.Message}");
        }

        return false;
    }
}
