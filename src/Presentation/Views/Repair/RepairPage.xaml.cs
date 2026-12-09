using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.ViewModels;
using WinCarePro.Core.Helpers;
using WinCarePro.Presentation.Helpers;
using WinCarePro.Shared.Components;
using WinCarePro.Services;

namespace WinCarePro.Views;

public sealed partial class RepairPage : Page
{
    public RepairViewModel ViewModel { get; }
    private readonly System.ComponentModel.PropertyChangedEventHandler _vmPropertyChangedHandler;

    public RepairPage()
    {
        ViewModel = App.Services?.GetService<RepairViewModel>() ?? new RepairViewModel();
        InitializeComponent();
        this.NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Required;
        this.DataContext = ViewModel;

        _vmPropertyChangedHandler = (s, e) =>
        {
            if (e.PropertyName == nameof(ViewModel.IsBusy) || e.PropertyName == nameof(ViewModel.IsScanningDiagnostics))
            {
                DispatcherQueue?.TryEnqueue(UpdateProgressOverlayState);
            }
        };
        ViewModel.PropertyChanged += _vmPropertyChangedHandler;

        this.Loaded += (s, e) =>
        {
            UpdateProgressOverlayState();
            TranslationManager.Instance.Translate(this);
            if (ScanDiagnosticsBtn != null) WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyButtonPressPhysics(ScanDiagnosticsBtn);
            if (FixSelectedBtn != null)
            {
                WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyButtonPressPhysics(FixSelectedBtn);
                WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyShimmerEffect(FixSelectedBtn);
            }
            if (CancelHeaderBtn != null) WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyButtonPressPhysics(CancelHeaderBtn);
        };

        TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
        TranslationManager.Instance.LanguageChanged += OnLanguageChanged;

        Windows.Foundation.TypedEventHandler<FrameworkElement, object> themeChangedHandler = (s, e) =>
        {
            DispatcherQueue?.TryEnqueue(() =>
            {
                Bindings.Update();
            });
        };
        this.ActualThemeChanged += themeChangedHandler;

        this.Unloaded += (s, e) =>
        {
            if (ViewModel != null) ViewModel.PropertyChanged -= _vmPropertyChangedHandler;
            TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
            this.ActualThemeChanged -= themeChangedHandler;
            if (FixSelectedBtn != null) WinCarePro.Shared.Animations.FluidAnimationHelper.StopShimmerEffect(FixSelectedBtn);
        };
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        DispatcherQueue?.TryEnqueue(() =>
        {
            TranslationManager.Instance.Translate(this);
            Bindings.Update();
        });
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel?.Initialize();
        if (ViewModel != null)
        {
            ViewModel.PropertyChanged -= _vmPropertyChangedHandler;
            ViewModel.PropertyChanged += _vmPropertyChangedHandler;
        }
        this.DataContext = ViewModel;
        this.Bindings.Update();
        SetActiveTab(ViewModel?.ActiveTab ?? "diagnostics");
        TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
        TranslationManager.Instance.LanguageChanged += OnLanguageChanged;
        TranslationManager.Instance.Translate(this);
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
        if (ViewModel != null)
        {
            ViewModel.PropertyChanged -= _vmPropertyChangedHandler;
            if (ViewModel.IsBusy)
            {
                ViewModel.CancelCurrentOperation();
            }
            ViewModel.Cleanup();
        }
    }

    public void OnTabDiagnosticsClick(object sender, RoutedEventArgs e) => SetActiveTab("diagnostics");
    public void OnTabSfcDismClick(object sender, RoutedEventArgs e) => SetActiveTab("sfcdism");
    public void OnTabRegistryClick(object sender, RoutedEventArgs e) => SetActiveTab("registry");
    public void OnTabNetworkClick(object sender, RoutedEventArgs e) => SetActiveTab("network");

    private Style? _accentStyle;
    private Style? _defaultStyle;

    private Style? GetButtonStyle(string key)
    {
        if (Application.Current.Resources.TryGetValue(key, out var styleObj) && styleObj is Style style)
        {
            return style;
        }
        return null;
    }

    private void SetActiveTab(string tabName)
    {
        if (ViewModel != null)
        {
            ViewModel.ActiveTab = tabName;
        }

        _accentStyle ??= GetButtonStyle("VibrantPrimaryButtonStyle") ?? GetButtonStyle("AccentButtonStyle");
        _defaultStyle ??= GetButtonStyle("DefaultButtonStyle");

        if (BtnTabDiagnostics != null) BtnTabDiagnostics.Style = tabName == "diagnostics" ? _accentStyle : _defaultStyle;
        if (BtnTabSfcDism != null) BtnTabSfcDism.Style = tabName == "sfcdism" ? _accentStyle : _defaultStyle;
        if (BtnTabRegistry != null) BtnTabRegistry.Style = tabName == "registry" ? _accentStyle : _defaultStyle;
        if (BtnTabNetwork != null) BtnTabNetwork.Style = tabName == "network" ? _accentStyle : _defaultStyle;

        if (SectionDiagnostics != null) SectionDiagnostics.Visibility = tabName == "diagnostics" ? Visibility.Visible : Visibility.Collapsed;
        if (SectionSfcDism != null) SectionSfcDism.Visibility = tabName == "sfcdism" ? Visibility.Visible : Visibility.Collapsed;
        if (SectionRegistry != null) SectionRegistry.Visibility = tabName == "registry" ? Visibility.Visible : Visibility.Collapsed;
        if (SectionNetwork != null) SectionNetwork.Visibility = tabName == "network" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateProgressOverlayState()
    {
        if (LoadingOverlayGrid == null || FadeInLoading == null || FadeOutLoading == null) return;

        bool isLoading = ViewModel?.IsBusy == true || ViewModel?.IsScanningDiagnostics == true;
        if (isLoading)
        {
            FadeOutLoading.Stop();
            LoadingOverlayGrid.Visibility = Visibility.Visible;
            FadeInLoading.Begin();
        }
        else if (LoadingOverlayGrid.Visibility == Visibility.Visible)
        {
            FadeInLoading.Stop();
            FadeOutLoading.Begin();
        }
    }

    private void FadeOutLoading_Completed(object? sender, object e)
    {
        bool isLoading = ViewModel?.IsBusy == true || ViewModel?.IsScanningDiagnostics == true;
        if (!isLoading && LoadingOverlayGrid != null)
        {
            FadeOutLoading.Stop();
            LoadingOverlayGrid.Opacity = 0;
            LoadingOverlayGrid.Visibility = Visibility.Collapsed;
        }
    }

    private void OnRepairRefreshInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel != null && !ViewModel.IsBusy)
        {
            args.Handled = true;
            ViewModel.ScanDiagnosticsCommand.Execute(null);
        }
    }

    private void OnRepairEscapeInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel != null && ViewModel.IsBusy)
        {
            args.Handled = true;
            ViewModel.CancelOperationCommand.Execute(null);
        }
    }

    private async void OnScanDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;
        var btn = ScanDiagnosticsBtn ?? (sender as Button);
        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, ScanDiagRing, ScanDiagText, ScanDiagIcon,
            "Scanning Diagnostics...", "Scan Diagnostics",
            async () =>
            {
                await ViewModel.RunDiagnosticsScanAsync();
            },
            minDurationMs: 1000);
    }

    private async void OnFixSelectedClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;
        bool isAutoRepair = (sender as Button) == AutoRepairBtn;
        var btn = (sender as Button) ?? FixSelectedBtn ?? AutoRepairBtn;
        var ring = isAutoRepair ? AutoRepairRing : FixSelectedRing;
        var text = isAutoRepair ? AutoRepairText : FixSelectedText;
        var icon = isAutoRepair ? null : FixSelectedIcon;
        string origText = isAutoRepair ? "Auto-Repair Selected Issues" : "Fix Selected";

        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, ring, text, icon,
            "Repairing Issues...", origText,
            async () =>
            {
                await ViewModel.FixAllSelectedIssuesAsync();
            },
            minDurationMs: 1000);

        if (btn != null)
        {
            WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyGlowSparkBurst(btn, 1.08f, 320);
        }
    }

    private async void OnFixSingleIssueClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel != null && (sender as Button)?.DataContext is DiagnosticIssueItem item)
        {
            await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(
                () => ViewModel.FixSingleIssueAsync(item),
                "RepairPage.OnFixSingleIssueClick");
        }
    }

    private void OnCancelOperationClick(object sender, RoutedEventArgs e)
    {
        ViewModel?.CancelCurrentOperation();
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        ViewModel?.SelectAllIssues();
    }

    private void OnDeselectAllClick(object sender, RoutedEventArgs e)
    {
        ViewModel?.DeselectAllIssues();
    }

    private void OnFilterCategoryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel != null && sender is ComboBox cb && cb.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            ViewModel.SelectedFilterCategory = tag;
        }
    }

    private async void OnRepairRegistryPoliciesClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;
        await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(
            () => ViewModel.RepairRegistryPoliciesAsync(),
            "RepairPage.OnRepairRegistryPoliciesClick");
    }

    private async void OnCreateRestorePointClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null || ViewModel.IsBusy) return;
        await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(
            () => ViewModel.CreateRestorePointAsync(),
            "RepairPage.OnCreateRestorePointClick");
    }

    private async void OnRepairNetworkStackClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null || ViewModel.IsBusy) return;
        await WinCarePro.Core.Helpers.SafeAsyncExtensions.RunSafeAsync(
            () => ViewModel.RepairNetworkStackAsync(),
            "RepairPage.OnRepairNetworkStackClick");
    }

    private async void OnSfcScanClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;
        var btn = SfcScanBtn ?? (sender as Button);
        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, SfcScanRing, SfcScanText, null,
            "Running SFC Verify...", "SFC Verify",
            async () =>
            {
                await ViewModel.RunSfcScanAsync(false);
            },
            minDurationMs: 1000);
    }

    private async void OnSfcRepairClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;
        var btn = SfcRepairBtn ?? (sender as Button);
        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, SfcRepairRing, SfcRepairText, null,
            "Repairing System Files...", "SFC Repair",
            async () =>
            {
                await ViewModel.RunSfcScanAsync(true);
            },
            minDurationMs: 1000);
    }

    private async void OnDismCheckClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;
        var btn = DismCheckBtn ?? (sender as Button);
        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, DismCheckRing, DismCheckText, null,
            "Checking DISM Health...", "DISM Check",
            async () =>
            {
                await ViewModel.RunDismOperationAsync("checkhealth");
            },
            minDurationMs: 1000);
    }

    private async void OnDismScanClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;
        var btn = DismScanBtn ?? (sender as Button);
        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, DismScanRing, DismScanText, null,
            "Scanning DISM Health...", "DISM Scan",
            async () =>
            {
                await ViewModel.RunDismOperationAsync("scanhealth");
            },
            minDurationMs: 1000);
    }

    private async void OnDismRestoreClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;
        var btn = DismRestoreBtn ?? (sender as Button);
        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, DismRestoreRing, DismRestoreText, null,
            "Restoring DISM Health...", "DISM Restore",
            async () =>
            {
                await ViewModel.RunDismOperationAsync("restorehealth");
            },
            minDurationMs: 1000);
    }

    private async void OnDismCleanClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel == null) return;

        var confirmed = await WinCarePro.Presentation.Controls.ConfirmDangerDialog.ShowAsync(
            XamlRoot,
            WinCarePro.Presentation.Controls.DangerActionCategory.FileDelete,
            "Clean WinSxS Component Store".T(),
            "Clean WinSxS Confirm Message".T(),
            "DISM /StartComponentCleanup",
            confirmText: "Start Component Cleanup".T());
        if (!confirmed) return;
        Services.Implementations.AuditLogService.RecordAudit("SystemRepair", "DismStartComponentCleanup", "WinSxS", "Initiated", "ON_DEMAND_ELEVATION");

        var btn = DismCleanBtn ?? (sender as Button);
        await UiLoadingHelper.ExecuteWithLoadingAsync(
            btn, DismCleanRing, DismCleanText, null,
            "Cleaning Component Store...", "Clean WinSxS",
            async () =>
            {
                await ViewModel.RunDismOperationAsync("startcomponentcleanup");
            },
            minDurationMs: 1000);
    }

    private async void OnResetUpdateClick(object sender, RoutedEventArgs e)
    {
        var confirmed = await WinCarePro.Presentation.Controls.ConfirmDangerDialog.ShowAsync(
            XamlRoot,
            WinCarePro.Presentation.Controls.DangerActionCategory.ServiceControl,
            "Reset Windows Update Components".T(),
            "Reset Windows Update Confirm Message".T(),
            "wuauserv / SoftwareDistribution",
            confirmText: "Reset Components Now".T());
        if (!confirmed) return;
        Services.Implementations.AuditLogService.RecordAudit("SystemRepair", "ResetWindowsUpdate", "wuauserv", "Initiated", "ON_DEMAND_ELEVATION");

        try 
        { 
            if (ViewModel != null) await ViewModel.RepairWindowsUpdateAsync(); 
        } 
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("RepairPage.OnFixWindowsUpdateClick", ex);
        }
    }

    private async void OnRestoreServicesClick(object sender, RoutedEventArgs e)
    {
        var confirmed = await WinCarePro.Presentation.Controls.ConfirmDangerDialog.ShowAsync(
            XamlRoot,
            WinCarePro.Presentation.Controls.DangerActionCategory.ServiceControl,
            "Restore Core System Services".T(),
            "Restore Core Services Confirm Message".T(),
            "Protected Core Services (ServiceSafetyService)",
            confirmText: "Restore Defaults Now".T());
        if (!confirmed) return;
        Services.Implementations.AuditLogService.RecordAudit("StartupServices", "RestoreCoreServices", "SystemServices", "Initiated", "ON_DEMAND_ELEVATION");

        try 
        { 
            if (ViewModel != null) await ViewModel.RepairServicesConfigAsync(); 
        } 
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("RepairPage.OnRestoreServicesClick", ex);
        }
    }

    public bool IsNot(bool val) => !val;

    public bool CanFixSelected(int count, bool isBusy) => count > 0 && !isBusy;

    public Visibility EmptyStateVisibility(int count, bool isBusy) =>
        (count == 0 && !isBusy) ? Visibility.Visible : Visibility.Collapsed;

    public string GetProgressText(int percent) => $"{percent}%";

    public Microsoft.UI.Xaml.Media.Brush GetRestrictionColor(int count)
    {
        return count > 0 
            ? new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)) // Red
            : new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129)); // Green
    }

    public Microsoft.UI.Xaml.Media.Brush GetScoreColor(int score)
    {
        if (score >= 90) return new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 16, 185, 129)); // Green
        if (score >= 70) return new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 245, 158, 11)); // Amber
        return new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 239, 68, 68)); // Red
    }

    public string GetScoreText(int score) => $"{score} / 100";
}


