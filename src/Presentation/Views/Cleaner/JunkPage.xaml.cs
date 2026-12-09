using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.ViewModels;
using WinCarePro.Models;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;

using WinCarePro.Core.Helpers;
using WinCarePro.Presentation.Helpers;
using WinCarePro.Shared.Animations;

namespace WinCarePro.Views;

public sealed partial class JunkPage : Page
{
    public JunkViewModel ViewModel { get; }

    public static readonly DependencyProperty WideLayoutVisibilityProperty =
        DependencyProperty.Register(nameof(WideLayoutVisibility), typeof(Visibility), typeof(JunkPage), new PropertyMetadata(Visibility.Visible));

    public Visibility WideLayoutVisibility
    {
        get => (Visibility)GetValue(WideLayoutVisibilityProperty);
        set => SetValue(WideLayoutVisibilityProperty, value);
    }

    private System.ComponentModel.PropertyChangedEventHandler? _propChangedHandler;
    private SizeChangedEventHandler? _sizeChangedHandler;
    private RoutedEventHandler? _loadedHandler;
    private readonly EventHandler _langChangedHandler;

    public JunkPage()
    {
        ViewModel = App.Services.GetRequiredService<JunkViewModel>();
        InitializeComponent();
        this.NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Required;
        this.DataContext = ViewModel;

        _propChangedHandler = (s, e) =>
        {
            if (e.PropertyName == nameof(ViewModel.IsScanning) || e.PropertyName == nameof(ViewModel.IsCleaning))
            {
                this.DispatcherQueue?.TryEnqueue(() => UpdateProgressOverlayState());
            }
        };
        ViewModel.PropertyChanged += _propChangedHandler;

        _loadedHandler = (s, e) =>
        {
            UpdateProgressOverlayState();
            TranslationManager.Instance.Translate(this);
            UpdateResponsiveLayout(this.ActualWidth);

            if (ScanJunkBtn != null) FluidAnimationHelper.ApplyButtonPressPhysics(ScanJunkBtn);
            if (CleanJunkBtn != null) FluidAnimationHelper.ApplyButtonPressPhysics(CleanJunkBtn);
        };
        this.Loaded += _loadedHandler;

        _langChangedHandler = (s, e) =>
        {
            this.DispatcherQueue?.TryEnqueue(() => TranslationManager.Instance.Translate(this));
        };
        TranslationManager.Instance.LanguageChanged += _langChangedHandler;

        _sizeChangedHandler = (s, e) =>
        {
            UpdateResponsiveLayout(e.NewSize.Width);
        };
        this.SizeChanged += _sizeChangedHandler;

        this.Unloaded += (s, e) =>
        {
            this.Loaded -= _loadedHandler;
            TranslationManager.Instance.LanguageChanged -= _langChangedHandler;
            if (_propChangedHandler != null) ViewModel.PropertyChanged -= _propChangedHandler;
            if (_sizeChangedHandler != null) this.SizeChanged -= _sizeChangedHandler;
        };
    }

    private void UpdateResponsiveLayout(double width)
    {
        if (width <= 0) return;

        // 1. Dual-Pane Master-Detail Area (Side-by-side on >= 950px, collapse details on < 950px)
        if (LeftColumn != null && RightColumn != null)
        {
            if (width >= 950)
            {
                LeftColumn.Width = new GridLength(1.15, GridUnitType.Star);
                RightColumn.Width = new GridLength(0.85, GridUnitType.Star);
                WideLayoutVisibility = Visibility.Visible;
            }
            else
            {
                LeftColumn.Width = new GridLength(1, GridUnitType.Star);
                RightColumn.Width = new GridLength(0, GridUnitType.Pixel);
                WideLayoutVisibility = Visibility.Collapsed;
            }
        }

        // 2. Locking Apps Banner Actions (Header responsiveness handled internally by AuraPageHeader)
        if (LockingCol2 != null && LockingActionsPanel != null)
        {
            if (width >= 800)
            {
                LockingCol2.Width = GridLength.Auto;
                Grid.SetRow(LockingActionsPanel, 0);
                Grid.SetColumn(LockingActionsPanel, 2);
                Grid.SetColumnSpan(LockingActionsPanel, 1);
                LockingActionsPanel.Margin = new Thickness(0);
            }
            else
            {
                LockingCol2.Width = new GridLength(0, GridUnitType.Pixel);
                Grid.SetRow(LockingActionsPanel, 1);
                Grid.SetColumn(LockingActionsPanel, 0);
                Grid.SetColumnSpan(LockingActionsPanel, 3);
                LockingActionsPanel.Margin = new Thickness(0, 8, 0, 0);
            }
        }
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Initialize();
        var dialogService = App.Services.GetService<IDialogService>();
        dialogService?.SetXamlRoot(this.XamlRoot);
        TranslationManager.Instance.LanguageChanged -= _langChangedHandler;
        TranslationManager.Instance.LanguageChanged += _langChangedHandler;
        TranslationManager.Instance.Translate(this);
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        TranslationManager.Instance.LanguageChanged -= _langChangedHandler;
        ViewModel.Cleanup();
    }

    private async void OnScanJunkClick(object sender, RoutedEventArgs e)
    {
        var btn = ScanJunkBtn ?? (sender as Button);
        try
        {
            await UiLoadingHelper.ExecuteWithLoadingAsync(
                btn, ScanJunkRing, ScanJunkText, ScanJunkIcon,
                "Scanning Debris...", "Scan Directories",
                async () =>
                {
                    await ViewModel.ScanAsync();
                },
                minDurationMs: 1200);
        }
        finally
        {
            if (btn != null) FluidAnimationHelper.ApplyGlowSparkBurst(btn, 1.05f, 260);
        }

        ViewModel.FinalizeScan();
    }

    private async void OnCleanJunkClick(object sender, RoutedEventArgs e)
    {
        if (this.XamlRoot != null)
        {
            bool confirmed = await WinCarePro.Presentation.Controls.ConfirmDangerDialog.ShowAsync(
                this.XamlRoot,
                WinCarePro.Presentation.Controls.DangerActionCategory.FileDelete,
                "Confirm Junk & Storage Cleanup".T(),
                "Selected temporary and junk files will be permanently removed using SafePathGuard.".T(),
                ViewModel.TotalJunkSize,
                confirmText: "Clean Now".T());
            if (!confirmed) return;
        }

        var btn = CleanJunkBtn ?? (sender as Button);
        if (btn != null) FluidAnimationHelper.ApplyGlowSparkBurst(btn, 1.07f, 350);

        try
        {
            await UiLoadingHelper.ExecuteWithLoadingAsync(
                btn, CleanJunkRing, CleanJunkText, CleanJunkIcon,
                "Cleaning Debris...", "Clean Now",
                async () =>
                {
                    var lockingAppService = App.Services.GetService<ILockingAppService>();
                    var dialogService = App.Services.GetService<IDialogService>();
                    if (lockingAppService != null && dialogService != null)
                    {
                        var apps = await lockingAppService.GetLockingAppsAsync();
                        if (apps.Count > 0)
                        {
                            if (this.XamlRoot != null) dialogService.SetXamlRoot(this.XamlRoot);
                            var action = await dialogService.ShowLockingAppsDialogAsync(apps);
                            if (action == CleaningAction.CloseAndClean)
                            {
                                await ViewModel.CloseAppsOnlyAsync();
                                await ViewModel.CleanAsync();
                            }
                            else if (action == CleaningAction.CleanAnyway)
                            {
                                await ViewModel.CleanAsync();
                            }
                            else if (action == CleaningAction.ScheduleAfterRestart)
                            {
                                await ViewModel.ScheduleCleanupAfterRestartAsync();
                            }
                            return;
                        }
                    }
                    await ViewModel.CleanAsync();
                },
                minDurationMs: 1200,
                restoreIsEnabled: true);
        }
        finally
        {
            if (btn != null) FluidAnimationHelper.ApplyGlowSparkBurst(btn, 1.08f, 320);
        }

        ViewModel.FinalizeClean();

        if (App.MainWindowInstance is MainWindow mw)
        {
            mw.ShowToastFromDb("System Cleanup Complete".T(), "Cleaned files and reclaimed storage successfully.".T(), "Success");
        }
    }

    private void OnJunkSelectionChanged(object sender, RoutedEventArgs e)
    {
        ViewModel.UpdateTotalSize();
    }

    private void OnSelectAllCategoriesClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectAllCategories();
    }

    private void OnDeselectAllCategoriesClick(object sender, RoutedEventArgs e)
    {
        ViewModel.DeselectAllCategories();
    }

    private void OnPresetSafeClick(object sender, RoutedEventArgs e)
    {
        ViewModel.ApplyPreset("Safe");
    }

    private void OnPresetAllClick(object sender, RoutedEventArgs e)
    {
        ViewModel.ApplyPreset("All");
    }

    private void OnDismissLockingAppsClick(object sender, RoutedEventArgs e)
    {
        ViewModel.DismissLockingAlert();
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        ViewModel.OpenSelectedFolder();
    }

    private async void OnExportReportClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn) FluidAnimationHelper.ApplyGlowSparkBurst(btn, 1.05f, 250);
        await ViewModel.ExportReportAsync();
    }

    private void OnSortSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox cb && cb.SelectedIndex >= 0)
        {
            ViewModel.CurrentSort = cb.SelectedIndex switch
            {
                1 => JunkViewModel.JunkSortOption.SizeAsc,
                2 => JunkViewModel.JunkSortOption.NameAsc,
                3 => JunkViewModel.JunkSortOption.NameDesc,
                4 => JunkViewModel.JunkSortOption.SafetyTier,
                _ => JunkViewModel.JunkSortOption.SizeDesc
            };
        }
    }

    public bool IsNot(bool val) => !val;

    public bool CanClean(bool isCleaning, int count, long totalCleanableBytes)
    {
        return !isCleaning && count > 0 && totalCleanableBytes > 0;
    }

    public Style GetScanButtonStyle(bool hasCleanableJunk)
    {
        string key = hasCleanableJunk ? "StandardSecondaryButtonStyle" : "CleanerHeroScanButtonStyle";
        return (Application.Current?.Resources[key] as Style) ?? (Application.Current?.Resources["CleanerHeroScanButtonStyle"] as Style)!;
    }

    public Style GetCleanButtonStyle(bool hasCleanableJunk)
    {
        return (Application.Current?.Resources["CleanerHeroGreenButtonStyle"] as Style)!;
    }

    public Visibility GetCleanButtonVisibility(bool hasCleanableJunk)
    {
        return hasCleanableJunk ? Visibility.Visible : Visibility.Collapsed;
    }

    public string GetScanButtonText(bool hasCleanableJunk)
    {
        return hasCleanableJunk ? "Re-Scan System".T() : "Scan Directories".T();
    }

    public string GetCleanButtonText(bool hasCleanableJunk)
    {
        return hasCleanableJunk ? "Clean Now".T() : "Clean Now".T();
    }

    public string GetSummaryHintText(bool hasCleanableJunk)
    {
        return hasCleanableJunk ? "Ready to Clean — Click 'Clean Now'".T() : "Click 'Scan Directories' to Begin".T();
    }

    public Visibility GetDeckVisibility(bool isCleaning, int count)
    {
        return (!isCleaning && count > 0) ? Visibility.Visible : Visibility.Collapsed;
    }

    public bool GetProgressRingActive(bool scanning, bool cleaning)
    {
        return scanning || cleaning;
    }

    public Visibility GetDetailVisibility(JunkCategory? selectedItem, bool scanning, bool cleaning)
    {
        return (selectedItem != null && !scanning && !cleaning) ? Visibility.Visible : Visibility.Collapsed;
    }

    public Visibility GetProgressVisibility(bool scanning, bool cleaning)
    {
        return (scanning || cleaning) ? Visibility.Visible : Visibility.Collapsed;
    }

    public Visibility GetEmptyVisibility(JunkCategory? selectedItem, bool scanning, bool cleaning)
    {
        return (selectedItem == null && !scanning && !cleaning) ? Visibility.Visible : Visibility.Collapsed;
    }

    public Visibility GetCelebrationVisibility(bool isCelebrationActive)
    {
        return isCelebrationActive ? Visibility.Visible : Visibility.Collapsed;
    }

    public Visibility GetLockedSizeVisibility(long lockedBytes)
    {
        return lockedBytes > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnCloseAppsClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        await ViewModel.CloseLockingAppsAsync();
    }

    private void OnJunkRefreshInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        ViewModel.ScanCommand.Execute(null);
    }

    private void OnJunkEscapeInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.IsScanning)
        {
            args.Handled = true;
            ViewModel.CancelScanCommand.Execute(null);
        }
        else if (!string.IsNullOrWhiteSpace(ViewModel.SearchQuery))
        {
            args.Handled = true;
            ViewModel.ResetFiltersCommand.Execute(null);
        }
    }

    private async void OnJunkDeleteInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!ViewModel.IsScanning && !ViewModel.IsCleaning && ViewModel.Categories.Count > 0)
        {
            args.Handled = true;
            await ViewModel.CleanAsync();
        }
    }

    private void UpdateProgressOverlayState()
    {
        if (ProgressOverlayGrid == null || FadeInProgress == null || FadeOutProgress == null) return;

        bool active = ViewModel.IsScanning || ViewModel.IsCleaning;
        if (active)
        {
            ProgressOverlayGrid.Visibility = Visibility.Visible;
            FadeInProgress.Begin();
        }
        else
        {
            FadeOutProgress.Begin();
        }
    }

    private void FadeOutProgress_Completed(object? sender, object e)
    {
        bool active = ViewModel.IsScanning || ViewModel.IsCleaning;
        if (!active && ProgressOverlayGrid != null)
        {
            ProgressOverlayGrid.Visibility = Visibility.Collapsed;
        }
    }
}
