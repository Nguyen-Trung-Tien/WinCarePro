using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Diagnostics;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

using WinCarePro.Database;
using WinCarePro.Infrastructure.Services;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;
using WinCarePro.Services.Implementations;
using Microsoft.Extensions.DependencyInjection;

namespace WinCarePro;

public sealed partial class MainWindow : Window
{
    public Grid MainRootGrid => RootGrid;
    public FontIcon MainThemeIcon => ThemeIcon;
    public StackPanel ToastStackContainer => ToastContainer;
    public Frame MainFrame => RootFrame;

    /// <summary>
    /// Dynamically resolved application version using Assembly or Package identity.
    /// </summary>
    public string AppVersion
    {
        get
        {
            try
            {
                var packageVer = Windows.ApplicationModel.Package.Current.Id.Version;
                return $"v{packageVer.Major}.{packageVer.Minor}.{packageVer.Build}";
            }
            catch
            {
                var asmVer = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                return asmVer != null ? $"v{asmVer.Major}.{asmVer.Minor}.{asmVer.Build}" : WinCarePro.Core.AppConstants.DisplayVersion;
            }
        }
    }

    private IntPtr _hwnd = IntPtr.Zero;
    private bool _forceClose = false;
    private Microsoft.UI.Xaml.DispatcherTimer? _clockTimer;
    private IntPtr _hIconBig = IntPtr.Zero;
    private IntPtr _hIconSmall = IntPtr.Zero;
    private EventHandler? _mainLanguageChangedHandler;
    internal EventHandler? _themeAccentChangedHandler;

    public MainWindow()
    {
        InitializeComponent();

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

        // Set Window Icon programmatically
        try
        {
            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "AppIcon.ico");
            if (!File.Exists(iconPath))
            {
                iconPath = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "AppIcon.ico");
            }
            if (File.Exists(iconPath))
            {
                // Set titlebar icon (WinUI 3 API)
                this.AppWindow.SetIcon(iconPath);

                // Force-update taskbar and Alt+Tab icons via Win32 WM_SETICON with high-res icon frames.
                // 256x256 for Taskbar/Alt+Tab (ICON_BIG), 32x32 for Titlebar (ICON_SMALL)
                _hIconBig = LoadImage(IntPtr.Zero, iconPath, 1, 256, 256, 0x00000010); // IMAGE_ICON | LR_LOADFROMFILE
                _hIconSmall = LoadImage(IntPtr.Zero, iconPath, 1, 32, 32, 0x00000010);   // IMAGE_ICON | LR_LOADFROMFILE
                if (_hIconBig != IntPtr.Zero || _hIconSmall != IntPtr.Zero)
                {
                    SetTaskbarIcon(_hIconBig, _hIconSmall);
                }
            }
            else
            {
                string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? "";
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    var hIconExtracted = ExtractIcon(IntPtr.Zero, exePath, 0);
                    if (hIconExtracted != IntPtr.Zero)
                    {
                        SetTaskbarIcon(hIconExtracted, hIconExtracted);
                    }
                }
            }
        }
        catch (Exception ex) { Infrastructure.Logging.CrashLogger.LogException("MainWindow.ExtractTaskbarIcon", ex); }

        // Subclass window to enforce minimum bounds (960 x 640 DIPs)
        SubclassWindow();

        // Restore persisted bounds (clamped to active DisplayArea) or center at 1560x920
        RestoreOrCenterWindowBounds();

        // Handle Window Active / Inactive visual desaturation
        this.Activated += OnWindowActivated;

        CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.Register<WinCarePro.Core.Models.BackgroundJobStatusMessage>(this, (r, msg) =>
        {
            DispatcherQueue?.TryEnqueue(() =>
            {
                if (BackgroundJobPill != null && BackgroundJobPillText != null)
                {
                    BackgroundJobPill.Visibility = msg.IsRunning ? Visibility.Visible : Visibility.Collapsed;
                    BackgroundJobPillText.Text = string.IsNullOrWhiteSpace(msg.Label) ? "Working..." : msg.Label;
                }
            });
        });

        Microsoft.UI.Dispatching.DispatcherQueueTimer? toastTimer = null;
        CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.Register<WinCarePro.Core.Models.ToastNotificationMessage>(this, (r, msg) =>
        {
            DispatcherQueue?.TryEnqueue(() =>
            {
                if (GlobalToastInfoBar == null) return;
                GlobalToastInfoBar.Title = msg.Title;
                GlobalToastInfoBar.Message = msg.Message;
                GlobalToastInfoBar.Severity = msg.Severity switch
                {
                    WinCarePro.Core.Models.ToastSeverity.Success => InfoBarSeverity.Success,
                    WinCarePro.Core.Models.ToastSeverity.Warning => InfoBarSeverity.Warning,
                    WinCarePro.Core.Models.ToastSeverity.Error => InfoBarSeverity.Error,
                    _ => InfoBarSeverity.Informational
                };
                GlobalToastInfoBar.IsOpen = true;

                toastTimer ??= DispatcherQueue.CreateTimer();
                toastTimer.Stop();
                toastTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1500, msg.DurationMs));
                toastTimer.IsRepeating = false;
                toastTimer.Tick -= OnToastTimerTick;
                toastTimer.Tick += OnToastTimerTick;
                toastTimer.Start();
            });
        });

        void OnToastTimerTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
        {
            sender.Stop();
            if (GlobalToastInfoBar != null)
            {
                GlobalToastInfoBar.IsOpen = false;
            }
        }

        // Extends page content into the top caption bar
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleDragArea);

        // Manual preview key handler for global Phase 3 shortcuts (Ctrl+K, Ctrl+F, Ctrl+S, Ctrl+,, F5, Esc, Ctrl+1..7)
        if (this.Content is FrameworkElement rootElem)
        {
            rootElem.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Windows.System.VirtualKey.Escape)
                {
                    if (CommandPalette != null && CommandPalette.IsOpen)
                    {
                        CommandPalette.Close();
                        e.Handled = true;
                        return;
                    }
                    if (SearchBox != null && !string.IsNullOrEmpty(SearchBox.Text))
                    {
                        SearchBox.Text = string.Empty;
                        e.Handled = true;
                        return;
                    }
                    CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.Send(new WinCarePro.Core.Models.CancelActiveOperationMessage());
                    return;
                }

                if (e.Key == Windows.System.VirtualKey.F5)
                {
                    CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.Send(new WinCarePro.Core.Models.RefreshActivePageMessage());
                    e.Handled = true;
                    return;
                }

                var ctrlState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control);
                bool isCtrlDown = (ctrlState & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down;
                if (!isCtrlDown) return;

                if (e.Key == Windows.System.VirtualKey.K)
                {
                    if (CommandPalette != null)
                    {
                        CommandPalette.Toggle();
                    }
                    else
                    {
                        SearchBox?.Focus(FocusState.Programmatic);
                    }
                    e.Handled = true;
                }
                else if (e.Key == Windows.System.VirtualKey.F)
                {
                    SearchBox?.Focus(FocusState.Programmatic);
                    e.Handled = true;
                }
                else if (e.Key == Windows.System.VirtualKey.S)
                {
                    CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.Send(new WinCarePro.Core.Models.SaveSettingsRequestMessage());
                    e.Handled = true;
                }
                else if ((int)e.Key == 188) // OEM Comma: Ctrl+,
                {
                    if (RootFrame?.Content is MainPage settingsMainPage)
                    {
                        settingsMainPage.NavigateToPageExternal("settings");
                        e.Handled = true;
                    }
                }
                else
                {
                    string? targetTag = e.Key switch
                    {
                        Windows.System.VirtualKey.Number1 => "dashboard",
                        Windows.System.VirtualKey.Number2 => "cleaner",
                        Windows.System.VirtualKey.Number3 => "network",
                        Windows.System.VirtualKey.Number4 => "uninstall",
                        Windows.System.VirtualKey.Number5 => "repair",
                        Windows.System.VirtualKey.Number6 => "updater",
                        Windows.System.VirtualKey.Number7 => "settings",
                        _ => null
                    };
                    if (targetTag != null && RootFrame?.Content is MainPage mainPage)
                    {
                        mainPage.NavigateToPageExternal(targetTag);
                        e.Handled = true;
                    }
                }
            };
        }

        this.AppWindow.Closing += AppWindow_Closing;
        this.AppWindow.Changed += (s, e) =>
        {
            if (e.DidPresenterChange || e.DidVisibilityChange)
            {
                if (this.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
                {
                    if (presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Minimized || !this.AppWindow.IsVisible)
                    {
                        // Pause background telemetry when minimized to keep CPU <= 0.3% & RAM <= 15MB
                        WinCarePro.ViewModels.DashboardViewModel.ActiveInstance?.StopMonitoring();
                    }
                    else if (presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Restored || presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Maximized)
                    {
                        // Resume monitoring if Dashboard is currently the active page
                        if (App.MainWindowInstance?.Content is Microsoft.UI.Xaml.Controls.Frame rootFrame &&
                            rootFrame.Content is WinCarePro.MainPage mainPage &&
                            mainPage.NavigationFrame?.Content is WinCarePro.Views.DashboardPage)
                        {
                            WinCarePro.ViewModels.DashboardViewModel.ActiveInstance?.StartMonitoring();
                        }
                    }
                }
            }
        };
        this.Closed += MainWindow_Closed;

        // Centralized Theme & Multi-Language Synchronization
        ThemeManager.Instance.RegisterWindow(this);
        TranslationManager.Instance.RegisterWindow(this);
        ThemeManager.Instance.MotionPreferenceChanged += OnMotionPreferenceChanged;
        ApplyMotionPreferences();

        // Decoupled notification listener from Database layer
        Services.Implementations.NotificationService.SubscribeNotifications(OnDbNotificationAdded, UpdateNotificationBadge);

        // Handle window resizing and start async application initialization on load
        if (RootGrid != null)
        {
            if (RootGrid.IsLoaded)
            {
                CenterOnScreen(1560, 920);
                _ = InitializeAppAsync();
            }
            else
            {
                RootGrid.Loaded += (s, e) =>
                {
                    CenterOnScreen(1560, 920);
                    _ = InitializeAppAsync();
                };
            }
        }
        else
        {
            CenterOnScreen(1560, 920);
            _ = InitializeAppAsync();
        }

        _mainLanguageChangedHandler = (s, e) =>
        {
            PopulateSearchRegistry();
            if (SearchBox != null)
            {
                SearchBox.PlaceholderText = "Search tools, diagnostics, settings... (Ctrl + K)".T();
            }
            UpdateTitleBarExperienceMode(WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings.IsProMode);
        };
        TranslationManager.Instance.LanguageChanged += _mainLanguageChangedHandler;

        if (SearchBox != null)
        {
            SearchBox.PlaceholderText = "Search tools, diagnostics, settings... (Ctrl + K)".T();
        }
    }

    private void OnCommandPaletteExecuted(object? sender, string targetTag)
    {
        if (string.IsNullOrWhiteSpace(targetTag)) return;

        if (targetTag.StartsWith("action:", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(targetTag, "action:toggle_hud", StringComparison.OrdinalIgnoreCase))
            {
                ToggleDesktopHud();
                CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.Send(new WinCarePro.Core.Models.QuickActionRequestMessage(targetTag));
                return;
            }

            string? hostPage = targetTag switch
            {
                "action:quick_clean" => "cleaner",
                "action:ram_trim" => "dashboard",
                "action:network_flush" => "network",
                _ => null
            };
            if (hostPage != null && RootFrame?.Content is MainPage mp)
            {
                mp.NavigateToPageExternal(hostPage);
            }
            CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.Send(new WinCarePro.Core.Models.QuickActionRequestMessage(targetTag));
            return;
        }

        if (RootFrame?.Content is MainPage mainPage)
        {
            mainPage.NavigateToPageExternal(targetTag);
        }
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        bool isActive = args.WindowActivationState != WindowActivationState.Deactivated;
        try
        {
            WinCarePro.Shared.Animations.ReducedMotionHelper.IsWindowActive = isActive;
            ThemeManager.Instance.SetWindowActive(isActive);
            var telemetryHub = App.Services?.GetService<TelemetryHubService>();
            if (isActive) telemetryHub?.SetTrayHidden(false);
            telemetryHub?.SetWindowActive(isActive);
            if (TitleBarGrid != null)
            {
                TitleBarGrid.Opacity = isActive ? 1.0 : 0.72;
                if (!isActive && Application.Current.Resources.TryGetValue("WindowInactiveSurface0Brush", out var inactSurf) && inactSurf is Microsoft.UI.Xaml.Media.Brush surfBrush)
                {
                    TitleBarGrid.Background = surfBrush;
                }
                else
                {
                    TitleBarGrid.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
                }
            }
            if (TitleBarBottomBorder != null)
            {
                string borderKey = isActive ? "AuraBorderHairlineBrush" : "WindowInactiveBorderBrush";
                if (Application.Current.Resources.TryGetValue(borderKey, out var bObj) && bObj is Microsoft.UI.Xaml.Media.Brush bBrush)
                {
                    TitleBarBottomBorder.Background = bBrush;
                }
            }
            if (!isActive && RootGrid != null && (!ThemeManager.Instance.IsTransparencyEnabled || string.Equals(CurrentBackdropType, "solid", StringComparison.OrdinalIgnoreCase)))
            {
                if (Application.Current.Resources.TryGetValue("WindowInactiveCanvasBrush", out var inactCanvas) && inactCanvas is Microsoft.UI.Xaml.Media.Brush cBrush)
                {
                    RootGrid.Background = cBrush;
                }
            }
            else if (isActive)
            {
                ApplyTransparency(CurrentTransparencyLevel);
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow.OnWindowActivated", ex);
        }
    }

    private void RestoreOrCenterWindowBounds()
    {
        try
        {
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_hwnd);
            var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
            if (appWindow == null) return;

            var settings = WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings;
            var allAreas = Microsoft.UI.Windowing.DisplayArea.FindAll();
            var workAreas = new List<WinCarePro.Core.Helpers.WindowBoundsHelper.BoundsRect>();
            for (int i = 0; i < allAreas.Count; i++)
            {
                var wa = allAreas[i].WorkArea;
                workAreas.Add(new WinCarePro.Core.Helpers.WindowBoundsHelper.BoundsRect(wa.X, wa.Y, wa.Width, wa.Height));
            }

            var primaryDisplay = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(windowId, Microsoft.UI.Windowing.DisplayAreaFallback.Primary)
                ?? Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(windowId, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest);

            if (primaryDisplay != null)
            {
                var pwa = primaryDisplay.WorkArea;
                var primaryRect = new WinCarePro.Core.Helpers.WindowBoundsHelper.BoundsRect(pwa.X, pwa.Y, pwa.Width, pwa.Height);
                var clamped = WinCarePro.Core.Helpers.WindowBoundsHelper.ClampToWorkAreas(
                    settings.WindowLeft,
                    settings.WindowTop,
                    settings.WindowWidth,
                    settings.WindowHeight,
                    workAreas,
                    primaryRect);

                appWindow.MoveAndResize(new Windows.Graphics.RectInt32(clamped.X, clamped.Y, clamped.Width, clamped.Height));

                if (settings.IsWindowMaximized && appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
                {
                    presenter.Maximize();
                }
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow.RestoreOrCenterWindowBounds", ex);
            CenterOnScreen(1560, 920);
        }
    }

    private void SaveWindowBounds()
    {
        try
        {
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_hwnd);
            var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
            if (appWindow == null) return;

            var settingsService = WinCarePro.Services.Implementations.SettingsService.Instance;
            var settings = settingsService.CurrentSettings;

            if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            {
                settings.IsWindowMaximized = presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Maximized;
                if (presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Restored)
                {
                    settings.WindowLeft = appWindow.Position.X;
                    settings.WindowTop = appWindow.Position.Y;
                    settings.WindowWidth = appWindow.Size.Width;
                    settings.WindowHeight = appWindow.Size.Height;
                }
            }
            _ = settingsService.SaveSettingsAsync(settings);
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow.SaveWindowBounds", ex);
        }
    }

    private void CenterOnScreen(int width = 1560, int height = 920)
    {
        try
        {
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_hwnd);
            var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);

            if (appWindow != null)
            {
                var displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(windowId, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest);
                if (displayArea != null)
                {
                    int screenWidth = displayArea.WorkArea.Width;
                    int screenHeight = displayArea.WorkArea.Height;

                    int targetWidth = Math.Min(width, screenWidth);
                    int targetHeight = Math.Min(height, screenHeight);

                    int x = displayArea.WorkArea.X + (screenWidth - targetWidth) / 2;
                    int y = displayArea.WorkArea.Y + (screenHeight - targetHeight) / 2;

                    appWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, targetWidth, targetHeight));
                }
                else
                {
                    appWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
                }
            }
        }
        catch
        {
            try
            {
                this.AppWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("MainWindow.ResizeWindowFallback", ex);
            }
        }
    }

    private int _isAppInitialized = 0;

    private async Task InitializeAppAsync()
    {
        if (Interlocked.Exchange(ref _isAppInitialized, 1) != 0)
        {
            return;
        }

        try
        {
            // 1. Ensure database & telemetry store are synchronized
            await Task.Run(() => SettingsService.Instance.LoadSettings());

            // 2. Load theme settings and transparency levels from DB
            LoadThemeConfiguration();

            // 3. Load language setting and apply translations to window content
            TranslationManager.Instance.LoadLanguageFromSettings();
            if (this.Content != null)
            {
                TranslationManager.Instance.Translate(this.Content);
            }

            // 4. Update notification badge indicator & prepare main view
            UpdateNotificationBadge();
            if (RootFrame != null)
            {
                RootFrame.Navigate(typeof(MainPage));
            }
            UpdateTitleBarExperienceMode(true);

            // 5. Start Clock Ticker
            StartClockTicker();

            // 6. Deferred background tasks: Database maintenance
            if (AppTitleVersionBadge != null)
            {
                AppTitleVersionBadge.Text = AppVersion;
            }
            var currentVersion = WinCarePro.Core.AppConstants.CurrentVersion;
            CheckAndShowChangelog(currentVersion);

            _ = Task.Run(() =>
            {
                try
                {
                    Services.Implementations.AuditLogService.RunDatabaseMaintenance();
                }
                catch (Exception ex)
                {
                    Infrastructure.Logging.CrashLogger.LogException("Startup.DbMaintenance", ex);
                }
            });

            _ = Task.Run(() =>
            {
                try
                {
                    App.MainDispatcherQueue?.TryEnqueue(() => PopulateSearchRegistry());
                }
                catch (Exception ex)
                {
                    Infrastructure.Logging.CrashLogger.LogException("Startup.SearchRegistry", ex);
                }
            });
        }
        catch (Exception ex)
        {
            // Fallback: Ensure app is navigable if anything throws
            Infrastructure.Logging.CrashLogger.LogException("MainWindow.InitializeAppAsync", ex);
            try { StartClockTicker(); } catch (Exception clockEx) { Infrastructure.Logging.CrashLogger.LogException("MainWindow.StartClockTicker", clockEx); }
            try { Services.Implementations.AuditLogService.RecordAction($"Startup failed: {ex.Message}", "System", "Failed"); } catch (Exception logEx) { Infrastructure.Logging.CrashLogger.LogException("MainWindow.LogStartupFailure", logEx); }
            try
            {
                if (RootFrame != null && RootFrame.Content == null)
                {
                    RootFrame.Navigate(typeof(MainPage));
                }
            }
            catch (Exception navEx)
            {
                Infrastructure.Logging.CrashLogger.LogException("MainWindow.InitializeAppAsync.FallbackNavigate", navEx);
            }
        }
    }

    private ulong _hudPrevIdleTime;
    private ulong _hudPrevKernelTime;
    private ulong _hudPrevUserTime;
    private bool _hudHasPrevTimes = false;
    private WinCarePro.Views.DesktopHudWindow? _desktopHudWindow;

    private void HudToggleButton_Click(object sender, RoutedEventArgs e) => ToggleDesktopHud();

    public void ToggleDesktopHud()
    {
        try
        {
            if (_desktopHudWindow == null)
            {
                _desktopHudWindow = new WinCarePro.Views.DesktopHudWindow();
                _desktopHudWindow.Closed += (_, _) => _desktopHudWindow = null;
                _desktopHudWindow.Activate();
                return;
            }

            if (_desktopHudWindow.IsHudVisible)
            {
                _desktopHudWindow.HideHud();
            }
            else
            {
                _desktopHudWindow.ShowHud();
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow.ToggleDesktopHud", ex);
        }
    }

    private void StartClockTicker()
    {
        try
        {
            UpdateTitleBarTelemetry();
            _clockTimer?.Stop();
            _clockTimer = new Microsoft.UI.Xaml.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            _clockTimer.Tick += (s, e) => UpdateTitleBarTelemetry();
            _clockTimer.Start();
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow.StartClockTicker", ex);
        }
    }

    private void UpdateTitleBarTelemetry()
    {
        if (this.AppWindow == null || !this.AppWindow.IsVisible)
            return;

        try
        {
            if (ClockText != null)
            {
                ClockText.Text = DateTime.Now.ToString("HH:mm");
            }

            var mem = Core.Interop.NativeApi.MEMORYSTATUSEX.Create();
            if (Core.Interop.NativeApi.GlobalMemoryStatusEx(ref mem) && RamChipText != null)
            {
                double ramPercent = mem.dwMemoryLoad;
                RamChipText.Text = $"RAM {ramPercent:F0}%";
            }

            if (Core.Interop.NativeApi.GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
            {
                ulong idle = idleTime.ToUInt64();
                ulong kernel = kernelTime.ToUInt64();
                ulong user = userTime.ToUInt64();

                double cpuPercent = 0;
                if (_hudHasPrevTimes)
                {
                    ulong usrDiff = user - _hudPrevUserTime;
                    ulong kerDiff = kernel - _hudPrevKernelTime;
                    ulong idlDiff = idle - _hudPrevIdleTime;
                    ulong total = usrDiff + kerDiff;
                    if (total > 0 && total >= idlDiff)
                    {
                        cpuPercent = Math.Clamp((double)(total - idlDiff) * 100.0 / total, 0, 100);
                    }
                }
                _hudPrevIdleTime = idle;
                _hudPrevKernelTime = kernel;
                _hudPrevUserTime = user;
                _hudHasPrevTimes = true;

                if (CpuChipText != null)
                {
                    CpuChipText.Text = $"CPU {cpuPercent:F0}%";
                }
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("UpdateTitleBarTelemetry", ex);
        }
    }

    private void AppWindow_Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        SaveWindowBounds();
        if (_forceClose)
        {
            CleanupTrayIcon();
            return;
        }

        args.Cancel = true;
        try
        {
            bool minimizeToTray = WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings.MinimizeToTray;

            if (minimizeToTray)
            {
                this.AppWindow.Hide();
                InitializeTrayIcon();
                App.Services?.GetService<TelemetryHubService>()?.SetTrayHidden(true);

                // Immediately reclaim background working set memory (Rule 04: <= 15MB)
                Task.Run(() => TrimProcessMemory());
            }
            else
            {
                if (RootFrame?.Content is MainPage mp)
                {
                    var guard = mp.GetActiveDirtyStateGuard();
                    if (guard != null && guard.HasUnsavedChanges)
                    {
                        _ = ConfirmDirtyGuardAndCloseAsync(guard);
                        return;
                    }
                }
                CleanupTrayIcon();
                _forceClose = true;
                this.Close();
            }
        }
        catch
        {
            CleanupTrayIcon();
            _forceClose = true;
            this.Close();
        }
    }

    private async System.Threading.Tasks.Task ConfirmDirtyGuardAndCloseAsync(ViewModels.IDirtyStateGuard guard)
    {
        try
        {
            if (await guard.ConfirmLeaveAsync())
            {
                CleanupTrayIcon();
                _forceClose = true;
                this.Close();
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow.ConfirmDirtyGuardAndCloseAsync", ex);
        }
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        // Stop clock/telemetry timer to prevent background Task.Run leaks
        _clockTimer?.Stop();
        _clockTimer = null;

        ThemeManager.Instance.UnregisterWindow(this);
        TranslationManager.Instance.UnregisterWindow(this);
        ThemeManager.Instance.MotionPreferenceChanged -= OnMotionPreferenceChanged;
        if (_mainLanguageChangedHandler != null)
        {
            TranslationManager.Instance.LanguageChanged -= _mainLanguageChangedHandler;
        }
        if (_themeAccentChangedHandler != null)
        {
            ThemeManager.Instance.AccentChanged -= _themeAccentChangedHandler;
        }
        Services.Implementations.NotificationService.UnsubscribeNotifications(OnDbNotificationAdded, UpdateNotificationBadge);
        CleanupTrayIcon();
        UnsubclassWindow();
        if (_hIconBig != IntPtr.Zero)
        {
            DestroyIcon(_hIconBig);
            _hIconBig = IntPtr.Zero;
        }
        if (_hIconSmall != IntPtr.Zero)
        {
            DestroyIcon(_hIconSmall);
            _hIconSmall = IntPtr.Zero;
        }
        try
        {
            if (RootFrame?.Content is MainPage mainPage)
            {
                mainPage.CleanupActivePage();
                mainPage.Cleanup();
            }
            else if (RootFrame?.Content is WinCarePro.Views.NetworkPage netPage)
            {
                netPage.ViewModel?.Cleanup();
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow_Closed.PageCleanup", ex);
        }

        try
        {
            _desktopHudWindow?.Close();
            _desktopHudWindow = null;
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow_Closed.WidgetClose", ex);
        }

        try
        {
            WinCarePro.Services.Implementations.SettingsService.Instance.FlushPendingSave();
            Services.Implementations.AuditLogService.ShutdownDatabase();
            App.ReleaseSingleInstanceMutex();
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("MainWindow_Closed.DbShutdown", ex);
        }
    }

    private void OnDbNotificationAdded(WinCarePro.Models.NotificationItem item)
    {
        this.DispatcherQueue?.TryEnqueue(() =>
        {
            UpdateNotificationBadge();
            if (item.ShowToast)
            {
                ShowToastFromDb(item.Title, item.Message, item.Level);
            }
        });
    }

    public void ShowToastFromDb(string title, string message, string level)
    {
        var severity = level.ToLower() switch
        {
            "warning" => Services.Contracts.NotificationSeverity.Warning,
            "error" => Services.Contracts.NotificationSeverity.Error,
            "critical" => Services.Contracts.NotificationSeverity.Critical,
            "success" => Services.Contracts.NotificationSeverity.Success,
            _ => Services.Contracts.NotificationSeverity.Info
        };

        var notificationService = App.Services?.GetService<Services.Contracts.INotificationService>();
        if (notificationService != null)
        {
            System.Collections.Generic.List<Services.Contracts.NotificationAction>? actions = null;
            if (title.Contains("Update Ready", StringComparison.OrdinalIgnoreCase))
            {
                actions = new System.Collections.Generic.List<Services.Contracts.NotificationAction>
                {
                    new Services.Contracts.NotificationAction
                    {
                        Label = "Install Now".T(),
                        Action = () =>
                        {
                            InstallDownloadedUpdate();
                        }
                    }
                };
            }
            notificationService.EnqueueNotification(title, message, severity, actions: actions, saveToDb: false);
        }
    }

    public void ShowToastNotification(string title, string message, string level, string targetPage = "")
    {
        var severity = level.ToLower() switch
        {
            "warning" => Services.Contracts.NotificationSeverity.Warning,
            "error" => Services.Contracts.NotificationSeverity.Error,
            "critical" => Services.Contracts.NotificationSeverity.Critical,
            "success" => Services.Contracts.NotificationSeverity.Success,
            _ => Services.Contracts.NotificationSeverity.Info
        };

        List<Services.Contracts.NotificationAction>? actions = null;

        // Context-aware actions
        if (title.Contains("RAM", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("RAM", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("Memory", StringComparison.OrdinalIgnoreCase))
        {
            actions = new List<Services.Contracts.NotificationAction>
            {
                new Services.Contracts.NotificationAction
                {
                    Label = "Optimize RAM".T(),
                    Action = () =>
                    {
                        Task.Run(() =>
                        {
                            try
                            {
                                GC.Collect(2, GCCollectionMode.Aggressive, true, true);
                                GC.WaitForPendingFinalizers();

                                App.MainDispatcherQueue?.TryEnqueue(() =>
                                {
                                    Services.Implementations.AuditLogService.RecordAction("Manual RAM optimization triggered from toast", "Smart Boost", "Success");
                                    var service = App.Services.GetService<Services.Contracts.INotificationService>();
                                    service?.ShowSuccess("RAM Cleaned".T(), "Memory has been successfully optimized.");
                                });
                            }
                            catch (Exception ex) { Infrastructure.Logging.CrashLogger.LogException("MainWindow.ToastRamBoost", ex); }
                        });
                    }
                }
            };
        }
        else if (title.Contains("Disk", StringComparison.OrdinalIgnoreCase) ||
                 title.Contains("Junk", StringComparison.OrdinalIgnoreCase) ||
                 message.Contains("junk", StringComparison.OrdinalIgnoreCase) ||
                 message.Contains("files", StringComparison.OrdinalIgnoreCase))
        {
            actions = new List<Services.Contracts.NotificationAction>
            {
                new Services.Contracts.NotificationAction
                {
                    Label = "Clean Junk".T(),
                    Action = () =>
                    {
                        App.MainDispatcherQueue?.TryEnqueue(() =>
                        {
                            if (RootFrame?.Content is MainPage mp)
                            {
                                mp.NavigateToPageExternal("Junk");
                            }
                        });
                    }
                }
            };
        }

        var notificationService = App.Services?.GetService<Services.Contracts.INotificationService>();
        if (notificationService != null)
        {
            notificationService.EnqueueNotification(title, message, severity, actions, saveToDb: false);
        }
    }

    private async Task SmoothTweenExitProgressAsync(double targetValue, string subtext, int durationMs = 220)
    {
        if (ExitProgressSubtext != null) ExitProgressSubtext.Text = subtext.T();
        if (ExitProgressBar == null || ExitProgressPercent == null) return;

        double startVal = ExitProgressBar.Value;
        double diff = targetValue - startVal;
        if (Math.Abs(diff) < 0.01) return;

        int steps = Math.Max(5, durationMs / 16);
        int stepDelay = durationMs / steps;

        for (int i = 1; i <= steps; i++)
        {
            double t = (double)i / steps;
            double easeT = 1.0 - Math.Pow(1.0 - t, 3);
            double currentVal = startVal + diff * easeT;

            ExitProgressBar.Value = currentVal;
            ExitProgressPercent.Text = $"{(int)Math.Min(100, Math.Round(currentVal))}%";
            await Task.Delay(stepDelay);
        }

        ExitProgressBar.Value = targetValue;
        ExitProgressPercent.Text = $"{(int)Math.Min(100, Math.Round(targetValue))}%";
    }

    public void PerformAppExit() => _ = Core.Helpers.SafeAsyncExtensions.RunSafeAsync(PerformAppExitAsync, "MainWindow.PerformAppExit");

    public async Task PerformAppExitAsync()
    {
        try
        {
            if (RootFrame?.Content is MainPage mainPage)
            {
                mainPage.CleanupActivePage();
                mainPage.Cleanup();
            }
            else if (RootFrame?.Content is WinCarePro.Views.NetworkPage netPage)
            {
                netPage.ViewModel?.Cleanup();
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("PerformAppExit.Cleanup", ex);
        }

        await Task.Run(() =>
        {
            try
            {
                WinCarePro.Services.Implementations.SettingsService.Instance.FlushPendingSave();
                Services.Implementations.AuditLogService.ShutdownDatabase();
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("PerformAppExit.DbShutdown", ex);
            }
        });

        try
        {
            App.Services?.GetService<Services.Contracts.IBackgroundWatchdogService>()?.Stop();
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("PerformAppExit.WatchdogStop", ex);
        }
        CleanupTrayIcon();

        App.ReleaseSingleInstanceMutex();
        _forceClose = true;
        this.Close();
    }

    private void OnConfirmShutdownClick(object sender, RoutedEventArgs e)
    {
        ExitPowerFlyout.Hide();
        PerformAppExit();
    }

    private void OnMinimizeToTrayClick(object sender, RoutedEventArgs e)
    {
        ExitPowerFlyout.Hide();
        this.AppWindow.Hide();
        InitializeTrayIcon();
        App.Services?.GetService<TelemetryHubService>()?.SetTrayHidden(true);

        // Immediately reclaim background working set memory
        Task.Run(() => TrimProcessMemory());

        var notificationService = App.Services?.GetService<Services.Contracts.INotificationService>();
        notificationService?.ShowToast("WinCare Pro Running", "Application is minimized to the system tray.", Services.Contracts.NotificationSeverity.Info);
    }

    private void ExitPowerFlyout_Opening(object? sender, object e)
    {
        if (MenuMinimizeToTray != null) MenuMinimizeToTray.Text = "Minimize to Tray".T();
        if (MenuShutdown != null) MenuShutdown.Text = "Shutdown".T();
    }

    private void ExitAppButton_Click(object sender, RoutedEventArgs e)
    {
        // Fallback if flyout is not triggered directly
        if (ExitPowerFlyout != null)
        {
            ExitPowerFlyout.ShowAt(ExitAppButton);
        }
        else
        {
            PerformAppExit();
        }
    }

    private void OnWidgetLaunchClick(object sender, RoutedEventArgs e)
    {
    }

    public void UpdateTitleBarExperienceMode(bool isPro)
    {
        // Unified experience mode — all hubs and tools directly accessible
    }

    private void OnCpuChipClick(object sender, RoutedEventArgs e)
    {
        if (RootFrame?.Content is MainPage mp)
        {
            mp.NavigateToPageExternal("Dashboard");
        }
        var notificationService = App.Services?.GetService<Services.Contracts.INotificationService>();
        notificationService?.ShowToast("CPU Telemetry Monitor", "Showing real-time CPU & System performance overview.", Services.Contracts.NotificationSeverity.Info);
    }

    private void OnRamChipClick(object sender, RoutedEventArgs e)
    {
        if (RootFrame?.Content is MainPage mp)
        {
            mp.NavigateToPageExternal("Dashboard");
        }
        var notificationService = App.Services?.GetService<Services.Contracts.INotificationService>();
        notificationService?.ShowToast("RAM Telemetry Monitor".T(), "Showing real-time memory metrics on the Dashboard.".T(), Services.Contracts.NotificationSeverity.Info);
    }

    public void UpdateNotificationBadge()
    {
        this.DispatcherQueue.TryEnqueue(() =>
        {
            int count = Services.Implementations.NotificationService.GetUnreadNotificationsCount();
            if (count > 0)
            {
                NotificationBadge.Visibility = Visibility.Visible;
            }
            else
            {
                NotificationBadge.Visibility = Visibility.Collapsed;
            }
        });
    }

    private void OnMotionPreferenceChanged(object? sender, EventArgs e)
    {
        ApplyMotionPreferences();
    }

    public void ApplyMotionPreferences()
    {
        DispatcherQueue?.TryEnqueue(() =>
        {
            bool allowMotion = !ThemeManager.Instance.IsReducedMotion;
            if (RootFrame?.Content is MainPage mainPage)
            {
                mainPage.ApplyAnimationsEnabled(allowMotion);
            }
        });
    }
}

public class SearchItem
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string PageTag { get; set; } = "";
    public string Keywords { get; set; } = "";
    public string IconGlyph { get; set; } = "";

    public override string ToString() => Title;
}
