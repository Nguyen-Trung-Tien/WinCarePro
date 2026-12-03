using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WinCarePro.Models;
using WinCarePro.Services.Contracts;

namespace WinCarePro.Services.Implementations;

public partial class LockingAppService : ILockingAppService
{
    private static readonly Dictionary<string, string> ProcessMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "chrome", "Google Chrome" },
        { "msedge", "Microsoft Edge" },
        { "brave", "Brave Browser" },
        { "firefox", "Mozilla Firefox" },
        { "opera", "Opera Browser" },
        { "Discord", "Discord" },
        { "Code", "Visual Studio Code" }
    };

    private readonly IconCacheService _iconCache;

    [System.Runtime.InteropServices.LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(int processAccess, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] bool bInheritHandle, int processId);

    [System.Runtime.InteropServices.LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static unsafe partial bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, char* lpExeName, ref int lpdwSize);

    [System.Runtime.InteropServices.LibraryImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr hObject);

    private const int PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    private static unsafe string GetProcessExecutablePath(Process p)
    {
        if (p.Id <= 4) return "";

        IntPtr hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id);
        if (hProcess != IntPtr.Zero)
        {
            try
            {
                Span<char> buffer = stackalloc char[2048];
                fixed (char* ptr = buffer)
                {
                    int capacity = buffer.Length;
                    if (QueryFullProcessImageName(hProcess, 0, ptr, ref capacity))
                    {
                        return new string(ptr, 0, capacity);
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Protected or exited process executable path unavailable
            }
            finally
            {
                CloseHandle(hProcess);
            }
        }
        return "";
    }

    public LockingAppService(IconCacheService iconCache)
    {
        _iconCache = iconCache;
    }

    public LockingAppService() : this((App.Services?.GetService(typeof(IconCacheService)) as IconCacheService) ?? new IconCacheService())
    {
    }

    public async Task<List<LockingAppInfo>> GetLockingAppsAsync()
    {
        return await Task.Run(() =>
        {
            var lockingApps = new List<LockingAppInfo>();
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string tempPath = Path.GetTempPath();

            foreach (var kvp in ProcessMap)
            {
                try
                {
                    var processes = Process.GetProcessesByName(kvp.Key);
                    try
                    {
                        if (processes.Length > 0)
                        {
                            long size = GetEstimatedCacheSize(kvp.Key, localAppData, appData, tempPath);
                            
                            string iconPath = "";
                            try
                            {
                                var firstProc = processes.FirstOrDefault();
                                if (firstProc != null)
                                {
                                    string exePath = GetProcessExecutablePath(firstProc);
                                    if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                                    {
                                        iconPath = _iconCache.GetIconForExecutable(exePath);
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                Infrastructure.Logging.CrashLogger.LogException("LockingAppService.GetIcon", ex);
                            }

                            var info = new LockingAppInfo
                            {
                                Name = kvp.Value,
                                ProcessCount = processes.Length,
                                LockedSizeBytes = size,
                                ProcessIds = processes.Select(p => p.Id).ToList(),
                                IconPath = iconPath
                            };
                            lockingApps.Add(info);
                        }
                    }
                    finally
                    {
                        foreach (var p in processes)
                        {
                            try { p.Dispose(); }
                            catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException) { /* Process already disposed */ }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Infrastructure.Logging.CrashLogger.LogException($"LockingAppService.Probe({kvp.Key})", ex);
                }
            }
            return lockingApps;
        });
    }

    private static readonly HashSet<string> SystemCriticalProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "csrss", "lsass", "smss", "services", "wininit", "winlogon", "svchost", "dwm", "spoolsv", "System"
    };

    public async Task CloseAppsAsync(IEnumerable<LockingAppInfo> apps, Func<string, Task<bool>> confirmForceClose)
    {
        foreach (var app in apps)
        {
            foreach (var pid in app.ProcessIds)
            {
                try
                {
                    if (pid <= 4) continue; // Skip Idle & System kernel process

                    using var process = Process.GetProcessById(pid);
                    if (process == null || process.HasExited) continue;

                    // Safety Guard: Inviolable check against critical system processes
                    if (SystemCriticalProcessNames.Contains(process.ProcessName))
                    {
                        continue;
                    }

                    // Try to close gracefully
                    process.CloseMainWindow();
                    
                    // Wait up to 5 seconds
                    bool exited = false;
                    for (int i = 0; i < 50; i++) // 50 * 100ms = 5000ms
                    {
                        if (process.HasExited)
                        {
                            exited = true;
                            break;
                        }
                        await Task.Delay(100);
                    }

                    if (!exited)
                    {
                        // Prompt user before force termination
                        bool force = await confirmForceClose(app.Name);
                        if (force)
                        {
                            process.Kill(true);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Infrastructure.Logging.CrashLogger.LogException($"LockingAppService.CloseAppsAsync PID:{pid}", ex);
                }
            }
        }
        await Task.Delay(500); // Give the system some time to release locks
    }

    private static long GetEstimatedCacheSize(string processName, string localAppData, string appData, string tempPath)
    {
        try
        {
            switch (processName.ToLower())
            {
                case "chrome":
                    return GetDirectorySize(Path.Combine(localAppData, @"Google\Chrome\User Data\Default\Cache"));
                case "msedge":
                    return GetDirectorySize(Path.Combine(localAppData, @"Microsoft\Edge\User Data\Default\Cache"));
                case "brave":
                    return GetDirectorySize(Path.Combine(localAppData, @"BraveSoftware\Brave-Browser\User Data\Default\Cache"));
                case "opera":
                    return GetDirectorySize(Path.Combine(localAppData, @"Opera Software\Opera Stable\Cache"));
                case "firefox":
                    string ffPath = Path.Combine(localAppData, @"Mozilla\Firefox\Profiles");
                    if (Directory.Exists(ffPath))
                    {
                        long size = 0;
                        foreach (var d in Directory.GetDirectories(ffPath))
                        {
                            size += GetDirectorySize(Path.Combine(d, "cache2"));
                        }
                        return size;
                    }
                    break;
                case "discord":
                    return GetDirectorySize(Path.Combine(appData, @"discord\Cache"));
                case "code":
                    return GetDirectorySize(Path.Combine(appData, @"Code\Cache"));
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("LockingAppService.GetEstimatedCacheSize", ex);
        }
        return 0;
    }

    private static long GetDirectorySize(string path)
    {
        if (!Directory.Exists(path)) return 0;
        long size = 0;
        try
        {
            var info = new DirectoryInfo(path);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0) return 0;

            var files = info.GetFiles();
            foreach (var file in files)
            {
                try
                {
                    size += file.Length;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // File inaccessible or removed during size calculation
                }
            }

            var dirs = info.GetDirectories();
            foreach (var dir in dirs)
            {
                try
                {
                    size += GetDirectorySize(dir.FullName);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Subdirectory inaccessible during size calculation
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Cache folder inaccessible or removed during size calculation
        }
        return size;
    }
}
