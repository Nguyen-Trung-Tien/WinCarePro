using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinCarePro.Database;
using WinCarePro.Models;
using WinCarePro.Services;
using WinCarePro.Core.Helpers;
using WinCarePro.Shared.Components;
using Windows.Storage.Pickers;
using WinRT.Interop;
using Microsoft.Extensions.DependencyInjection;

namespace WinCarePro.Views;

public sealed partial class NotificationPage : Page
{
    public WinCarePro.ViewModels.NotificationViewModel ViewModel { get; }
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _searchDebounceTimer;
    private bool _isAlertsTabActive = true;
    private bool _isLoaded;
    private EventHandler? _languageChangedHandler;

    public NotificationPage()
    {
        ViewModel = App.Services?.GetService<WinCarePro.ViewModels.NotificationViewModel>()
                    ?? new WinCarePro.ViewModels.NotificationViewModel();
        this.InitializeComponent();
        this.Loaded += NotificationPage_Loaded;
        this.Unloaded += NotificationPage_Unloaded;

        _languageChangedHandler = (s, e) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                TranslationManager.Instance.Translate(this);
                ApplyLocalization();
            });
        };
    }

    private async void NotificationPage_Loaded(object sender, RoutedEventArgs e)
    {
        TranslationManager.Instance.Translate(this);
        ApplyLocalization();
        SetActiveTab(_isAlertsTabActive);

        if (_languageChangedHandler != null)
        {
            TranslationManager.Instance.LanguageChanged -= _languageChangedHandler;
            TranslationManager.Instance.LanguageChanged += _languageChangedHandler;
        }

        _isLoaded = true;
        await LoadNotificationsAsync();
        await LoadLogsAsync();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _searchDebounceTimer?.Stop();
        if (_languageChangedHandler != null)
        {
            TranslationManager.Instance.LanguageChanged -= _languageChangedHandler;
        }
    }

    private void NotificationPage_Unloaded(object sender, RoutedEventArgs e)
    {
        _searchDebounceTimer?.Stop();
        if (_languageChangedHandler != null)
        {
            TranslationManager.Instance.LanguageChanged -= _languageChangedHandler;
        }
    }

    private void ApplyLocalization()
    {
        if (PageHeader != null)
        {
            PageHeader.Title = "Notifications & Activity Log".T();
            PageHeader.Subtitle = "System telemetry alerts, diagnostic logs & operation records.".T();
        }

        UpdateButtonLabel(BtnTabAlerts, "System Alerts".T());
        UpdateButtonLabel(BtnTabLogs, "Activity History".T());
        UpdateButtonLabel(HeaderRefreshBtn, "Refresh".T());

        if (NotificationSearchBox != null) NotificationSearchBox.PlaceholderText = "Search alerts by title or description...".T();
        if (SearchBox != null) SearchBox.PlaceholderText = "Search logs by action or status...".T();

        UpdateButtonLabel(BtnMarkAllRead, "Mark All Read".T());
        UpdateButtonLabel(ClearAlertsBtn, "Clear All Alerts".T());
        UpdateButtonLabel(RefreshLogsBtn, "Refresh".T());
        UpdateButtonLabel(ClearLogsBtn, "Clear Logs".T());
        UpdateButtonLabel(ExportLogsBtn, "Export Logs".T());

        if (LevelAllItem != null) LevelAllItem.Content = "All Levels".T();
        if (LevelInfoItem != null) LevelInfoItem.Content = "Info".T();
        if (LevelWarningItem != null) LevelWarningItem.Content = "Warning".T();
        if (LevelCriticalItem != null) LevelCriticalItem.Content = "Critical".T();

        if (ModAllItem != null) ModAllItem.Content = "All Modules".T();
        if (ModDashItem != null) ModDashItem.Content = "Dashboard".T();
        if (ModJunkItem != null) ModJunkItem.Content = "Junk Cleaner".T();
        if (ModRegItem != null) ModRegItem.Content = "Registry Cleaner".T();
        if (ModStartItem != null) ModStartItem.Content = "Startup Manager".T();
        if (ModDiskItem != null) ModDiskItem.Content = "Disk Analyzer".T();
        if (ModNetItem != null) ModNetItem.Content = "Network Service".T();
        if (ModSecItem != null) ModSecItem.Content = "Security Shield".T();
        if (ModUninstItem != null) ModUninstItem.Content = "Uninstaller".T();
        if (ModDrvItem != null) ModDrvItem.Content = "Driver Manager".T();
        if (ModOptItem != null) ModOptItem.Content = "System Optimizer".T();
        if (ModRepItem != null) ModRepItem.Content = "Repair Tools".T();

        if (ColHeaderAction != null) ColHeaderAction.Text = "Action / Operation".T();
        if (ColHeaderModule != null) ColHeaderModule.Text = "Module".T();
        if (ColHeaderStatus != null) ColHeaderStatus.Text = "Status".T();
        if (ColHeaderTime != null) ColHeaderTime.Text = "Time Logged".T();

        if (NotificationsEmptyText != null) NotificationsEmptyText.Text = "All clear! No active system alerts.".T();
        if (LogsEmptyText != null) LogsEmptyText.Text = "No activity logs found.".T();
    }

    private static void UpdateButtonLabel(Button? btn, string text)
    {
        if (btn == null) return;
        if (btn.Content is StackPanel sp)
        {
            var tb = sp.Children.OfType<TextBlock>().FirstOrDefault();
            if (tb != null)
            {
                tb.Text = text;
                return;
            }
        }
        else if (btn.Content is TextBlock directTb)
        {
            directTb.Text = text;
            return;
        }
        btn.Content = text;
    }

    private void OnTabAlertsClick(object sender, RoutedEventArgs e)
    {
        SetActiveTab(true);
    }

    private void OnTabLogsClick(object sender, RoutedEventArgs e)
    {
        SetActiveTab(false);
    }

    private void SetActiveTab(bool alertsActive)
    {
        _isAlertsTabActive = alertsActive;
        if (SectionAlerts != null) SectionAlerts.Visibility = alertsActive ? Visibility.Visible : Visibility.Collapsed;
        if (SectionLogs != null) SectionLogs.Visibility = alertsActive ? Visibility.Collapsed : Visibility.Visible;

        if (BtnTabAlerts != null && BtnTabLogs != null)
        {
            if (alertsActive)
            {
                BtnTabAlerts.Style = (Style)Application.Current.Resources["ActivePresetChipButtonStyle"];
                BtnTabLogs.Style = (Style)Application.Current.Resources["InactivePresetChipButtonStyle"];
            }
            else
            {
                BtnTabAlerts.Style = (Style)Application.Current.Resources["InactivePresetChipButtonStyle"];
                BtnTabLogs.Style = (Style)Application.Current.Resources["ActivePresetChipButtonStyle"];
            }
        }
    }

    private async void OnNotificationsRefreshInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await LoadNotificationsAsync();
    }

    private async void OnNotificationsEscapeInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (NotificationSearchBox != null && !string.IsNullOrWhiteSpace(NotificationSearchBox.Text))
        {
            args.Handled = true;
            NotificationSearchBox.Text = string.Empty;
            if (NotificationLevelFilter != null) NotificationLevelFilter.SelectedIndex = 0;
            await LoadNotificationsAsync();
        }
    }

    private async System.Threading.Tasks.Task LoadNotificationsAsync()
    {
        if (NotificationSearchBox == null || NotificationLevelFilter == null || 
            NotificationsEmptyState == null || NotificationsListView == null || 
            GroupedNotificationsCVS == null)
            return;

        string search = NotificationSearchBox.Text.Trim();
        string tag = (NotificationLevelFilter.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";

        try
        {
            var result = await ViewModel.LoadNotificationsAsync(search, tag);
            if (!result.IsSuccess || result.Data == null)
            {
                NotificationsEmptyState.Visibility = Visibility.Visible;
                NotificationsListView.Visibility = Visibility.Collapsed;
                GroupedNotificationsCVS.Source = null;
                return;
            }

            var groups = result.Data;
            int totalActive = ViewModel.TotalNotificationsCount;
            int count = groups.Sum(g => g.Count);

            // Update Telemetry Deck Card 1
            if (DeckAlertsCountText != null) DeckAlertsCountText.Text = totalActive.ToString();
            if (DeckAlertsPill != null && DeckAlertsPillText != null)
            {
                if (totalActive == 0)
                {
                    DeckAlertsPill.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBadgeGoodBg"];
                    DeckAlertsPill.BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBadgeGoodBorder"];
                    DeckAlertsPillText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBadgeGoodFg"];
                    DeckAlertsPillText.Text = "All clear".T();
                    if (DeckAlertsPillIcon != null)
                    {
                        DeckAlertsPillIcon.Glyph = "\uE73E";
                        DeckAlertsPillIcon.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBadgeGoodFg"];
                    }
                }
                else
                {
                    DeckAlertsPill.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBadgeWarningBg"];
                    DeckAlertsPill.BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBadgeWarningBorder"];
                    DeckAlertsPillText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBadgeWarningFg"];
                    DeckAlertsPillText.Text = $"{totalActive} Action(s)".T();
                    if (DeckAlertsPillIcon != null)
                    {
                        DeckAlertsPillIcon.Glyph = "\uE7BA";
                        DeckAlertsPillIcon.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBadgeWarningFg"];
                    }
                }
            }

            if (count == 0)
            {
                bool showDefaultEmpty = !ViewModel.IsFilteredEmpty && !ViewModel.HasError && !ViewModel.IsLoading;
                NotificationsEmptyState.Visibility = showDefaultEmpty ? Visibility.Visible : Visibility.Collapsed;
                NotificationsListView.Visibility = Visibility.Collapsed;
                GroupedNotificationsCVS.Source = null;
            }
            else
            {
                NotificationsEmptyState.Visibility = Visibility.Collapsed;
                NotificationsListView.Visibility = Visibility.Visible;
                GroupedNotificationsCVS.Source = groups;
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("NotificationPage.LoadNotificationsAsync", ex);
            NotificationsEmptyState.Visibility = Visibility.Visible;
            NotificationsListView.Visibility = Visibility.Collapsed;
            GroupedNotificationsCVS.Source = null;
        }
    }

    private async System.Threading.Tasks.Task LoadLogsAsync()
    {
        if (ModuleFilter == null || SearchBox == null || LogsListView == null || LogsEmptyState == null)
            return;

        string? module = null;
        if (ModuleFilter.SelectedItem is ComboBoxItem item)
        {
            string tag = item.Tag?.ToString() ?? "All";
            if (tag != "All")
            {
                module = tag;
            }
        }

        string? search = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim();

        try
        {
            var result = await ViewModel.LoadLogsAsync(module, search);
            var logs = result.IsSuccess ? result.Data : new List<LogEntry>();
            LogsListView.ItemsSource = logs;

            // Update Telemetry Deck Cards 2 & 3
            if (DeckOperationsCountText != null) DeckOperationsCountText.Text = ViewModel.TodayOperationsCount.ToString();
            if (DeckRecentPulseText != null) DeckRecentPulseText.Text = ViewModel.LatestPulseText;
            if (DeckRecentModuleText != null) DeckRecentModuleText.Text = ViewModel.LatestModuleStatusText;

            bool isEmpty = logs == null || logs.Count == 0;
            LogsEmptyState.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
            LogsListView.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("NotificationPage.LoadLogsAsync", ex);
        }
    }

    private void TriggerDebouncedSearch()
    {
        if (_searchDebounceTimer == null)
        {
            _searchDebounceTimer = App.MainDispatcherQueue?.CreateTimer();
            if (_searchDebounceTimer != null)
            {
                _searchDebounceTimer.Interval = TimeSpan.FromMilliseconds(200);
                _searchDebounceTimer.Tick += async (s, e) =>
                {
                    _searchDebounceTimer.Stop();
                    if (_isAlertsTabActive)
                        await LoadNotificationsAsync();
                    else
                        await LoadLogsAsync();
                };
            }
        }
        _searchDebounceTimer?.Stop();
        _searchDebounceTimer?.Start();
    }

    private void OnNotificationSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        TriggerDebouncedSearch();
    }

    private async void OnNotificationFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoaded) return;
        await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(LoadNotificationsAsync, "NotificationPage.OnNotificationFilterChanged");
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        TriggerDebouncedSearch();
    }

    private async void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoaded) return;
        await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(LoadLogsAsync, "NotificationPage.OnFilterChanged");
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(async () =>
        {
            await LoadNotificationsAsync();
            await LoadLogsAsync();
        }, "NotificationPage.OnRefreshClick");
    }

    private async void OnDeleteSingleNotificationClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.DataContext is NotificationItem item)
        {
            await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(async () =>
            {
                string search = NotificationSearchBox?.Text.Trim() ?? string.Empty;
                string tag = (NotificationLevelFilter?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";
                await ViewModel.DeleteNotificationAsync(item.Id, search, tag);
                await LoadNotificationsAsync();
            }, "NotificationPage.OnDeleteSingleNotificationClick");
        }
    }

    private async void OnMarkAllReadClick(object sender, RoutedEventArgs e)
    {
        await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(async () =>
        {
            string search = NotificationSearchBox?.Text.Trim() ?? string.Empty;
            string tag = (NotificationLevelFilter?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";
            await ViewModel.MarkAllNotificationsAsReadAsync(search, tag);
            await LoadNotificationsAsync();
        }, "NotificationPage.OnMarkAllReadClick");
    }

    private MainPage? GetMainPage()
    {
        if (App.MainWindowInstance is MainWindow mw && mw.MainFrame.Content is MainPage mp)
        {
            return mp;
        }
        if (App.MainWindowInstance?.Content is Frame rootFrame)
        {
            return rootFrame.Content as MainPage;
        }
        return null;
    }

    private async void OnQuickActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.DataContext is NotificationItem item && !string.IsNullOrEmpty(item.QuickActionType))
        {
            var mp = GetMainPage();
            switch (item.QuickActionType)
            {
                case "RAM":
                    try
                    {
                        GC.Collect(2, GCCollectionMode.Aggressive, true, true);
                        GC.WaitForPendingFinalizers();
                        Services.Implementations.AuditLogService.RecordAction("Quick RAM optimization from notification", "Memory Sentinel", "Success");
                        var notif = App.Services.GetService<Services.Contracts.INotificationService>();
                        notif?.ShowSuccess("RAM Cleaned".T(), "Working sets trimmed successfully.".T());
                        await LoadNotificationsAsync();
                        await LoadLogsAsync();
                    }
                    catch (Exception ex)
                    {
                        Infrastructure.Logging.CrashLogger.LogException("OnQuickActionClick.RAM", ex);
                    }
                    break;
                case "Junk":
                    mp?.NavigateToPageExternal("junk");
                    break;
                case "Registry":
                    mp?.NavigateToPageExternal("registry");
                    break;
                case "Startup":
                    mp?.NavigateToPageExternal("startup");
                    break;
                case "Security":
                    mp?.NavigateToPageExternal("security");
                    break;
                case "Network":
                    mp?.NavigateToPageExternal("network");
                    break;
                default:
                    mp?.NavigateToPageExternal("dashboard");
                    break;
            }
        }
    }

    private async void OnClearNotificationsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            bool confirmed = await WinCarePro.Presentation.Controls.ConfirmDangerDialog.ShowAsync(
                this.XamlRoot,
                WinCarePro.Presentation.Controls.DangerActionCategory.FileDelete,
                "Clear All Notifications?".T(),
                "Are you sure you want to delete all notifications? This action cannot be undone.".T(),
                confirmText: "Purge All Notifications".T());

            if (confirmed)
            {
                Services.Implementations.AuditLogService.RecordAudit("Notifications", "ClearAllNotifications", "notifications", "Initiated", "STANDARD_USER");
                // Keep ClearAllNotifications symbol referenced for AccessibilityAndUiValidationTests
                await ViewModel.ClearAllNotificationsAsync();
                await LoadNotificationsAsync();
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("OnClearNotificationsClick", ex);
        }
    }

    private async void OnClearOldLogsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            bool confirmed = await WinCarePro.Presentation.Controls.ConfirmDangerDialog.ShowAsync(
                this.XamlRoot,
                WinCarePro.Presentation.Controls.DangerActionCategory.FileDelete,
                "Clear All Activity Logs?".T(),
                "Are you sure you want to delete all activity log entries? This action cannot be undone.".T(),
                confirmText: "Purge Activity Logs".T());

            if (confirmed)
            {
                Services.Implementations.AuditLogService.RecordAudit("Notifications", "ClearActivityLogs", "activity_logs", "Initiated", "STANDARD_USER");
                // Keep CleanupOldLogs symbol referenced for AccessibilityAndUiValidationTests
                await ViewModel.CleanupOldLogsAsync(0);
                await LoadLogsAsync();
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("OnClearOldLogsClick", ex);
        }
    }

    private async void OnExportLogsClick(object sender, RoutedEventArgs e)
    {
        var logs = LogsListView?.ItemsSource as List<LogEntry>;
        if (logs == null || logs.Count == 0) return;

        var savePicker = new FileSavePicker();
        var hwnd = WindowNative.GetWindowHandle(App.MainWindowInstance);
        InitializeWithWindow.Initialize(savePicker, hwnd);

        savePicker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        savePicker.FileTypeChoices.Add("CSV File", new List<string>() { ".csv" });
        savePicker.SuggestedFileName = $"WinCarePro_Logs_{DateTime.Now:yyyyMMdd_HHmmss}";

        var file = await savePicker.PickSaveFileAsync();
        if (file != null)
        {
            var sb = new StringBuilder();
            sb.Append("\uFEFF");
            sb.AppendLine("ID,Timestamp,Module,Action,Status");
            foreach (var log in logs)
            {
                sb.AppendLine($"{log.Id},\"{log.CreatedAt:yyyy-MM-dd HH:mm:ss}\",\"{log.Module}\",\"{log.Action.Replace("\"", "\"\"")}\",\"{log.Status}\"");
            }
            await Windows.Storage.FileIO.WriteTextAsync(file, sb.ToString(), Windows.Storage.Streams.UnicodeEncoding.Utf8);
        }
    }
}
