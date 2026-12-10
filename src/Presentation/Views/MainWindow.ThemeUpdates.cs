using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.Database;
using WinCarePro.Services;

namespace WinCarePro;

public sealed partial class MainWindow : Window
{
    private string? _downloadedSetupPath = null;
    public double CurrentTransparencyLevel { get; private set; } = 10.0;
    public string CurrentBackdropType { get; private set; } = "MicaAlt";

    private void LoadThemeConfiguration()
    {
        try
        {
            var settings = WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings;
            var effectiveTheme = ThemeManager.Instance.ResolveEffectiveTheme(settings.Theme);
            bool isDark = effectiveTheme == ElementTheme.Dark;
            
            RootGrid.RequestedTheme = effectiveTheme;
            ThemeIcon.Glyph = isDark ? "\uE708" : "\uE706";
            
            ApplyAppTheme(isDark);
            ThemeManager.Instance.ApplyThemePreference(settings.Theme);
            if (_themeAccentChangedHandler != null)
            {
                ThemeManager.Instance.AccentChanged -= _themeAccentChangedHandler;
            }
            _themeAccentChangedHandler = (s, e) => DispatcherQueue?.TryEnqueue(() =>
            {
                ApplyTransparency(CurrentTransparencyLevel);
            });
            ThemeManager.Instance.AccentChanged += _themeAccentChangedHandler;
            App.ApplyAccentColor(settings.AccentColor ?? "Default");
            SetBackdropType(settings.BackdropType ?? (isDark ? "micaalt" : "mica"));
            ApplyTransparency(settings.TransparencyLevel);

            // Check for updates automatically in the background
            if (settings.AutoCheckUpdates)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(3000);
                    await RunSilentUpdateCheckAsync();
                });
            }
        }
        catch
        {
            ApplyAppTheme(true);
        }
    }

    public void ApplyTransparency(double level)
    {
        CurrentTransparencyLevel = level;
        if (RootGrid == null) return;
        
        bool isDark = ThemeManager.Instance.CurrentTheme == ElementTheme.Dark;
        if (!ThemeManager.Instance.IsTransparencyEnabled || string.Equals(CurrentBackdropType, "solid", StringComparison.OrdinalIgnoreCase))
        {
            RootGrid.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                isDark ? Windows.UI.Color.FromArgb(255, 13, 15, 20) : Windows.UI.Color.FromArgb(255, 244, 246, 250));
            if (RootFrame?.Content is MainPage mpSolid)
            {
                mpSolid.UpdateNavTransparencyAndBackdrop(10.0, "solid");
            }
            return;
        }
        
        // Transparency level ranges from 10% to 100%.
        // At 10% (minimum transparency): solid/crisp contrast (alpha = 175)
        // At 100% (maximum transparency): lush frosted glass (alpha = 25)
        double clampedLevel = Math.Clamp(level, 10.0, 100.0);
        double fraction = (clampedLevel - 10.0) / 90.0; // 0.0 to 1.0
        byte colorAlpha = (byte)Math.Clamp((int)(175 - (fraction * 150)), 25, 185);
        
        if (isDark)
        {
            var accent = ThemeManager.Instance.CurrentAccent?.ToLower();
            if (accent == "cyberpunk" || accent == "neon")
            {
                RootGrid.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(colorAlpha, 14, 12, 24));
            }
            else
            {
                RootGrid.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(colorAlpha, 22, 24, 29));
            }
        }
        else
        {
            // In light mode, apply crisp Slate-Ice base (#F1F5F9) with smooth opacity fraction
            RootGrid.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(colorAlpha, 241, 245, 249));
        }

        // Synchronize Nav menu pane background in MainPage
        if (RootFrame?.Content is MainPage mainPage)
        {
            mainPage.UpdateNavTransparencyAndBackdrop(clampedLevel, CurrentBackdropType);
        }
    }

    private async Task RunSilentUpdateCheckAsync()
    {
        try
        {
            bool betaEnabled = WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings.BetaUpdates;
            Infrastructure.Services.AppUpdateManifest manifest;

#if DEBUG
            // Local update.json ONLY allowed in DEBUG builds for development testing
            string localUpdatePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "update.json");
            if (File.Exists(localUpdatePath))
            {
                string localJson = File.ReadAllText(localUpdatePath);
                manifest = Infrastructure.Services.AppUpdateService.ParseUpdateManifest(
                    localJson,
                    betaEnabled,
                    WinCarePro.Core.AppConstants.CurrentVersion,
                    "Local Debug");
            }
            else
#endif
            {
                var updateService = App.Services.GetService<Infrastructure.Services.IAppUpdateService>()
                    ?? new Infrastructure.Services.AppUpdateService();
                using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30));
                var result = await updateService.CheckForUpdatesAsync(
                    betaEnabled,
                    WinCarePro.Core.AppConstants.CurrentVersion,
                    ct: cts.Token);

                if (!result.IsSuccess || result.Data == null)
                {
                    Services.Implementations.AuditLogService.RecordAction($"Silent update check failed: {result.Message}", "Software Updater", "Failed");
                    return;
                }
                manifest = result.Data;
            }

            if (manifest.HasUpdate)
            {
                string remoteVerStr = manifest.VersionString;
                Services.Implementations.AuditLogService.RecordAction($"Update available: v{remoteVerStr}", "Software Updater", "Success");

                // Read configuration to determine if we should auto install
                bool autoInstall = WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings.AutoInstallUpdates;

                if (autoInstall)
                {
                    _ = DownloadBackgroundUpdateAsync(manifest, autoInstall: true);
                }
                else
                {
                    Services.Implementations.NotificationService.AddNotificationRecord("Software Update Available".T(), string.Format("A new version v{0} of WinCare Pro is available for download.".T(), remoteVerStr), "Warning");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SilentUpdateCheck] Error: {ex.Message}");
            Services.Implementations.AuditLogService.RecordAction($"Silent update check failed: {ex.Message}", "Software Updater", "Failed");
        }
    }

    private string _expectedUpdateHash = "";

    private async Task DownloadBackgroundUpdateAsync(Infrastructure.Services.AppUpdateManifest manifest, bool autoInstall = false)
    {
        if (manifest == null) return;

        string remoteVerStr = manifest.VersionString;
        _expectedUpdateHash = manifest.ExpectedSha256;

        try
        {
            var updateService = App.Services.GetService<Infrastructure.Services.IAppUpdateService>()
                ?? new Infrastructure.Services.AppUpdateService();

            string tempFolder = Path.Combine(Path.GetTempPath(), "WinCareProUpdates");
            var result = await updateService.DownloadAndVerifyPackageAsync(manifest, tempFolder);

            if (!result.IsSuccess || string.IsNullOrWhiteSpace(result.Data))
            {
                Services.Implementations.AuditLogService.RecordAction($"Background update failed: {result.Message}", "Software Updater", "Failed");
                this.DispatcherQueue.TryEnqueue(() =>
                {
                    Services.Implementations.NotificationService.AddNotificationRecord(
                        "Update Security Alert".T(),
                        result.Message,
                        "Error");
                });
                _downloadedSetupPath = null;
                return;
            }

            _downloadedSetupPath = result.Data;

            if (autoInstall)
            {
                Services.Implementations.AuditLogService.RecordAction($"Update v{remoteVerStr} downloaded and verified. Initiating silent background update installation...", "Software Updater", "Success");
                this.DispatcherQueue.TryEnqueue(() =>
                {
                    var notificationService = App.Services.GetService<Services.Contracts.INotificationService>();
                    notificationService?.ShowToast("Installing Update".T(), string.Format("Version v{0} downloaded. Restarting application to apply update...", remoteVerStr), Services.Contracts.NotificationSeverity.Success);
                });

                await Task.Delay(2000);
                this.DispatcherQueue.TryEnqueue(() =>
                {
                    InstallDownloadedUpdate(silent: true);
                });
            }
            else
            {
                this.DispatcherQueue.TryEnqueue(() =>
                {
                    Services.Implementations.NotificationService.AddNotificationRecord(
                        "Update Ready to Install".T(),
                        string.Format("Version {0} is successfully downloaded. Click here to restart and install now.".T(), remoteVerStr),
                        "Success"
                    );
                });
            }
        }
        catch (Exception ex)
        {
            Services.Implementations.AuditLogService.RecordAction($"Background download failed: {ex.Message}", "Software Updater", "Failed");
        }
    }

    public void ApplyAppTheme(bool dark)
    {
        Services.ThemeManager.Instance.ApplyTheme(dark ? ElementTheme.Dark : ElementTheme.Light);
    }

    public void SetBackdropType(string type)
    {
        try
        {
            string normalized = type?.ToLowerInvariant() ?? "micaalt";
            CurrentBackdropType = normalized;

            // Avoid tearing down DWM swapchain surface if the underlying backdrop can be reused
            if (normalized == "solid" || !ThemeManager.Instance.IsTransparencyEnabled)
            {
                this.SystemBackdrop = null;
            }
            else if (normalized == "acrylic")
            {
                if (this.SystemBackdrop is not Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop)
                {
                    this.SystemBackdrop = new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop();
                }
            }
            else
            {
                var targetKind = (normalized == "mica")
                    ? Microsoft.UI.Composition.SystemBackdrops.MicaKind.Base
                    : Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt;

                if (this.SystemBackdrop is Microsoft.UI.Xaml.Media.MicaBackdrop existingMica)
                {
                    if (existingMica.Kind != targetKind)
                    {
                        existingMica.Kind = targetKind; // In-place kind update: zero screen jitter/flash
                    }
                }
                else
                {
                    this.SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop { Kind = targetKind };
                }
            }

            ApplyTransparency(CurrentTransparencyLevel);
        }
        catch (Exception loggedEx) { Infrastructure.Logging.CrashLogger.LogException(nameof(MainWindow), loggedEx); }
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        bool nextIsDark = (Services.ThemeManager.Instance.CurrentTheme != ElementTheme.Dark);
        ApplyAppTheme(nextIsDark);

        // Update stored settings reactively
        WinCarePro.Services.Implementations.SettingsService.Instance.UpdateSettings(s =>
        {
            s.Theme = nextIsDark ? "Dark" : "Light";
        }, "Theme");
    }

    public void InstallDownloadedUpdate(bool silent = false)
    {
        if (string.IsNullOrEmpty(_downloadedSetupPath) || !File.Exists(_downloadedSetupPath))
        {
            var service = App.Services.GetService<Services.Contracts.INotificationService>();
            service?.ShowError("Installer Not Found".T(), "The downloaded update installer could not be found. Please check again.");
            return;
        }

        // Strict Authenticode and SHA-256 pre-execution validation
        var validation = Infrastructure.Security.UpdateSecurityValidator.ValidatePackageForInstallation(
            _downloadedSetupPath,
            _expectedUpdateHash,
            Infrastructure.Security.UpdateSecurityValidator.DefaultExpectedPublisher);

        if (!validation.IsSuccess)
        {
            var service = App.Services.GetService<Services.Contracts.INotificationService>();
            service?.ShowError("Security Alert".T(), validation.Message);
            _downloadedSetupPath = null;
            return;
        }

        try
        {
            string args = silent 
                ? "/VERYSILENT /SUPPRESSMSGBOXES /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS" 
                : "/CLOSEAPPLICATIONS /RESTARTAPPLICATIONS";

            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = _downloadedSetupPath,
                Arguments = args,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(_downloadedSetupPath) ?? Environment.SystemDirectory
            };

            Services.Implementations.AuditLogService.RecordAction($"Launching update installer {(silent ? "(Silent Auto-Install)" : "")}...", "Software Updater", "Success");
            
            CleanupTrayIcon();

            System.Diagnostics.Process.Start(psi);
            
            // Terminate running process immediately to free file locks for installer overwrite
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            var service = App.Services.GetService<Services.Contracts.INotificationService>();
            service?.ShowError("Installation Failed".T(), string.Format("Could not start installer: {0}".T(), ex.Message));
        }
    }

    private void CheckAndShowChangelog(Version currentVersion)
    {
        try
        {
            string raw = Services.Implementations.SettingsService.GetRawSettingsJson();
            string lastVersionStr = "";
            bool versionChanged = false;

            if (!string.IsNullOrEmpty(raw))
            {
                using (var doc = JsonDocument.Parse(raw))
                {
                    if (doc.RootElement.TryGetProperty("LastVersion", out var verProp))
                    {
                        lastVersionStr = verProp.GetString() ?? "";
                    }
                }
            }

            if (string.IsNullOrEmpty(lastVersionStr))
            {
                versionChanged = true;
            }
            else
            {
                var lastVersion = new Version(lastVersionStr);
                if (currentVersion > lastVersion)
                {
                    versionChanged = true;
                }
            }

            if (versionChanged)
            {
                WinCarePro.Services.Implementations.SettingsService.Instance.UpdateSettings(p => p.LastVersion = currentVersion.ToString());

                // Log to Activity Log
                string logMessage = string.Format("System updated to version {0}".T(), currentVersion.ToString());
                Services.Implementations.AuditLogService.RecordAction(logMessage, "System", "Success");
            }
        }
        catch (Exception loggedEx) { Infrastructure.Logging.CrashLogger.LogException(nameof(MainWindow), loggedEx); }
    }
}
