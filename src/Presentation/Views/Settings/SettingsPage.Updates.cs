using System;
using System.IO;
using System.Text.Json;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinCarePro.Core.Helpers;
using WinCarePro.Presentation.Helpers;
using WinCarePro.Database;
using WinCarePro.Services;
using WinCarePro.Shared.Components;

namespace WinCarePro.Views;

public sealed partial class SettingsPage
{
    private CancellationTokenSource? _updateCts;

    private void OnNetworkStatusChanged(object? sender, EventArgs e)
    {
        _ = RefreshNetworkBadgeStateAsync();
    }

    private void OnNetworkAvailabilityChanged(object? sender, System.Net.NetworkInformation.NetworkAvailabilityEventArgs e)
    {
        _ = RefreshNetworkBadgeStateAsync();
    }

    private async Task RefreshNetworkBadgeStateAsync()
    {
        bool isOnline = await CheckInternetAccessAsync(1200);
        DispatcherQueue.TryEnqueue(() =>
        {
            if (isOnline)
            {
                SetUpdateBadgeState("CDN Connected".T(), "Online");
            }
            else
            {
                SetUpdateBadgeState("Offline".T(), "Offline");
                if (UpdateProgressBar.Value == 100)
                {
                    UpdateDataRateText.Text = "Offline".T();
                }
            }
        });
    }

    private void SetUpdateBadgeState(string text, string state)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (UpdateChannelBadgeText == null) return;
            UpdateChannelBadgeText.Text = text;
            
            if (state == "Online")
            {
                var green = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129));
                var greenBg = new SolidColorBrush(Windows.UI.Color.FromArgb(38, 16, 185, 129));
                var greenBorder = new SolidColorBrush(Windows.UI.Color.FromArgb(70, 16, 185, 129));
                if (UpdateChannelBadgeDot != null) UpdateChannelBadgeDot.Fill = green;
                UpdateChannelBadgeText.Foreground = green;
                if (UpdateChannelBadgeBorder != null)
                {
                    UpdateChannelBadgeBorder.Background = greenBg;
                    UpdateChannelBadgeBorder.BorderBrush = greenBorder;
                }
            }
            else if (state == "Syncing")
            {
                var blue = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 99, 102, 241));
                var blueBg = new SolidColorBrush(Windows.UI.Color.FromArgb(38, 99, 102, 241));
                var blueBorder = new SolidColorBrush(Windows.UI.Color.FromArgb(70, 99, 102, 241));
                if (UpdateChannelBadgeDot != null) UpdateChannelBadgeDot.Fill = blue;
                UpdateChannelBadgeText.Foreground = blue;
                if (UpdateChannelBadgeBorder != null)
                {
                    UpdateChannelBadgeBorder.Background = blueBg;
                    UpdateChannelBadgeBorder.BorderBrush = blueBorder;
                }
            }
            else // Offline or Error
            {
                var red = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68));
                var redBg = new SolidColorBrush(Windows.UI.Color.FromArgb(38, 239, 68, 68));
                var redBorder = new SolidColorBrush(Windows.UI.Color.FromArgb(70, 239, 68, 68));
                if (UpdateChannelBadgeDot != null) UpdateChannelBadgeDot.Fill = red;
                UpdateChannelBadgeText.Foreground = red;
                if (UpdateChannelBadgeBorder != null)
                {
                    UpdateChannelBadgeBorder.Background = redBg;
                    UpdateChannelBadgeBorder.BorderBrush = redBorder;
                }
            }
        });
    }

    private static async Task<bool> CheckInternetAccessAsync(int timeoutMs = 1500)
    {
        try
        {
            try
            {
                if (!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())
                    return false;
            }
            catch (Exception loggedEx) { Infrastructure.Logging.CrashLogger.LogException(nameof(SettingsPage), loggedEx); }

            using var cts = new CancellationTokenSource(timeoutMs);
            using var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(timeoutMs) };
            using var resp = await client.GetAsync("https://1.1.1.1/cdn-cgi/trace", HttpCompletionOption.ResponseHeadersRead, cts.Token);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            try
            {
                using var ping = new System.Net.NetworkInformation.Ping();
                var reply = await ping.SendPingAsync("8.8.8.8", 1000);
                return reply.Status == System.Net.NetworkInformation.IPStatus.Success;
            }
            catch
            {
                return false;
            }
        }
    }

    private void OnManualDownloadWebClick(object sender, RoutedEventArgs e)
    {
        if (WinCarePro.Core.Helpers.ShellLauncher.OpenUrl("https://github.com/Nguyen-Trung-Tien/WinCarePro/releases", "SettingsPage.OnManualDownloadWebClick"))
        {
            Services.Implementations.AuditLogService.RecordAction("Launched manual download GitHub releases web page", "Updates", "Success");
        }
    }

    private void OnCancelUpdateClick(object sender, RoutedEventArgs e)
    {
        try
        {
            _updateCts?.Cancel();
            _updateCts?.Dispose();
            _updateCts = null;

            UpdateStatusLabel.Text = "Update operation cancelled by user.".T();
            UpdateProgressStepLabel.Text = "Cancelled".T();
            UpdateDataRateText.Text = "Idle".T();
            UpdateProgressBar.Value = 0;
            UpdatePercentText.Text = "0%";
            UpdateDetailsText.Text = "Operation cancelled. Ready for new update check.".T();
            SetUpdateBadgeState("CDN Connected".T(), "Online");
            _ = RefreshNetworkBadgeStateAsync();
            CancelUpdatesBtn.Visibility = Visibility.Collapsed;
            if (UpdateProgressContainer != null) UpdateProgressContainer.Visibility = Visibility.Collapsed;
            CheckUpdatesBtn.IsEnabled = true;
            UpdateProgressRing.IsActive = false;
            UpdateProgressRing.Visibility = Visibility.Collapsed;
        }
        catch (Exception loggedEx) { Infrastructure.Logging.CrashLogger.LogException(nameof(SettingsPage), loggedEx); }
    }

    private static WinCarePro.Infrastructure.Services.IAppUpdateService GetUpdateService() =>
        App.Services?.GetService(typeof(WinCarePro.Infrastructure.Services.IAppUpdateService)) as WinCarePro.Infrastructure.Services.IAppUpdateService
        ?? new WinCarePro.Infrastructure.Services.AppUpdateService();

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        var btn = CheckUpdatesBtn ?? (sender as Button);

        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updateCts = new CancellationTokenSource();
        var token = _updateCts.Token;

        CancelUpdatesBtn.Visibility = Visibility.Visible;
        ManualDownloadWebBtn.Visibility = Visibility.Collapsed;
        if (UpdateProgressContainer != null) UpdateProgressContainer.Visibility = Visibility.Visible;
        UpdateProgressBar.Value = 10;
        UpdatePercentText.Text = "10%";
        UpdateProgressStepLabel.Text = "Connecting to CDN Repository...".T();
        UpdateDataRateText.Text = "Scanning".T();
        UpdateDetailsText.Text = "Negotiating HTTPS connection with distribution server...".T();
        SetUpdateBadgeState("Connecting...".T(), "Syncing");

        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, UpdateProgressRing, CheckUpdatesText, CheckUpdatesIcon,
            "Checking for Updates...", "Check for Updates",
            async () =>
            {
                try
                {
                    token.ThrowIfCancellationRequested();

                    DispatcherQueue.TryEnqueue(() =>
                    {
                        UpdateProgressBar.Value = 45;
                        UpdatePercentText.Text = "45%";
                        UpdateProgressStepLabel.Text = "Auditing Remote Version Manifest...".T();
                    });

                    await Task.Delay(250, token);
                    await CheckForUpdatesInternalAsync(token);
                }
                catch (OperationCanceledException)
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        UpdateStatusLabel.Text = "Update check cancelled.".T();
                        UpdateProgressStepLabel.Text = "Cancelled".T();
                        UpdateDataRateText.Text = "Idle".T();
                        UpdateProgressBar.Value = 0;
                        UpdatePercentText.Text = "0%";
                        UpdateDetailsText.Text = "Check cancelled by user.".T();
                        SetUpdateBadgeState("CDN Connected".T(), "Online");
                    });
                }
                catch (HttpRequestException httpEx)
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        UpdateStatusLabel.Text = "Failed to connect to update repository. Please try again later.".T();
                        UpdateProgressStepLabel.Text = "CDN Offline".T();
                        UpdateDataRateText.Text = "Error".T();
                        UpdateProgressBar.Value = 0;
                        UpdatePercentText.Text = "0%";
                        UpdateDetailsText.Text = $"Connection refused by remote host ({httpEx.StatusCode?.ToString() ?? "Timeout"}).".T();
                        SetUpdateBadgeState("Connection Refused".T(), "Offline");
                        ManualDownloadWebBtn.Visibility = Visibility.Visible;
                        App.MainWindowInstance?.ShowToastNotification("Update Check Failed".T(), "Unable to reach GitHub/CDN update distribution servers.", "Critical");
                    });
                }
                catch (Exception ex)
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        UpdateStatusLabel.Text = "Error checking for updates.".T();
                        UpdateProgressStepLabel.Text = "Error".T();
                        UpdateDataRateText.Text = "Failed".T();
                        UpdateProgressBar.Value = 0;
                        UpdatePercentText.Text = "0%";
                        UpdateDetailsText.Text = ex.Message;
                        SetUpdateBadgeState("Error".T(), "Offline");
                        ManualDownloadWebBtn.Visibility = Visibility.Visible;
                        App.MainWindowInstance?.ShowToastNotification("Update Check Error".T(), ex.Message, "Critical");
                    });
                }
                finally
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        CancelUpdatesBtn.Visibility = Visibility.Collapsed;
                    });
                }
            },
            minDurationMs: 800);
    }

    private async Task CheckForUpdatesInternalAsync(CancellationToken token)
    {
        var updateService = GetUpdateService();
        bool betaEnabled = WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings.BetaUpdates;
        var statusProgress = new Progress<string>(status =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (UpdateDetailsText != null) UpdateDetailsText.Text = status.T();
            });
        });

        var manifestResult = await updateService.CheckForUpdatesAsync(
            betaEnabled,
            WinCarePro.Core.AppConstants.CurrentVersion,
            statusProgress,
            token);

        if (!manifestResult.IsSuccess || manifestResult.Data == null)
        {
            throw new HttpRequestException(manifestResult.Message);
        }

        var manifest = manifestResult.Data;
        string latestVerStr = manifest.VersionString;
        string changelog = manifest.Changelog;
        string currentVerStr = WinCarePro.Core.AppConstants.VersionString;

        if (manifest.HasUpdate)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                UpdateProgressBar.Value = 100;
                UpdatePercentText.Text = "100%";
                UpdateProgressStepLabel.Text = "New Update Available!".T();
                UpdateDataRateText.Text = string.IsNullOrWhiteSpace(manifest.SourceEndpoint) ? "Ready".T() : manifest.SourceEndpoint;
                UpdateStatusLabel.Text = string.Format("WinCare Pro v{0} is available! (Current: v{1})".T(), latestVerStr, currentVerStr);
                UpdateDetailsText.Text = string.IsNullOrEmpty(changelog) ? "Click below to install new version.".T() : changelog;
                SetUpdateBadgeState($"v{latestVerStr} Available".T(), "Syncing");
            });

            // Prompt user via unified Update Dialog
            DispatcherQueue.TryEnqueue(async () =>
            {
                await ShowUpdateDialogAsync(manifest);
            });
        }
        else
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                UpdateProgressBar.Value = 100;
                UpdatePercentText.Text = "100%";
                UpdateProgressStepLabel.Text = "Up to Date".T();
                UpdateDataRateText.Text = "0 KB/s";
                UpdateStatusLabel.Text = string.Format("WinCare Pro is up to date (v{0})".T(), currentVerStr);
                UpdateDetailsText.Text = "You are running the latest official version. All security patches and performance definitions are current.".T();
                SetUpdateBadgeState("CDN Connected".T(), "Online");
                if (UpdateProgressContainer != null) UpdateProgressContainer.Visibility = Visibility.Collapsed;
            });

            App.MainWindowInstance?.ShowToastNotification("No Updates Needed".T(), string.Format("You are running the latest version (v{0}).".T(), currentVerStr), "Success");
        }
    }

    private async Task ShowUpdateDialogAsync(WinCarePro.Infrastructure.Services.AppUpdateManifest manifest)
    {
        try
        {
            var targetXamlRoot = (App.MainWindowInstance?.Content as FrameworkElement)?.XamlRoot ?? this.Content?.XamlRoot;
            if (targetXamlRoot == null) return;

            var result = await UpdateDialogHelper.ShowUpdateAvailableAsync(
                targetXamlRoot,
                ThemeManager.Instance.CurrentTheme,
                manifest.VersionString,
                WinCarePro.Core.AppConstants.VersionString,
                manifest.Changelog,
                "Stable");

            if (result == ContentDialogResult.Primary)
            {
                await DownloadAndInstallUpdateAsync(manifest);
            }
        }
        catch (Exception ex)
        {
            App.MainWindowInstance?.ShowToastNotification("Dialog Error".T(), ex.Message, "Critical");
        }
    }

    private async Task DownloadAndInstallUpdateAsync(WinCarePro.Infrastructure.Services.AppUpdateManifest manifest)
    {
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updateCts = new CancellationTokenSource();
        var token = _updateCts.Token;

        ManualDownloadWebBtn.Visibility = Visibility.Collapsed;
        CancelUpdatesBtn.Visibility = Visibility.Visible;
        if (UpdateProgressContainer != null) UpdateProgressContainer.Visibility = Visibility.Visible;
        CheckUpdatesBtn.IsEnabled = false;

        string version = manifest.VersionString;
        string tempFolder = Path.Combine(Path.GetTempPath(), "WinCareProUpdates");

        try
        {
            UpdateProgressStepLabel.Text = "Downloading Setup Package...".T();
            UpdateStatusLabel.Text = $"Downloading WinCare Pro v{version}...".T();
            SetUpdateBadgeState("Downloading...".T(), "Syncing");

            var progress = new Progress<WinCarePro.Infrastructure.Services.UpdateDownloadProgress>(p =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    string speedStr = $"{FormatHelper.FormatBytes((long)p.BytesPerSecond)}/s";
                    UpdateProgressStepLabel.Text = p.StatusMessage.T();
                    UpdateDataRateText.Text = p.BytesPerSecond > 0 ? speedStr : p.ActiveEndpoint;

                    if (p.TotalBytes > 0)
                    {
                        int percent = (int)Math.Clamp((p.BytesReceived * 100) / p.TotalBytes, 0, 100);
                        UpdateProgressBar.IsIndeterminate = false;
                        UpdateProgressBar.Value = percent;
                        UpdatePercentText.Text = $"{percent}%";
                        UpdateDetailsText.Text = string.Format("{0} of {1} downloaded ({2})".T(),
                            FormatHelper.FormatBytes(p.BytesReceived),
                            FormatHelper.FormatBytes(p.TotalBytes),
                            $"{speedStr} • {p.ActiveEndpoint}");
                    }
                    else
                    {
                        UpdateProgressBar.IsIndeterminate = true;
                        UpdateDetailsText.Text = string.Format("{0} downloaded ({1})".T(),
                            FormatHelper.FormatBytes(p.BytesReceived),
                            p.ActiveEndpoint);
                    }
                });
            });

            var updateService = GetUpdateService();
            var downloadResult = await updateService.DownloadAndVerifyPackageAsync(manifest, tempFolder, progress, token);

            UpdateProgressBar.IsIndeterminate = false;

            if (!downloadResult.IsSuccess || string.IsNullOrWhiteSpace(downloadResult.Data))
            {
                throw new InvalidOperationException(downloadResult.Message);
            }

            string targetFile = downloadResult.Data;

            UpdateProgressBar.Value = 100;
            UpdatePercentText.Text = "100%";
            UpdateProgressStepLabel.Text = "Ready to Install".T();
            UpdateStatusLabel.Text = "Package verified. Launching installer...".T();
            SetUpdateBadgeState("Installing...".T(), "Syncing");

            App.MainWindowInstance?.ShowToastNotification(
                "Update Ready".T(),
                $"WinCare Pro v{version} downloaded and verified successfully. Launching setup...".T(),
                "Success"
            );

            // Execute verified installer with administrative elevation (required by Inno Setup)
            var psi = new ProcessStartInfo
            {
                FileName = targetFile,
                Arguments = "/SP- /VERYSILENT /SUPPRESSMSGBOXES /FORCECLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(targetFile) ?? Environment.SystemDirectory
            };

            Services.Implementations.AuditLogService.RecordAction($"Launched verified setup package for WinCare Pro v{version}", "Updates", "Success");

            // Clean up tray icon so it doesn't linger after process termination
            App.MainWindowInstance?.CleanupTrayIcon();

            // Release single instance mutex so new installer/app can launch smoothly
            App.ReleaseSingleInstanceMutex();

            // Launch setup process
            Process.Start(psi);

            // Important: Must terminate current process completely so Inno Setup can overwrite WinCarePro.exe
            // Application.Current.Exit() fails because AppWindow_Closing intercepts and hides to tray
            Environment.Exit(0);
        }
        catch (OperationCanceledException)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                UpdateStatusLabel.Text = "Download cancelled by user.".T();
                UpdateProgressStepLabel.Text = "Cancelled".T();
                UpdateDataRateText.Text = "Idle".T();
                UpdateProgressBar.Value = 0;
                UpdatePercentText.Text = "0%";
                UpdateDetailsText.Text = "Ready for new update check.".T();
                SetUpdateBadgeState("CDN Connected".T(), "Online");
            });
        }
        catch (Exception ex)
        {
            DispatcherQueue.TryEnqueue(async () =>
            {
                UpdateStatusLabel.Text = "Download or Installation Failed".T();
                UpdateProgressStepLabel.Text = "Failed".T();
                UpdateDataRateText.Text = "Error".T();
                UpdateProgressBar.Value = 0;
                UpdatePercentText.Text = "0%";
                UpdateDetailsText.Text = ex.Message;
                SetUpdateBadgeState("Failed".T(), "Offline");
                ManualDownloadWebBtn.Visibility = Visibility.Visible;
                App.MainWindowInstance?.ShowToastNotification("Update Failed".T(), ex.Message, "Critical");

                var targetXamlRoot = (App.MainWindowInstance?.Content as FrameworkElement)?.XamlRoot ?? this.Content?.XamlRoot;
                if (targetXamlRoot != null)
                {
                    string cleanTag = version.Trim().TrimStart('v', 'V');
                    string releaseTagUrl = string.IsNullOrWhiteSpace(cleanTag)
                        ? "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases"
                        : $"https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/tag/v{cleanTag}";

                    var dialogRes = await UpdateDialogHelper.ShowDownloadFailedAsync(
                        targetXamlRoot,
                        ThemeManager.Instance.CurrentTheme,
                        ex.Message,
                        releaseTagUrl);

                    if (dialogRes == ContentDialogResult.Secondary)
                    {
                        _ = DownloadAndInstallUpdateAsync(manifest);
                    }
                }
            });
        }
        finally
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                CancelUpdatesBtn.Visibility = Visibility.Collapsed;
                CheckUpdatesBtn.IsEnabled = true;
            });
        }
    }
}
