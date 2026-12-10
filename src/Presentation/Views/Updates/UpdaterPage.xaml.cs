using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.ViewModels;
using WinCarePro.Models;
using WinCarePro.Core.Helpers;
using WinCarePro.Presentation.Helpers;
using WinCarePro.Services;
using WinCarePro.Shared.Components;

namespace WinCarePro.Views;

public sealed partial class UpdaterPage : Page
{
    public UpdaterViewModel ViewModel { get; }
    private SizeChangedEventHandler? _sizeChangedHandler;

    public UpdaterPage()
    {
        ViewModel = App.Services.GetRequiredService<UpdaterViewModel>();
        InitializeComponent();
        this.NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Required;
        this.DataContext = ViewModel;

        _sizeChangedHandler = (s, e) => UpdateResponsiveLayout(e.NewSize.Width);
        this.SizeChanged += _sizeChangedHandler;

        this.Loaded += (s, e) =>
        {
            UpdateResponsiveLayout(this.ActualWidth);
            WinCarePro.Services.TranslationManager.Instance.Translate(this);
            this.DispatcherQueue?.TryEnqueue(() => WinCarePro.Services.TranslationManager.Instance.Translate(this));
        };
        this.Unloaded += OnUnloaded;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_sizeChangedHandler != null) this.SizeChanged -= _sizeChangedHandler;
        WinCarePro.Services.TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
        ViewModel?.Cleanup();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        UpdateResponsiveLayout(this.ActualWidth);
        ViewModel.Initialize();
        WinCarePro.Services.TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
        WinCarePro.Services.TranslationManager.Instance.LanguageChanged += OnLanguageChanged;
        WinCarePro.Services.TranslationManager.Instance.Translate(this);
        this.DispatcherQueue?.TryEnqueue(() => WinCarePro.Services.TranslationManager.Instance.Translate(this));
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        WinCarePro.Services.TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
        ViewModel.Cleanup();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            WinCarePro.Services.TranslationManager.Instance.Translate(this);
            ViewModel.ApplyFilters();
        });
    }

    private void OnUpdaterRefreshInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!ViewModel.IsBusy)
        {
            args.Handled = true;
            ViewModel.ScanUpdatesCommand.Execute(null);
        }
    }

    private void OnUpdaterEscapeInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.IsBusy)
        {
            args.Handled = true;
            ViewModel.CancelOperationsCommand.Execute(null);
        }
        else if (!string.IsNullOrWhiteSpace(ViewModel.SearchText) || !ViewModel.SelectedStatusFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            args.Handled = true;
            ViewModel.ResetFiltersCommand.Execute(null);
        }
    }

    private async void OnScanUpdatesClick(object sender, RoutedEventArgs e)
    {
        var btn = ScanUpdatesBtn ?? (sender as Button);
        if (btn != null) WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyGlowSparkBurst(btn, 1.06f, 300);
        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, ScanUpdatesRing, ScanUpdatesText, null,
            "Scanning Updates...", "Scan Updates",
            async () =>
            {
                await ViewModel.ScanUpdatesAsync();
                WinCarePro.Services.TranslationManager.Instance.Translate(this);
            },
            minDurationMs: 1200);
    }

    private async void OnUpdateAllClick(object sender, RoutedEventArgs e)
    {
        var btn = UpdateAllBtn ?? (sender as Button);
        if (btn != null) WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyGlowSparkBurst(btn, 1.06f, 300);
        
        bool hasSelection = ViewModel.HasSelectedUpdates;
        string loadingMsg = hasSelection ? "Updating Selected..." : "Updating All...";
        string idleMsg = "Update All Apps";

        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, UpdateAllRing, UpdateAllText, null,
            loadingMsg, idleMsg,
            async () =>
            {
                if (hasSelection)
                    await ViewModel.UpdateSelectedAppsAsync();
                else
                    await ViewModel.UpdateAllAppsAsync();
            },
            minDurationMs: 1200);
    }

    private async void OnUpdateSelectedClick(object sender, RoutedEventArgs e)
    {
        await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(
            () => ViewModel.UpdateSelectedAppsAsync(),
            "UpdaterPage.OnUpdateSelectedClick");
    }

    private async void OnUpdateSingleClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.DataContext is SoftwareUpdateInfo app)
        {
            await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(
                () => ViewModel.UpdateSingleAppAsync(app),
                "UpdaterPage.OnUpdateSingleClick");
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        ViewModel.CancelOperations();
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SetAllSelection(true);
    }

    private void OnDeselectAllClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SetAllSelection(false);
    }

    private void OnMasterSelectAllChanged(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb)
        {
            ViewModel.SetAllSelection(cb.IsChecked == true);
        }
    }

    private void OnFilterPivotSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is Pivot pivot && pivot.SelectedItem is PivotItem item && item.Tag is string tag)
        {
            ViewModel.SelectedStatusFilter = tag;
        }
    }

    private void OnFilterAllClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectedStatusFilter = "All";
    }

    private void OnFilterPendingClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectedStatusFilter = "Pending";
    }

    private void OnFilterUpdatingClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectedStatusFilter = "Updating";
    }

    private void OnFilterCompletedClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectedStatusFilter = "Completed";
    }

    public bool IsFilterSelected(string currentFilter, string targetFilter) => string.Equals(currentFilter, targetFilter, StringComparison.OrdinalIgnoreCase);

    public bool CanUpdateSelected(bool hasSelected, bool isBusy) => hasSelected && !isBusy;

    public Visibility HasItemsVisibility(int count, bool isBusy) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility IsListNotEmpty(int count, bool isBusy) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility IsListEmpty(int count, bool isBusy) => (count == 0 && !isBusy) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility IsListLoading(int count, bool isBusy) => (count == 0 && isBusy) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility HasPendingUpdatesVisibility(int pendingCount, bool isBusy) => (pendingCount > 0 && !isBusy) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility HasNoPendingUpdatesVisibility(int pendingCount) => (pendingCount <= 0) ? Visibility.Visible : Visibility.Collapsed;

    private void UpdateResponsiveLayout(double width)
    {
        if (width <= 0) return;

        // 1. Toolbar & Search Box Responsive Stacking (Header responsiveness handled by AuraPageHeader)
        if (ToolbarCol0 != null && ToolbarCol1 != null && ToolbarActionsPanel != null)
        {
            if (width >= 780)
            {
                ToolbarCol0.Width = new GridLength(1, GridUnitType.Star);
                ToolbarCol1.Width = GridLength.Auto;
                Grid.SetRow(ToolbarActionsPanel, 0);
                Grid.SetColumn(ToolbarActionsPanel, 1);
                ToolbarActionsPanel.Margin = new Thickness(0);
                ToolbarActionsPanel.HorizontalAlignment = HorizontalAlignment.Right;
            }
            else
            {
                ToolbarCol0.Width = new GridLength(1, GridUnitType.Star);
                ToolbarCol1.Width = new GridLength(0, GridUnitType.Pixel);
                Grid.SetRow(ToolbarActionsPanel, 1);
                Grid.SetColumn(ToolbarActionsPanel, 0);
                ToolbarActionsPanel.Margin = new Thickness(0, 8, 0, 0);
                ToolbarActionsPanel.HorizontalAlignment = HorizontalAlignment.Left;
            }
        }
    }

    public string GetUpdateAllButtonText(int pendingCount)
    {
        if (pendingCount <= 0) return "Update All Apps";
        return $"Update All ({pendingCount})";
    }

    public Brush GetBrushFromHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) 
            return new SolidColorBrush(Microsoft.UI.Colors.Gray);
        
        try
        {
            string cleanHex = hex.Replace("#", "").Trim();
            byte a = 255;
            byte r = 0, g = 0, b = 0;
            
            if (cleanHex.Length == 8)
            {
                a = Convert.ToByte(cleanHex.Substring(0, 2), 16);
                r = Convert.ToByte(cleanHex.Substring(2, 2), 16);
                g = Convert.ToByte(cleanHex.Substring(4, 2), 16);
                b = Convert.ToByte(cleanHex.Substring(6, 2), 16);
            }
            else if (cleanHex.Length == 6)
            {
                r = Convert.ToByte(cleanHex.Substring(0, 2), 16);
                g = Convert.ToByte(cleanHex.Substring(2, 2), 16);
                b = Convert.ToByte(cleanHex.Substring(4, 2), 16);
            }
            return new SolidColorBrush(Windows.UI.Color.FromArgb(a, r, g, b));
        }
        catch
        {
            return new SolidColorBrush(Microsoft.UI.Colors.Gray);
        }
    }

    public double GetSecurityRating(int count)
    {
        if (count <= 0) return 100.0;
        return Math.Max(100.0 - count * 15.0, 20.0);
    }

    public string GetSecurityRatingText(int count)
    {
        if (count <= 0) return "100";
        return $"{Math.Max(100 - count * 15, 20)}";
    }

    public bool IsNot(bool val) => !val;

    public Visibility EmptyStateVisibility(int count, bool isBusy) =>
        (count == 0 && !isBusy) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility HasTextVisibility(string? text) => !string.IsNullOrWhiteSpace(text) ? Visibility.Visible : Visibility.Collapsed;

    public string GetSpeedDisplay(string? speed) => string.IsNullOrWhiteSpace(speed) ? "" : $"•  {speed}";

    public string GetPercentText(int percent) => percent > 0 ? $"{Math.Clamp(percent, 0, 100)}%" : "";

    private async void OnBackupDriversClick(object sender, RoutedEventArgs e)
    {
        var dialogService = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<WinCarePro.Services.Contracts.IDialogService>(App.Services);
        var result = await ViewModel.BackupDriversAsync();
        if (result.Success)
        {
            await dialogService.ShowSuccessModalAsync(new WinCarePro.Core.Models.SuccessModalOptions(
                Title: "Driver Backup Completed",
                Message: result.Message,
                DetailLog: $"Saved Location:\n{result.BackupPath}"));
        }
        else
        {
            await dialogService.ShowWarningAsync(
                "Driver Backup Alert",
                result.Message);
        }
    }

    private async void OnRestoreDriversClick(object sender, RoutedEventArgs e)
    {
        string defaultDir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "WinCarePro_DriverBackups");

        var dialogService = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<WinCarePro.Services.Contracts.IDialogService>(App.Services);
        if (!System.IO.Directory.Exists(defaultDir))
        {
            await dialogService.ShowWarningAsync(
                "Restore Drivers",
                "No driver backup directory found at default location:\n" + defaultDir);
            return;
        }

        var subDirs = System.IO.Directory.GetDirectories(defaultDir);
        string targetDir = subDirs.Length > 0 ? subDirs.OrderByDescending(d => d).First() : defaultDir;

        bool confirmed = await WinCarePro.Presentation.Controls.ConfirmDangerDialog.ShowAsync(
            this.XamlRoot,
            WinCarePro.Presentation.Controls.DangerActionCategory.ServiceControl,
            "Restore Hardware Drivers".T(),
            "Are you sure you want to restore drivers from the latest backup folder?".T(),
            targetDir,
            isBackupCreated: true,
            backupStatusText: "Driver backup directory verified".T(),
            confirmText: "Restore Now".T());

        if (confirmed)
        {
            Services.Implementations.AuditLogService.RecordAudit("DriverBackup", "RestoreDrivers", targetDir, "Initiated", "ON_DEMAND_ELEVATION");
            var result = await ViewModel.RestoreDriversAsync(targetDir);
            if (result.Success)
            {
                await dialogService.ShowSuccessModalAsync(new WinCarePro.Core.Models.SuccessModalOptions(
                    Title: "Restore Complete",
                    Message: result.Message));
            }
            else
            {
                await dialogService.ShowAlertModalAsync(new WinCarePro.Core.Models.AlertModalOptions(
                    Title: "Restore Result",
                    Message: result.Message,
                    ErrorCode: "DRV_RESTORE_FAILED"));
            }
        }
    }
}
