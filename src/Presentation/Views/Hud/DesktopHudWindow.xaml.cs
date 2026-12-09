using System;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WinCarePro.Core.Interop;
using WinCarePro.Database;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Infrastructure.Services;
using WinCarePro.Services;
using WinCarePro.Services.Implementations;
using WinRT.Interop;
using Windows.Graphics;

namespace WinCarePro.Views;

/// <summary>
/// Compact Always-on-Top Desktop HUD Widget displaying live CPU, RAM, and Network throughput
/// with 1-click Quick Boost and automatic Acrylic/Solid fallback + timer pause when hidden.
/// </summary>
public sealed partial class DesktopHudWindow : Window
{
    private DispatcherTimer? _timer;
    private CancellationTokenSource? _boostCts;
    private bool _isBoostRunning;
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasPrevCpu;
    private long _prevNetBytes;
    private DateTime _prevNetSample = DateTime.UtcNow;
    private bool _isClosed;

    public bool IsHudVisible => !_isClosed && AppWindow != null && AppWindow.IsVisible;

    public DesktopHudWindow()
    {
        InitializeComponent();
        ConfigureWindowPresenter();
        ApplyBackdropAndFallback();

        ThemeManager.Instance.ThemeChanged += OnThemeChanged;
        this.Closed += OnWindowClosed;

        StartTelemetryTimer();
        UpdateTelemetry();
    }

    private void ConfigureWindowPresenter()
    {
        try
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = true;
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.SetBorderAndTitleBar(false, false);
            }

            const int width = 336;
            const int height = 116;
            AppWindow.Resize(new SizeInt32(width, height));

            var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (displayArea != null)
            {
                int x = displayArea.WorkArea.X + displayArea.WorkArea.Width - width - 20;
                int y = displayArea.WorkArea.Y + displayArea.WorkArea.Height - height - 20;
                AppWindow.Move(new PointInt32(x, y));
            }
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DesktopHudWindow.ConfigureWindowPresenter", ex);
        }
    }

    private void ApplyBackdropAndFallback()
    {
        try
        {
            if (ThemeManager.Instance.IsTransparencyEnabled)
            {
                if (this.SystemBackdrop is not DesktopAcrylicBackdrop)
                {
                    this.SystemBackdrop = new DesktopAcrylicBackdrop();
                }
                if (HudRoot != null)
                {
                    HudRoot.Opacity = 0.94;
                }
            }
            else
            {
                this.SystemBackdrop = null;
                if (HudRoot != null)
                {
                    HudRoot.Opacity = 1.0;
                    HudRoot.Background = Application.Current.Resources.TryGetValue("SolidFallbackCardBrush", out var brush) && brush is Brush b
                        ? b
                        : new SolidColorBrush(ColorHelper.FromArgb(255, 22, 25, 34));
                }
            }
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DesktopHudWindow.ApplyBackdropAndFallback", ex);
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (HudRoot != null)
            {
                HudRoot.RequestedTheme = ThemeManager.Instance.CurrentTheme;
            }
            ApplyBackdropAndFallback();
        });
    }

    public void ShowHud()
    {
        if (_isClosed) return;
        AppWindow?.Show();
        var hub = App.Services?.GetService<TelemetryHubService>();
        if (hub != null)
        {
            hub.SnapshotUpdated -= OnHubSnapshotUpdated;
            hub.SnapshotUpdated += OnHubSnapshotUpdated;
            hub.SetHudVisible(true);
            hub.Start();
            OnHubSnapshotUpdated(hub.LatestSnapshot);
        }
        else
        {
            StartTelemetryTimer();
            UpdateTelemetry();
        }
    }

    public void HideHud()
    {
        if (_isClosed) return;
        AppWindow?.Hide();
        var hub = App.Services?.GetService<TelemetryHubService>();
        if (hub != null)
        {
            hub.SnapshotUpdated -= OnHubSnapshotUpdated;
            hub.SetHudVisible(false);
        }
        StopTelemetryTimer();
    }

    private void OnHubSnapshotUpdated(TelemetrySnapshot snapshot)
    {
        if (_isClosed || !IsHudVisible) return;
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (_isClosed) return;
            if (HudCpuText != null) HudCpuText.Text = $"{snapshot.CpuPercent:F0}%";
            if (HudRamText != null) HudRamText.Text = $"{snapshot.RamPercent:F0}%";
        });
    }

    private void StartTelemetryTimer()
    {
        if (_isClosed) return;
        if (_timer == null)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _timer.Tick += OnTimerTick;
        }
        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
    }

    private void StopTelemetryTimer()
    {
        if (_timer != null && _timer.IsEnabled)
        {
            _timer.Stop();
        }
    }

    private void OnTimerTick(object? sender, object e)
    {
        if (!IsHudVisible)
        {
            StopTelemetryTimer();
            return;
        }
        UpdateTelemetry();
    }

    private void UpdateTelemetry()
    {
        try
        {
            var mem = NativeApi.MEMORYSTATUSEX.Create();
            if (NativeApi.GlobalMemoryStatusEx(ref mem) && HudRamText != null)
            {
                HudRamText.Text = $"{mem.dwMemoryLoad}%";
            }

            if (NativeApi.GetSystemTimes(out var idleTime, out var kernelTime, out var userTime) && HudCpuText != null)
            {
                ulong idle = idleTime.ToUInt64();
                ulong kernel = kernelTime.ToUInt64();
                ulong user = userTime.ToUInt64();
                if (_hasPrevCpu)
                {
                    ulong total = (kernel - _prevKernel) + (user - _prevUser);
                    ulong idleDiff = idle - _prevIdle;
                    double cpu = total > 0 ? Math.Clamp((total - idleDiff) * 100.0 / total, 0, 100) : 0;
                    HudCpuText.Text = $"{cpu:F0}%";
                }
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasPrevCpu = true;
            }

            if (HudNetText != null)
            {
                long totalBytes = 0;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        var stats = ni.GetIPv4Statistics();
                        totalBytes += stats.BytesReceived + stats.BytesSent;
                    }
                }

                var now = DateTime.UtcNow;
                double elapsed = (now - _prevNetSample).TotalSeconds;
                if (_prevNetBytes > 0 && elapsed > 0.2)
                {
                    double kbps = Math.Max(0, (totalBytes - _prevNetBytes) / 1024.0 / elapsed);
                    HudNetText.Text = kbps >= 1024 ? $"{kbps / 1024.0:F1} MB/s" : $"{kbps:F0} KB/s";
                }
                _prevNetBytes = totalBytes;
                _prevNetSample = now;
            }
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DesktopHudWindow.UpdateTelemetry", ex);
        }
    }

    private async void OnQuickBoostClick(object sender, RoutedEventArgs e)
    {
        if (_isBoostRunning) return;
        _isBoostRunning = true;
        if (QuickBoostButton != null) QuickBoostButton.IsEnabled = false;
        if (QuickBoostLabel != null) QuickBoostLabel.Text = "Boosting...".T();

        _boostCts?.Cancel();
        _boostCts?.Dispose();
        _boostCts = new CancellationTokenSource();
        var ct = _boostCts.Token;

        try
        {
            var netEngine = App.Services?.GetService<Engines.NetworkEngine>();
            if (netEngine != null)
            {
                await netEngine.FlushDnsAsync().ConfigureAwait(false);
            }
            MainWindow.TrimProcessMemory();

            var audit = App.Services?.GetService<AuditLogService>();
            audit?.LogAction("HUD", "QuickCare", "DnsAndSelfTrim", "Success", "Flushed DNS and trimmed WinCare working set");
            Services.Implementations.AuditLogService.RecordAudit("DesktopHud", "QuickCare", "DnsAndSelfTrim", "Success", "STANDARD_USER");
            UpdateTelemetry();
        }
        catch (OperationCanceledException)
        {
            // Cancelled cleanly
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DesktopHudWindow.OnQuickBoostClick", ex);
        }
        finally
        {
            _isBoostRunning = false;
            if (QuickBoostButton != null) QuickBoostButton.IsEnabled = true;
            if (QuickBoostLabel != null) QuickBoostLabel.Text = "Quick Boost".T();
        }
    }

    private void OnCloseHudClick(object sender, RoutedEventArgs e) => HideHud();

    private void OnEscapeInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        HideHud();
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        StopTelemetryTimer();
        if (_timer != null)
        {
            _timer.Tick -= OnTimerTick;
            _timer = null;
        }
        _boostCts?.Cancel();
        _boostCts?.Dispose();
        _boostCts = null;
        ThemeManager.Instance.ThemeChanged -= OnThemeChanged;
        this.Closed -= OnWindowClosed;
    }
}
