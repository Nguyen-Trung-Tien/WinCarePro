using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.Infrastructure.Services;
using WinCarePro.Services.Contracts;
using WinCarePro.Services.Implementations;
using WinCarePro.ViewModels;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace WinCarePro;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    private Window? _window;
    
    public static MainWindow? MainWindowInstance => (Application.Current as App)?._window as MainWindow;

    public static Microsoft.UI.Dispatching.DispatcherQueue? MainDispatcherQueue { get; private set; }

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf16, SetLastError = true)]
    private static partial uint RegisterWindowMessage(string lpString);

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    public const string SingleInstanceMutexName = @"Local\WinCarePro_SingleInstance_Mutex";
    public const string SingleInstanceMessageName = "WinCarePro_Activate_SingleInstance";
    private static readonly string SingleInstancePipeName = $"WinCarePro_SingleInstance_Pipe_{System.Diagnostics.Process.GetCurrentProcess().SessionId}";
    private static System.Threading.Mutex? _singleInstanceMutex;
    private static System.Threading.CancellationTokenSource? _singleInstancePipeCts;

    public static void ReleaseSingleInstanceMutex()
    {
        try
        {
            _singleInstancePipeCts?.Cancel();
            _singleInstancePipeCts?.Dispose();
            _singleInstancePipeCts = null;

            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
            _singleInstanceMutex = null;
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("App.ReleaseSingleInstanceMutex", ex);
        }
    }

    private static readonly string CrashLogDir = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinCarePro", "Logs"
    );

    /// <summary>
    /// Initializes the singleton application object.  This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        InitializeComponent();

        // Catch low-level CLR exceptions (e.g. missing DLLs, type load failures)
        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
        {
            if (e.ExceptionObject is Exception clrEx)
            {
                Infrastructure.Logging.CrashLogger.LogException($"AppDomain.UnhandledException (IsTerminating: {e.IsTerminating})", clrEx);
            }
            else
            {
                WriteCrashLog("crash_appdomain.txt",
                    $"AppDomain Unhandled Exception (IsTerminating: {e.IsTerminating}):\n{e.ExceptionObject}");
            }
        };

        this.UnhandledException += (sender, e) =>
        {
            if (e.Exception != null)
            {
                Infrastructure.Logging.CrashLogger.LogException("WinUI.UnhandledException", e.Exception);
            }
            else
            {
                WriteCrashLog("crash_unhandled.txt", $"WinUI Unhandled Exception:\nMessage: {e.Message}");
            }
            
            // Do not suppress critical fatal system exceptions that corrupt state
            bool isFatal = e.Exception is OutOfMemoryException or StackOverflowException or AccessViolationException;
            if (!isFatal)
            {
                // Mark as handled to prevent application crash on recoverable UI errors
                e.Handled = true;
            }
        };

        // Catch unobserved task exceptions in asynchronous code
        TaskScheduler.UnobservedTaskException += (sender, e) =>
        {
            Infrastructure.Logging.CrashLogger.LogException("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };
    }

    public static IServiceProvider Services { get; private set; } = null!;

    private static void ConfigureServices()
    {
        var services = new ServiceCollection();

        // Register core engines wrapped in services
        services.AddSingleton<ISettingsService>(SettingsService.Instance);
        services.AddSingleton<IJunkCleanerService, JunkCleanerService>();
        services.AddSingleton<INetworkService, NetworkService>();
        services.AddSingleton<INetworkHistoryService, NetworkHistoryService>();
        services.AddSingleton<ILockingAppService, LockingAppService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<ISystemSnapshotService, SystemSnapshotService>();
        services.AddSingleton<ISmartFixService, SmartFixService>();
        services.AddSingleton<UndoManagerService>();
        services.AddSingleton<IMaintenanceSchedulerService, MaintenanceSchedulerService>();
        services.AddSingleton<IBackgroundWatchdogService, BackgroundWatchdogService>();
        services.AddSingleton<TaskSchedulerService>(TaskSchedulerService.Instance);
        services.AddSingleton<IconCacheService>();
        services.AddSingleton<ServiceSafetyService>();
        services.AddSingleton<AuditLogService>();
        services.AddSingleton<TelemetryHubService>();
        services.AddSingleton<Core.Interfaces.ISecretStore, Infrastructure.Security.DpapiSecretStore>();
        services.AddSingleton<Core.Interfaces.IBackgroundTaskRunner, Infrastructure.Services.BackgroundTaskRunner>();
        services.AddSingleton<Infrastructure.Services.IAppUpdateService, Infrastructure.Services.AppUpdateService>();

        // Register engines in DI
        services.AddSingleton<Engines.JunkCleanerEngine>();
        services.AddSingleton<Engines.RegistryBackupEngine>();
        services.AddSingleton<Engines.SoftwareUpdaterEngine>();
        services.AddSingleton<Engines.HardwareDriverEngine>();
        services.AddSingleton<Engines.ProcessService>();
        services.AddSingleton<Engines.NetworkEngine>();
        services.AddSingleton<Core.Contracts.ISpeedTestEngine, Engines.SpeedTestEngine>();
        services.AddSingleton<Engines.SystemEngine>();
        services.AddSingleton<Engines.UninstallEngine>();
        services.AddSingleton<Engines.DiskAnalyzerEngine>();
        services.AddSingleton<Engines.SmartHealthEngine>();
        services.AddSingleton<Engines.StartupEngine>();
        services.AddSingleton<Engines.ServicesEngine>();
        services.AddSingleton<Engines.DefenderPrivacyEngine>();

        // Register ViewModels
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<CleanerViewModel>();
        services.AddTransient<NetworkViewModel>();
        services.AddTransient<JunkViewModel>();
        services.AddTransient<DiskAnalyzerViewModel>();
        services.AddTransient<SmartHealthViewModel>();
        services.AddTransient<StartupViewModel>();
        services.AddTransient<ServicesViewModel>();
        services.AddTransient<DefenderPrivacyViewModel>();
        services.AddTransient<UninstallViewModel>();
        services.AddTransient<RepairViewModel>();
        services.AddTransient<UpdaterViewModel>();
        services.AddTransient<NotificationViewModel>();
        services.AddTransient<SettingsViewModel>();

        Services = services.BuildServiceProvider();
    }

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        try
        {
            var commandLineArgs = Environment.GetCommandLineArgs();
            bool isBackground = commandLineArgs.Any(arg => arg.Equals("/background", StringComparison.OrdinalIgnoreCase) || 
                                                           arg.Equals("-background", StringComparison.OrdinalIgnoreCase));

            // Single-instance enforcement: prevent duplicate parallel windows and tray icons
            if (!isBackground)
            {
                _singleInstanceMutex = new System.Threading.Mutex(true, SingleInstanceMutexName, out bool createdNew);
                if (!createdNew)
                {
                    // An instance is already running! Signal existing instance via NamedPipe (with HWND_BROADCAST fallback)
                    if (!TrySignalExistingInstanceViaPipe())
                    {
                        uint msg = RegisterWindowMessage(SingleInstanceMessageName);
                        if (msg != 0)
                        {
                            const IntPtr HWND_BROADCAST = (IntPtr)0xffff;
                            PostMessage(HWND_BROADCAST, msg, IntPtr.Zero, IntPtr.Zero);
                        }
                    }

                    // Exit immediately without initializing UI or creating a second tray icon
                    Environment.Exit(0);
                    return;
                }

                StartSingleInstancePipeServer();
            }

            MainDispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

            // 1. Initialize SQLite Database synchronously on app entrypoint
            try
            {
                Database.DbManager.InitializeDatabase();
            }
            catch (Exception dbEx)
            {
                WriteCrashLog("crash_db_init.txt", $"Database initialization error: {dbEx}");
            }

            // 2. Load user settings into SettingsService before window or services creation
            try
            {
                SettingsService.Instance.LoadSettings();
                var startupSettings = SettingsService.Instance.CurrentSettings;
                var startupTheme = (startupSettings.Theme == "Light") ? ElementTheme.Light : ElementTheme.Dark;
                WinCarePro.Services.ThemeManager.Instance.ApplyTheme(startupTheme);
                WinCarePro.Services.ThemeManager.Instance.ApplyAccent(startupSettings.AccentColor ?? "Default");
                WinCarePro.Services.TranslationManager.Instance.CurrentLanguage = (startupSettings.LanguageIndex == 1) ? WinCarePro.Services.AppLanguage.Vietnamese : WinCarePro.Services.AppLanguage.English;
            }
            catch (Exception setEx)
            {
                WriteCrashLog("crash_settings_init.txt", $"Settings preload error: {setEx}");
            }

            // 3. Initialize DI Container
            ConfigureServices();

            // Check if launched in background mode
            if (isBackground)
            {
                Task.Run(async () =>
                {
                    await RunSilentCleanupAsync();
                    Environment.Exit(0);
                });
                return;
            }

            _window = new MainWindow();
            _window.Activate();

            // Zero-Bloat mode: BackgroundWatchdogService continuous polling loop is not started on launch.
        }
        catch (Exception ex)
        {
            WriteCrashLog("crash_onlaunched.txt", ex.ToString());
            throw;
        }
    }

    private static async Task RunSilentCleanupAsync()
    {
        try
        {
            var cleaner = Services.GetRequiredService<Engines.JunkCleanerEngine>();
            // Scan for all categories
            var categories = await cleaner.ScanJunkAsync();
            
            // Calculate total size of junk
            long totalJunkBytes = 0;
            foreach (var category in categories)
            {
                totalJunkBytes += category.SizeBytes;
            }

            double triggerSizeGB = 5.0; // Default threshold
            try
            {
                string raw = Database.DbManager.GetSettings();
                if (!string.IsNullOrEmpty(raw))
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(raw);
                    if (doc.RootElement.TryGetProperty("AutoCleanupTriggerSizeGB", out var sizeProp))
                    {
                        triggerSizeGB = sizeProp.GetDouble();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[App] Error reading AutoCleanupTriggerSizeGB: {ex.Message}");
            }

            double totalJunkGB = totalJunkBytes / 1024.0 / 1024.0 / 1024.0;
            if (totalJunkGB >= triggerSizeGB)
            {
                // Perform clean
                long cleanedBytes = await cleaner.CleanJunkAsync(categories);
                Database.DbManager.LogAction(
                    $"Silent background clean completed. Freed {(cleanedBytes / 1024.0 / 1024.0):F2} MB.", 
                    "Background Scheduler", 
                    "Success"
                );
            }
            else
            {
                Database.DbManager.LogAction(
                    $"Silent background clean skipped. Junk size ({totalJunkGB:F2} GB) is below trigger threshold ({triggerSizeGB:F1} GB).", 
                    "Background Scheduler", 
                    "Success"
                );
            }
        }
        catch (Exception ex)
        {
            Database.DbManager.LogAction(
                $"Silent background clean failed: {ex.Message}", 
                "Background Scheduler", 
                "Failed"
            );
        }
    }

    private static void WriteCrashLog(string fileName, string content)
    {
        try
        {
            Infrastructure.Logging.CrashLogger.LogMessage($"App.{fileName}", content);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[App] Failed to write crash log '{fileName}': {ex.Message}");
        }
    }

    private static bool TrySignalExistingInstanceViaPipe()
    {
        try
        {
            using var client = new System.IO.Pipes.NamedPipeClientStream(".", SingleInstancePipeName, System.IO.Pipes.PipeDirection.Out);
            client.Connect(1500);
            using var writer = new System.IO.StreamWriter(client) { AutoFlush = true };
            writer.WriteLine("ACTIVATE");
            return true;
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogMessage("App.SingleInstancePipeClient", $"Pipe activation fallback: {ex.Message}");
            return false;
        }
    }

    private static void StartSingleInstancePipeServer()
    {
        _singleInstancePipeCts?.Cancel();
        _singleInstancePipeCts?.Dispose();
        _singleInstancePipeCts = new System.Threading.CancellationTokenSource();
        var ct = _singleInstancePipeCts.Token;

        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var server = new System.IO.Pipes.NamedPipeServerStream(
                        SingleInstancePipeName,
                        System.IO.Pipes.PipeDirection.In,
                        1,
                        System.IO.Pipes.PipeTransmissionMode.Byte,
                        System.IO.Pipes.PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                    using var reader = new System.IO.StreamReader(server);
                    string? command = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (string.Equals(command, "ACTIVATE", StringComparison.OrdinalIgnoreCase))
                    {
                        MainWindowInstance?.RestoreAndActivateFromSingleInstance();
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Infrastructure.Logging.CrashLogger.LogException("App.SingleInstancePipeServer", ex);
                    try { await Task.Delay(250, ct).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
                }
            }
        }, ct);
    }

    public static void ApplyAccentColor(string tag)
    {
        WinCarePro.Services.ThemeManager.Instance.ApplyAccent(tag);
    }
}
