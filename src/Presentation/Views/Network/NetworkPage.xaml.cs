using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Extensions.DependencyInjection;
using Windows.ApplicationModel.DataTransfer;
using WinCarePro.ViewModels;
using WinCarePro.Models;
using WinCarePro.Services;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Views;

public sealed partial class NetworkPage : Page
{
    public NetworkViewModel ViewModel { get; }
    private readonly System.ComponentModel.PropertyChangedEventHandler _vmPropertyChangedHandler;
    public string[] DohProviders { get; } = new[] { "Cloudflare", "Google", "AdGuard", "NextDNS" };

    public NetworkPage()
    {
        ViewModel = App.Services?.GetService<NetworkViewModel>() ?? new NetworkViewModel();
        InitializeComponent();
        this.NavigationCacheMode = NavigationCacheMode.Required;
        this.DataContext = ViewModel;

        _vmPropertyChangedHandler = (s, e) =>
        {
            if (e.PropertyName == nameof(ViewModel.ConsoleOutput))
            {
                DispatcherQueue?.TryEnqueue(() =>
                {
                    try
                    {
                        TerminalScrollViewer?.ChangeView(null, TerminalScrollViewer.ScrollableHeight, null);
                    }
                    catch (Exception ex)
                    {
                        CrashLogger.LogException("NetworkPage.ConsoleOutputScroll", ex);
                    }
                });
            }
        };
        ViewModel.PropertyChanged += _vmPropertyChangedHandler;

        this.Loaded += OnPageLoaded;
        this.Unloaded += OnPageUnloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            ViewModel.Initialize();
            ViewModel.PropertyChanged -= _vmPropertyChangedHandler;
            ViewModel.PropertyChanged += _vmPropertyChangedHandler;

            if (MainPivot != null)
            {
                MainPivot.SelectedIndex = ViewModel.ActiveTab switch
                {
                    "quality" => 0,
                    "dns" => 1,
                    "ports" => 2,
                    "repairs" => 3,
                    _ => 0
                };
            }

            InitDohComboBox();
            TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
            TranslationManager.Instance.LanguageChanged += OnLanguageChanged;
            TranslationManager.Instance.Translate(this);
            this.Bindings.Update();
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkPage.OnNavigatedTo", ex);
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        try
        {
            ViewModel.CancelSpeedTest();
            ViewModel.Cleanup();
            TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkPage.OnNavigatedFrom", ex);
        }
    }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            TranslationManager.Instance.Translate(this);
            TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
            TranslationManager.Instance.LanguageChanged += OnLanguageChanged;
            InitDohComboBox();

            if (NetworkRefreshBtn != null)
            {
                WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyButtonPressPhysics(NetworkRefreshBtn);
            }
            if (MainPivot != null)
            {
                WinCarePro.Shared.Animations.FluidAnimationHelper.ApplyStaggeredEntrance(new UIElement[] { MainPivot }, 25, 10f);
            }
            ViewModel.SpeedTestLiveSamples.CollectionChanged -= OnSpeedSamplesChanged;
            ViewModel.SpeedTestLiveSamples.CollectionChanged += OnSpeedSamplesChanged;
            _ = ViewModel.LoadSpeedTestHistoryAsync();
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkPage.OnPageLoaded", ex);
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        try
        {
            ViewModel.CancelSpeedTest();
            ViewModel.SpeedTestLiveSamples.CollectionChanged -= OnSpeedSamplesChanged;
            TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
            ViewModel.PropertyChanged -= _vmPropertyChangedHandler;
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkPage.OnPageUnloaded", ex);
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        DispatcherQueue?.TryEnqueue(() =>
        {
            try
            {
                TranslationManager.Instance.Translate(this);
            }
            catch (Exception ex)
            {
                CrashLogger.LogException("NetworkPage.OnLanguageChanged", ex);
            }
        });
    }

    private void InitDohComboBox()
    {
        if (CmbDohProvider != null)
        {
            if (CmbDohProvider.ItemsSource == null)
            {
                CmbDohProvider.ItemsSource = DohProviders;
            }
            if (!string.IsNullOrEmpty(ViewModel.SelectedDohProvider))
            {
                CmbDohProvider.SelectedItem = ViewModel.SelectedDohProvider;
            }
            if (CmbDohProvider.SelectedIndex < 0)
            {
                CmbDohProvider.SelectedIndex = 0;
            }
        }
    }

    private void OnPivotSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is Pivot pivot)
        {
            ViewModel.ActiveTab = pivot.SelectedIndex switch
            {
                0 => "quality",
                1 => "dns",
                2 => "ports",
                3 => "repairs",
                _ => "quality"
            };

            if (NetworkRefreshBtn != null)
            {
                NetworkRefreshBtn.Visibility = pivot.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            if (pivot.SelectedIndex == 2)
            {
                _ = ViewModel.LoadActiveConnectionsAsync(true);
            }
        }
    }

    // ==================== HEADER ACTIONS ====================
    private void OnNetworkRefreshInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (MainPivot.SelectedIndex == 0 && !ViewModel.IsBusy)
        {
            ViewModel.RetryNetworkCommand.Execute(null);
        }
        else if (MainPivot.SelectedIndex == 2 && !ViewModel.IsBusy)
        {
            _ = ViewModel.LoadActiveConnectionsAsync(true);
        }
    }

    private void OnNetworkEscapeInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.IsBusy)
        {
            args.Handled = true;
            ViewModel.CancelOperationCommand.Execute(null);
        }
        else if (!string.IsNullOrWhiteSpace(ViewModel.ConnectionSearchQuery))
        {
            args.Handled = true;
            ViewModel.ResetSocketFiltersCommand.Execute(null);
        }
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        ViewModel.RefreshActiveAdapter();
        ViewModel.RefreshTelemetryOnDemand();
    }

    private async void OnExportReportClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.ExportNetworkReportAsync();
    }

    private void OnCopyPublicIpClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(ViewModel.PublicIpAddress))
        {
            try
            {
                var package = new DataPackage();
                package.SetText(ViewModel.PublicIpAddress);
                Clipboard.SetContent(package);
            }
            catch (Exception ex) { Infrastructure.Logging.CrashLogger.LogException("NetworkPage.CopyPublicIp", ex); }
        }
    }

    // ==================== TAB 2: DNS BENCHMARK ====================
    private async void OnStartDnsBenchmarkClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.StartDnsBenchmarkAsync();
    }

    private async void OnSwitchToFastestDnsClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.SwitchToFastestDnsAsync();
    }

    private async void OnApplyDnsServerClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is DnsServerInfo server)
        {
            await ViewModel.ApplyDnsAsync(server);
        }
    }

    private async void OnApplyDohClick(object sender, RoutedEventArgs e)
    {
        if (CmbDohProvider?.SelectedItem is string provider)
        {
            ViewModel.SelectedDohProvider = provider;
        }
        await ViewModel.ApplyDohSettingsAsync();
    }

    // ==================== TAB 3: SOCKETS & TRAFFIC ====================
    private void OnFilterSocketCategoryClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string category)
        {
            ViewModel.ConnectionFilterCategory = category;
        }
    }

    private void OnRefreshSocketsClick(object sender, RoutedEventArgs e)
    {
        _ = ViewModel.LoadActiveConnectionsAsync(true);
    }

    private void OnCopySocketClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is ActiveConnectionInfo conn)
        {
            try
            {
                var package = new DataPackage();
                package.SetText($"Process: {conn.ProcessName} (PID: {conn.Pid})\nProtocol: {conn.Protocol}\nLocal: {conn.LocalAddress}\nRemote: {conn.RemoteAddress}\nState: {conn.State}");
                Clipboard.SetContent(package);
            }
            catch (Exception ex) { Infrastructure.Logging.CrashLogger.LogException("NetworkPage.CopyConnectionInfo", ex); }
        }
    }

    private void OnOpenProcessLocationClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is ActiveConnectionInfo conn)
        {
            ViewModel.OpenProcessLocation(conn.Pid, conn.ProcessName);
        }
    }

    private async void OnKillProcessClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is ActiveConnectionInfo conn)
        {
            await ViewModel.TerminateProcessAsync(conn.Pid, conn.ProcessName);
        }
    }

    // ==================== TAB 4: REPAIRS & DIAGNOSTICS ====================
    private async void OnRepairTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string operation)
        {
            if (this.XamlRoot != null)
            {
                bool confirmed = await WinCarePro.Presentation.Controls.ConfirmDangerDialog.ShowAsync(
                    this.XamlRoot,
                    WinCarePro.Presentation.Controls.DangerActionCategory.ServiceControl,
                    "Confirm Network Stack Operation".T(),
                    string.Format("Execute network repair action: {0}? Active connections may momentarily reset.".T(), operation),
                    operation,
                    confirmText: "Execute".T());
                if (!confirmed) return;
            }
            Services.Implementations.AuditLogService.RecordAudit("NetworkCenter", operation, "NetworkStack", "Initiated", "ON_DEMAND_ELEVATION");
            await ViewModel.RunRepairOperationAsync(operation);
        }
    }

    private void OnHostKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            _ = ViewModel.RunPingTestAsync();
        }
    }

    private async void OnPingClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.RunPingTestAsync();
    }

    private async void OnTraceClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.RunTracerouteAsync();
    }

    private async void OnDnsLookupClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.RunDnsLookupAsync();
    }

    private async void OnPortScanClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.RunPortScanAsync();
    }

    private void OnClearConsoleClick(object sender, RoutedEventArgs e)
    {
        ViewModel.ConsoleOutput = "";
    }

    private void OnCopyConsoleClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(ViewModel.ConsoleOutput))
        {
            try
            {
                var package = new DataPackage();
                package.SetText(ViewModel.ConsoleOutput);
                Clipboard.SetContent(package);
            }
            catch (Exception ex)
            {
                CrashLogger.LogException("NetworkPage.OnCopyConsoleClick", ex);
            }
        }
    }

    // ==================== SPEED TEST HANDLERS ====================
    public string FormatMbpsValue(double val) => val > 0 ? $"{val:F1}" : "0.0";
    public string FormatGaugeScale(double maxMbps) => $"0 — {maxMbps:F0} Mbps";

    private void OnSpeedSamplesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        DispatcherQueue?.TryEnqueue(() =>
        {
            UpdateSpeedGaugeArc(ViewModel.SpeedTestInstantMbps);
            RedrawSpeedChart();
        });
    }

    private void OnSpeedChartCanvasSizeChanged(object sender, SizeChangedEventArgs e) => RedrawSpeedChart();

    private void UpdateSpeedGaugeArc(double mbps)
    {
        if (SpeedGaugeArcPath == null) return;

        // Dynamic phase accent color on the gauge arc
        string brushKey = ViewModel.SpeedTestCurrentPhase switch
        {
            WinCarePro.Models.NetworkSpeedTestPhase.Ping => "AppStatusWarningBrush",
            WinCarePro.Models.NetworkSpeedTestPhase.Download => "AppStatusGoodBrush",
            WinCarePro.Models.NetworkSpeedTestPhase.Upload => "AppStatusInfoBrush",
            WinCarePro.Models.NetworkSpeedTestPhase.Error => "AppStatusDangerBrush",
            _ => "FluentAccentBrush"
        };
        if (Application.Current.Resources.TryGetValue(brushKey, out var resObj) && resObj is Microsoft.UI.Xaml.Media.Brush phaseBrush)
        {
            SpeedGaugeArcPath.Stroke = phaseBrush;
        }

        // Map 0..SpeedTestGaugeMaxMbps onto a 270-degree arc (135 deg to 405 deg) around center (92, 92) radius 70
        double maxScale = Math.Max(100.0, ViewModel.SpeedTestGaugeMaxMbps);
        double ratio = Math.Clamp(mbps / maxScale, 0.0, 1.0);
        if (ratio <= 0.005)
        {
            SpeedGaugeArcPath.Data = (Microsoft.UI.Xaml.Media.Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(
                typeof(Microsoft.UI.Xaml.Media.Geometry), "M 42.50,141.50 A 70,70 0 0 1 42.50,141.50");
            return;
        }

        double startAngleRad = 135.0 * Math.PI / 180.0;
        double sweepDeg = ratio * 270.0;
        double endAngleRad = (135.0 + sweepDeg) * Math.PI / 180.0;
        const double cx = 92.0, cy = 92.0, r = 70.0;
        double sx = cx + r * Math.Cos(startAngleRad);
        double sy = cy + r * Math.Sin(startAngleRad);
        double ex = cx + r * Math.Cos(endAngleRad);
        double ey = cy + r * Math.Sin(endAngleRad);
        int largeArc = sweepDeg > 180.0 ? 1 : 0;

        string pathData = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "M {0:F2},{1:F2} A 70,70 0 {2} 1 {3:F2},{4:F2}", sx, sy, largeArc, ex, ey);
        SpeedGaugeArcPath.Data = (Microsoft.UI.Xaml.Media.Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(
            typeof(Microsoft.UI.Xaml.Media.Geometry), pathData);
    }

    private void RedrawSpeedChart()
    {
        if (SpeedLiveChartCanvas == null || SpeedLiveChartLine == null) return;
        double w = SpeedLiveChartCanvas.ActualWidth;
        double h = SpeedLiveChartCanvas.ActualHeight;
        if (w <= 4 || h <= 4) return;

        var pts = new Microsoft.UI.Xaml.Media.PointCollection();
        var areaPts = new Microsoft.UI.Xaml.Media.PointCollection();
        var samples = ViewModel.SpeedTestLiveSamples;
        if (samples.Count < 2)
        {
            SpeedLiveChartLine.Points = pts;
            if (SpeedLiveChartArea != null) SpeedLiveChartArea.Points = areaPts;
            return;
        }

        double maxVal = 10.0;
        foreach (var s in samples)
        {
            if (s > maxVal) maxVal = s;
        }

        double stepX = w / Math.Max(1, samples.Count - 1);
        areaPts.Add(new Windows.Foundation.Point(0, h));
        for (int i = 0; i < samples.Count; i++)
        {
            double x = i * stepX;
            double y = h - (samples[i] / maxVal) * (h - 6) - 3;
            var pt = new Windows.Foundation.Point(x, y);
            pts.Add(pt);
            areaPts.Add(pt);
        }
        areaPts.Add(new Windows.Foundation.Point((samples.Count - 1) * stepX, h));

        SpeedLiveChartLine.Points = pts;
        if (SpeedLiveChartArea != null) SpeedLiveChartArea.Points = areaPts;
    }

    private async void OnStartSpeedTestClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.StartSpeedTestAsync();
    }

    private void OnCancelSpeedTestClick(object sender, RoutedEventArgs e)
    {
        ViewModel.CancelSpeedTest();
    }

    // ==================== FORMATTING & BINDING HELPERS ====================
    public bool IsNot(bool val) => !val;
    public Visibility IsNotVisibility(bool val) => val ? Visibility.Collapsed : Visibility.Visible;
    public Visibility EmptyStateVisibility(int count, bool isBusy) =>
        (count == 0 && !isBusy) ? Visibility.Visible : Visibility.Collapsed;
    public string FormatMs(double val) => val >= 1000 ? $"{val / 1000.0:F2} s" : $"{val:F0} ms";
    public string FormatPercent(double val) => $"{val:F1}%";
    public string FormatMbps(double val) => val >= 1000 ? $"{val / 1000.0:F2} Gbps" : $"{val:F1} Mbps";

    public string FormatConnectionCount(int count) => $"{count} Sockets";
}
