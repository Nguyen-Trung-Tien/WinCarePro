using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinCarePro.Services;
using WinCarePro.ViewModels;

namespace WinCarePro.Views;

public sealed partial class CleanupDiskPage : Page, IDisposable
{
    public DiskAnalyzerViewModel DiskVm { get; }
    public SmartHealthViewModel SmartVm { get; }

    private string _activeTab = "junk";
    private bool _junkLoaded;
    private bool _diskLoaded;
    private bool _smartLoaded;

    public CleanupDiskPage()
    {
        DiskVm = App.Services.GetRequiredService<DiskAnalyzerViewModel>();
        SmartVm = App.Services.GetRequiredService<SmartHealthViewModel>();
        InitializeComponent();
        this.Unloaded += OnPageUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        string target = e.Parameter is string s && !string.IsNullOrWhiteSpace(s) ? s.ToLowerInvariant() : "junk";
        SelectTab(target);
    }

    public void SelectTab(string tab)
    {
        CancelInactiveTab(_activeTab);
        _activeTab = tab switch
        {
            "disk" => "disk",
            "smart" => "smart",
            _ => "junk"
        };

        var activeStyle = Application.Current.Resources["VibrantPrimaryButtonStyle"] as Style;
        var defaultStyle = Application.Current.Resources["DefaultButtonStyle"] as Style;

        if (BtnTabJunk != null) BtnTabJunk.Style = _activeTab == "junk" ? activeStyle : defaultStyle;
        if (BtnTabDisk != null) BtnTabDisk.Style = _activeTab == "disk" ? activeStyle : defaultStyle;
        if (BtnTabSmart != null) BtnTabSmart.Style = _activeTab == "smart" ? activeStyle : defaultStyle;

        if (JunkFrame != null) JunkFrame.Visibility = _activeTab == "junk" ? Visibility.Visible : Visibility.Collapsed;
        if (DiskAnalyzerPanel != null) DiskAnalyzerPanel.Visibility = _activeTab == "disk" ? Visibility.Visible : Visibility.Collapsed;
        if (SmartHealthPanel != null) SmartHealthPanel.Visibility = _activeTab == "smart" ? Visibility.Visible : Visibility.Collapsed;

        UIElement? activePanel = _activeTab switch
        {
            "disk" => DiskAnalyzerPanel,
            "smart" => SmartHealthPanel,
            _ => JunkFrame
        };
        if (activePanel != null) WinCarePro.Shared.Animations.FluidAnimationHelper.AnimateTabSwitch(activePanel);

        // Lazy-load tab content only when selected
        if (_activeTab == "junk" && !_junkLoaded)
        {
            _junkLoaded = true;
            JunkFrame?.Navigate(typeof(JunkPage));
        }
        else if (_activeTab == "disk" && !_diskLoaded)
        {
            _diskLoaded = true;
            _ = DiskVm.AnalyzeAsync();
        }
        else if (_activeTab == "smart" && !_smartLoaded)
        {
            _smartLoaded = true;
            _ = SmartVm.RefreshAsync();
        }

        TranslationManager.Instance.Translate(this);
    }

    private void CancelInactiveTab(string previousTab)
    {
        if (previousTab == "disk") DiskVm.Cancel();
        else if (previousTab == "smart") SmartVm.Cancel();
    }

    private void OnTabJunkClick(object sender, RoutedEventArgs e) => SelectTab("junk");
    private void OnTabDiskClick(object sender, RoutedEventArgs e) => SelectTab("disk");
    private void OnTabSmartClick(object sender, RoutedEventArgs e) => SelectTab("smart");
    private async void OnAnalyzeDiskClick(object sender, RoutedEventArgs e) => await DiskVm.AnalyzeAsync();
    private async void OnRefreshSmartClick(object sender, RoutedEventArgs e) => await SmartVm.RefreshAsync();

    public bool IsNotBusy(bool isBusy) => !isBusy;

    public static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
        return $"{bytes / 1024.0:F0} KB";
    }

    public static string FormatPercent(double pct) => $"{pct:F1}%";

    private void OnPageUnloaded(object sender, RoutedEventArgs e) => Dispose();

    public void Dispose()
    {
        this.Unloaded -= OnPageUnloaded;
        DiskVm.Dispose();
        SmartVm.Dispose();
        if (JunkFrame?.Content is IDisposable d) d.Dispose();
    }
}
