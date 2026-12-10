using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinCarePro.Core.Helpers;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;
using WinCarePro.Presentation.Controls.Dialogs;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;
using WinCarePro.Shared.Components;

namespace WinCarePro.Services.Implementations;

public class DialogService : IDialogService
{
    private XamlRoot? _xamlRoot;
    private DispatcherQueue? _dispatcherQueue;
    private readonly System.Threading.SemaphoreSlim _dialogSemaphore = new(1, 1);

    private XamlRoot? ActiveXamlRoot
    {
        get
        {
            if (_xamlRoot != null && _xamlRoot.IsHostVisible)
            {
                return _xamlRoot;
            }
            return (App.MainWindowInstance?.Content as FrameworkElement)?.XamlRoot;
        }
    }

    public void SetXamlRoot(XamlRoot xamlRoot)
    {
        _xamlRoot = xamlRoot;
        _dispatcherQueue = xamlRoot?.Content?.DispatcherQueue ?? App.MainDispatcherQueue;
    }

    public async Task<CleaningAction> ShowLockingAppsDialogAsync(List<LockingAppInfo> apps)
    {
        var xamlRoot = ActiveXamlRoot;
        if (xamlRoot == null) return CleaningAction.CleanAnyway;

        if (!await _dialogSemaphore.WaitAsync(2000))
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogMessage("DialogService", "Dialog semaphore acquisition timed out after 2000ms");
            return CleaningAction.CleanAnyway;
        }
        try
        {
            // Allow time for previous dialog's closing transition to complete
            await Task.Delay(300);

            var panel = new StackPanel { Spacing = 12 };
            
            var textBlock = new TextBlock 
            { 
                Text = "The following applications are using temporary files:".T(),
                TextWrapping = TextWrapping.Wrap
            };
            panel.Children.Add(textBlock);

            var listPanel = new StackPanel { Spacing = 8, Margin = new Thickness(8, 4, 8, 8) };
            foreach (var app in apps)
            {
                var itemPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
                
                FrameworkElement iconElement;
                if (app.HasIcon && Uri.TryCreate(app.IconPath, UriKind.Absolute, out var iconUri))
                {
                    iconElement = new Image
                    {
                        Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(iconUri),
                        Width = 20,
                        Height = 20,
                        Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }
                else
                {
                    iconElement = new FontIcon
                    {
                        Glyph = "\uE7BA",
                        Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)),
                        FontSize = 14,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }
                itemPanel.Children.Add(iconElement);

                itemPanel.Children.Add(new TextBlock 
                { 
                    Text = $"{app.Name} ({app.ProcessCount} {"processes".T()}) - {app.LockedSizeFormatted}",
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                });

                listPanel.Children.Add(itemPanel);
            }
            panel.Children.Add(listPanel);

            var choiceText = new TextBlock 
            { 
                Text = "What would you like to do?".T(),
                TextWrapping = TextWrapping.Wrap
            };
            panel.Children.Add(choiceText);

            CleaningAction action = CleaningAction.Cancel;

            var restartButton = new Button
            {
                Content = "Clean After Restart".T(),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 4, 0, 0)
            };

            var scrollViewer = new ScrollViewer
            {
                Content = panel,
                MaxHeight = 440,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };

            var currentTheme = WinCarePro.Services.ThemeManager.Instance.CurrentTheme;
            bool isDark = WinCarePro.Services.ThemeManager.Instance.IsDark;

            var dialogBg = isDark
                ? new SolidColorBrush(Windows.UI.Color.FromArgb(248, 22, 25, 34))
                : new SolidColorBrush(Windows.UI.Color.FromArgb(254, 255, 255, 255));
            var dialogBorder = isDark
                ? new SolidColorBrush(Windows.UI.Color.FromArgb(38, 255, 255, 255))
                : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 226, 232, 240));

            var dialog = new ContentDialog
            {
                Title = "Running Applications Detected".T(),
                Content = scrollViewer,
                PrimaryButtonText = "Close Apps & Clean".T(),
                SecondaryButtonText = "Clean Anyway".T(),
                CloseButtonText = "Cancel".T(),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = xamlRoot,
                RequestedTheme = currentTheme,
                Background = dialogBg,
                BorderBrush = dialogBorder,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1)
            };

            if (Application.Current.Resources.TryGetValue("AccentButtonStyle", out var styleObj) && styleObj is Style accentStyle)
            {
                dialog.PrimaryButtonStyle = accentStyle;
            }

            restartButton.Click += (s, e) =>
            {
                action = CleaningAction.ScheduleAfterRestart;
                dialog.Hide();
            };
            panel.Children.Add(restartButton);

            var dialogResult = await dialog.ShowAsync();

            if (dialogResult == ContentDialogResult.None && action == CleaningAction.ScheduleAfterRestart)
            {
                return CleaningAction.ScheduleAfterRestart;
            }

            return dialogResult switch
            {
                ContentDialogResult.Primary => CleaningAction.CloseAndClean,
                ContentDialogResult.Secondary => CleaningAction.CleanAnyway,
                _ => CleaningAction.Cancel
            };
        }
        finally
        {
            _dialogSemaphore.Release();
        }
    }

    public async Task<bool> ShowForceClosePromptAsync(string appName)
    {
        var xamlRoot = ActiveXamlRoot;
        if (xamlRoot == null) return false;

        return await ResultDialogHelper.ShowConfirmAsync(
            xamlRoot,
            "Force Close Application",
            string.Format("{0} did not close normally. Force close?".T(), appName),
            confirmText: "Force Close",
            cancelText: "Cancel",
            isDestructive: true);
    }

    public async Task ShowMessageAsync(string title, string content)
    {
        var xamlRoot = ActiveXamlRoot;
        if (xamlRoot == null) return;

        await ResultDialogHelper.ShowCustomResultDialogAsync(
            xamlRoot,
            ResultDialogType.Info,
            title,
            content,
            primaryButtonText: "OK");
    }

    public async Task<bool> ShowForceUninstallPromptAsync(string appName)
    {
        var xamlRoot = ActiveXamlRoot;
        if (xamlRoot == null) return false;

        return await ResultDialogHelper.ShowConfirmAsync(
            xamlRoot,
            "Uninstaller Failed or Cancelled",
            string.Format("The standard uninstaller for {0} could not be completed. Would you like to perform a Force Uninstall (wipe its residual files and registry entries)?".T(), appName),
            confirmText: "Force Uninstall",
            cancelText: "Cancel",
            isDestructive: true);
    }

    public async Task<bool> ShowConfirmAsync(string title, string message, string confirmText = "Confirm", string cancelText = "Cancel", bool isDestructive = false)
    {
        var xamlRoot = ActiveXamlRoot;
        if (xamlRoot == null) return false;

        return await ResultDialogHelper.ShowConfirmAsync(
            xamlRoot,
            title,
            message,
            confirmText: confirmText,
            cancelText: cancelText,
            isDestructive: isDestructive);
    }

    public async Task ShowSuccessAsync(string title, string message, string? detailLog = null)
    {
        var xamlRoot = ActiveXamlRoot;
        if (xamlRoot == null) return;

        await ResultDialogHelper.ShowSuccessAsync(xamlRoot, title, message, detailLog: detailLog);
    }

    public async Task ShowWarningAsync(string title, string message, string? detailLog = null)
    {
        var xamlRoot = ActiveXamlRoot;
        if (xamlRoot == null) return;

        await ResultDialogHelper.ShowWarningAsync(xamlRoot, title, message, detailLog: detailLog);
    }

    public async Task ShowErrorAsync(string title, string message, string? detailLog = null)
    {
        var xamlRoot = ActiveXamlRoot;
        if (xamlRoot == null) return;

        await ResultDialogHelper.ShowErrorAsync(xamlRoot, title, message, detailLog: detailLog);
    }

    private Task<T> RunOnUIAsync<T>(Func<Task<T>> action)
    {
        var dq = App.MainDispatcherQueue ?? _dispatcherQueue;
        if (dq == null)
        {
            try
            {
                dq = ActiveXamlRoot?.Content?.DispatcherQueue;
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                // Called from non-UI thread without cached DispatcherQueue
            }
        }
        if (dq == null || dq.HasThreadAccess)
            return action();

        var tcs = new TaskCompletionSource<T>();
        if (!dq.TryEnqueue(async () =>
        {
            try
            {
                tcs.TrySetResult(await action());
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        }))
        {
            tcs.TrySetResult(default!);
        }
        return tcs.Task;
    }

    private async Task RunOnUIAsync(Func<Task> action)
    {
        await RunOnUIAsync(async () =>
        {
            await action();
            return true;
        });
    }

    public Task<bool> ShowConfirmModalAsync(ConfirmModalOptions options)
    {
        return RunOnUIAsync(async () =>
        {
            var xamlRoot = ActiveXamlRoot;
            if (xamlRoot == null) return false;

            var msg = string.IsNullOrWhiteSpace(options.BackupStatusText)
                ? options.Message
                : $"{options.Message.T()}\n\n[{options.BackupStatusText.T()}]";

            return await ResultDialogHelper.ShowConfirmAsync(
                xamlRoot,
                options.Title,
                msg,
                confirmText: options.ConfirmText,
                cancelText: options.CancelText,
                isDestructive: options.IsDanger);
        });
    }

    public Task<bool> ShowProgressModalAsync(
        ProgressModalOptions options,
        Func<IProgress<DialogProgressUpdate>, CancellationToken, Task> work)
    {
        return RunOnUIAsync(async () =>
        {
            var xamlRoot = ActiveXamlRoot;
            if (xamlRoot == null) return false;

            if (!await _dialogSemaphore.WaitAsync(3000))
                return false;

            using var cts = new CancellationTokenSource();
            bool completedCleanly = false;

            try
            {
                var statusText = new TextBlock
                {
                    Text = options.InitialStatus.T(),
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 13
                };

                var percentText = new TextBlock
                {
                    Text = options.IsIndeterminate ? string.Empty : "0%",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(percentText, FontNumeralAlignment.Tabular);

                var headerGrid = new Grid { ColumnSpacing = 12 };
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(statusText, 0);
                Grid.SetColumn(percentText, 1);
                headerGrid.Children.Add(statusText);
                headerGrid.Children.Add(percentText);

                var progressBar = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = 100,
                    IsIndeterminate = options.IsIndeterminate,
                    Value = 0,
                    Height = 6
                };

                var detailText = new TextBlock
                {
                    Text = string.Empty,
                    FontSize = 11.5,
                    Opacity = 0.72,
                    TextWrapping = TextWrapping.Wrap,
                    Visibility = Visibility.Collapsed
                };

                var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
                panel.Children.Add(headerGrid);
                panel.Children.Add(progressBar);
                panel.Children.Add(detailText);

                var dialog = AuraModalHelper.CreateThemedDialog(
                    xamlRoot,
                    panel,
                    title: options.Title.T(),
                    closeButtonText: options.AllowCancel ? "Cancel".T() : null);

                if (options.BlockLightDismiss)
                {
                    dialog.Closing += (s, args) =>
                    {
                        if (!completedCleanly && args.Result == ContentDialogResult.None && !cts.IsCancellationRequested)
                        {
                            if (!options.AllowCancel)
                            {
                                args.Cancel = true;
                            }
                            else
                            {
                                cts.Cancel();
                            }
                        }
                    };
                }

                var progress = new Progress<DialogProgressUpdate>(u =>
                {
                    var dq = dialog.DispatcherQueue ?? App.MainDispatcherQueue;
                    void Apply()
                    {
                        if (!string.IsNullOrWhiteSpace(u.StatusText))
                            statusText.Text = u.StatusText;
                        if (!options.IsIndeterminate)
                        {
                            var clamped = Math.Clamp(u.Percent, 0, 100);
                            progressBar.IsIndeterminate = false;
                            progressBar.Value = clamped;
                            percentText.Text = $"{clamped:F0}%";
                        }
                        if (!string.IsNullOrWhiteSpace(u.DetailText))
                        {
                            detailText.Text = u.DetailText;
                            detailText.Visibility = Visibility.Visible;
                        }
                    }

                    if (dq != null && !dq.HasThreadAccess) dq.TryEnqueue(Apply);
                    else Apply();
                });

                var showTask = dialog.ShowAsync().AsTask();
                try
                {
                    await work(progress, cts.Token);
                    completedCleanly = !cts.IsCancellationRequested;
                }
                catch (OperationCanceledException)
                {
                    completedCleanly = false;
                }
                finally
                {
                    dialog.Hide();
                    await showTask;
                }

                return completedCleanly;
            }
            catch (Exception ex)
            {
                CrashLogger.LogException("DialogService.ShowProgressModalAsync", ex);
                return false;
            }
            finally
            {
                _dialogSemaphore.Release();
            }
        });
    }

    public Task<AlertModalResult> ShowAlertModalAsync(AlertModalOptions options)
    {
        return RunOnUIAsync(async () =>
        {
            var xamlRoot = ActiveXamlRoot;
            if (xamlRoot == null) return AlertModalResult.Closed;

            if (!await _dialogSemaphore.WaitAsync(3000))
                return AlertModalResult.Closed;

            try
            {
                var correlationId = string.IsNullOrWhiteSpace(options.CorrelationId)
                    ? Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()
                    : options.CorrelationId;

                bool showUac = options.ShowRunAsAdminButton
                    ?? string.Equals(options.ErrorCode, "OS_PERM_ADMIN_REQUIRED", StringComparison.OrdinalIgnoreCase);

                var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
                panel.Children.Add(new TextBlock
                {
                    Text = options.Message.T(),
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 13
                });

                if (!string.IsNullOrWhiteSpace(options.ErrorCode) || !string.IsNullOrWhiteSpace(correlationId))
                {
                    var codeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    var codeText = string.IsNullOrWhiteSpace(options.ErrorCode)
                        ? $"ID: {correlationId}"
                        : $"{options.ErrorCode} • ID: {correlationId}";

                    var codeBadge = new Border
                    {
                        CornerRadius = new CornerRadius(8),
                        BorderThickness = new Thickness(1),
                        Padding = new Thickness(10, 4, 10, 4),
                        Child = new TextBlock
                        {
                            Text = codeText,
                            FontFamily = new FontFamily("Consolas"),
                            FontSize = 11.5
                        }
                    };
                    var borderBrush = WinCarePro.Services.ThemeManager.ResolveThemeResource<Brush>("AppCardBorder", WinCarePro.Services.ThemeManager.Instance.CurrentTheme);
                    if (borderBrush != null)
                        codeBadge.BorderBrush = borderBrush;

                    var copyBtn = new Button
                    {
                        Content = "Copy".T(),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(10, 4, 10, 4),
                        FontSize = 11.5
                    };
                    copyBtn.Click += (_, _) =>
                    {
                        var dp = new Windows.ApplicationModel.DataTransfer.DataPackage();
                        dp.SetText(codeText);
                        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dp);
                        ShowToast("Copied".T(), codeText, ToastSeverity.Info, 2000);
                    };

                    codeRow.Children.Add(codeBadge);
                    codeRow.Children.Add(copyBtn);
                    panel.Children.Add(codeRow);
                }

                string? primaryText = showUac
                    ? "Run as Administrator".T()
                    : (!string.IsNullOrWhiteSpace(options.RetryButtonText) ? options.RetryButtonText.T() : null);

                string? secondaryText = showUac && !string.IsNullOrWhiteSpace(options.RetryButtonText)
                    ? options.RetryButtonText.T()
                    : null;

                var dialog = AuraModalHelper.CreateThemedDialog(
                    xamlRoot,
                    panel,
                    title: options.Title.T(),
                    closeButtonText: "Close".T(),
                    primaryButtonText: primaryText,
                    secondaryButtonText: secondaryText);

                var res = await AuraModalHelper.ShowSafeAsync(dialog, "DialogService.ShowAlertModalAsync");
                if (res == ContentDialogResult.Primary)
                    return showUac ? AlertModalResult.RunAsAdmin : AlertModalResult.Retry;
                if (res == ContentDialogResult.Secondary)
                    return AlertModalResult.Retry;

                return AlertModalResult.Closed;
            }
            finally
            {
                _dialogSemaphore.Release();
            }
        });
    }

    public Task ShowSuccessModalAsync(SuccessModalOptions options)
    {
        return RunOnUIAsync(async () =>
        {
            var xamlRoot = ActiveXamlRoot;
            if (xamlRoot == null) return;

            var sb = new StringBuilder();
            if (options.ItemsCount.HasValue)
                sb.AppendLine($"Items: {options.ItemsCount.Value:N0}");
            if (options.ReclaimedBytes.HasValue)
                sb.AppendLine($"Reclaimed: {FormatBytes(options.ReclaimedBytes.Value)}");
            if (options.Duration.HasValue)
                sb.AppendLine($"Duration: {options.Duration.Value.TotalSeconds:F1}s");
            if (!string.IsNullOrWhiteSpace(options.DetailLog))
                sb.AppendLine(options.DetailLog);

            var detail = sb.Length > 0 ? sb.ToString().TrimEnd() : null;
            await ResultDialogHelper.ShowSuccessAsync(xamlRoot, options.Title, options.Message, detailLog: detail);
        });
    }

    public void ShowToast(string title, string message, ToastSeverity severity = ToastSeverity.Success, int durationMs = 3500)
    {
        WeakReferenceMessenger.Default.Send(new ToastNotificationMessage(title, message, severity, durationMs));
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1_073_741_824) return $"{bytes / 1_073_741_824.0:F2} GB";
        if (bytes >= 1_048_576) return $"{bytes / 1_048_576.0:F2} MB";
        if (bytes >= 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes} B";
    }
}
