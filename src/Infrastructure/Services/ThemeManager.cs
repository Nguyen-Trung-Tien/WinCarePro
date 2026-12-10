using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace WinCarePro.Services;

public partial class ThemeManager
{
    private static ThemeManager? _instance;
    public static ThemeManager Instance => _instance ??= new ThemeManager();

    private readonly List<WeakReference<Window>> _registeredWindows = new();
    private readonly List<WeakReference<Page>> _registeredPages = new();
    private readonly Windows.UI.ViewManagement.UISettings? _uiSettings;

    public ElementTheme CurrentTheme { get; private set; } = ElementTheme.Dark;
    public string ThemePreference { get; private set; } = "Dark"; // Dark, Light, System
    public bool IsDark => CurrentTheme == ElementTheme.Dark;
    public string CurrentAccent { get; private set; } = "Default";
    public bool IsTransparencyEnabled => _uiSettings?.AdvancedEffectsEnabled ?? true;
    public bool IsWindowActive { get; private set; } = true;

    /// <summary>
    /// Gets whether Reduced Motion is requested by the user or system accessibility settings.
    /// When true, fluid 3D transformations, mesh glows, and continuous transitions should degrade to static/instant rendering.
    /// </summary>
    public bool IsReducedMotion => !WinCarePro.Shared.Animations.ReducedMotionHelper.AreAnimationsEnabled;

    public event EventHandler? ThemeChanged;
    public event EventHandler? AccentChanged;
    public event EventHandler? MotionPreferenceChanged;
    public event EventHandler<bool>? WindowActivationChanged;

    public void SetWindowActive(bool isActive)
    {
        if (IsWindowActive == isActive) return;
        IsWindowActive = isActive;
        WindowActivationChanged?.Invoke(this, isActive);
    }

    /// <summary>
    /// Notifies registered subscribers that animation or motion settings have changed.
    /// </summary>
    public void NotifyMotionPreferenceChanged()
    {
        MotionPreferenceChanged?.Invoke(this, EventArgs.Empty);
    }

    public Color GetPrimaryAccentColor()
    {
        if (Application.Current.Resources.TryGetValue("PrimaryAccentBrush", out var solidBrushObj) &&
            solidBrushObj is SolidColorBrush solidBrush)
        {
            return solidBrush.Color;
        }

        bool isDark = (CurrentTheme == ElementTheme.Dark);
        return isDark ? Color.FromArgb(255, 15, 108, 189) : Color.FromArgb(255, 2, 132, 199);
    }

    private ThemeManager()
    {
        try
        {
            _uiSettings = new Windows.UI.ViewManagement.UISettings();
            _uiSettings.ColorValuesChanged += OnSystemColorValuesChanged;
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            {
                _uiSettings.AdvancedEffectsEnabledChanged += OnSystemAdvancedEffectsChanged;
            }
            WinCarePro.Shared.Animations.ReducedMotionHelper.SystemAnimationsEnabledChanged += (_, _) =>
            {
                NotifyMotionPreferenceChanged();
            };
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.ctor", ex);
        }
    }

    private void OnSystemColorValuesChanged(Windows.UI.ViewManagement.UISettings sender, object args)
    {
        if (string.Equals(ThemePreference, "System", StringComparison.OrdinalIgnoreCase))
        {
            ApplyThemePreference("System");
        }
    }

    private void OnSystemAdvancedEffectsChanged(Windows.UI.ViewManagement.UISettings sender, object args)
    {
        if (App.MainWindowInstance is MainWindow win)
        {
            win.DispatcherQueue?.TryEnqueue(() =>
            {
                string preferredBackdrop = Implementations.SettingsService.Instance.CurrentSettings?.BackdropType ?? "";
                if (!IsTransparencyEnabled)
                {
                    win.SetBackdropType("solid");
                }
                else
                {
                    win.SetBackdropType(string.IsNullOrEmpty(preferredBackdrop) || preferredBackdrop.Equals("default", StringComparison.OrdinalIgnoreCase)
                        ? (IsDark ? "micaalt" : "mica")
                        : preferredBackdrop);
                }
                win.ApplyTransparency(win.CurrentTransparencyLevel);
                ApplySolidSurfaceFallback();
            });
        }
    }

    public void ApplySolidSurfaceFallback()
    {
        try
        {
            if (Application.Current?.Resources == null) return;
            bool solidFallback = !IsTransparencyEnabled;
            var darkBg = solidFallback ? Color.FromArgb(255, 22, 25, 34) : Color.FromArgb(230, 22, 25, 34);
            var darkHover = solidFallback ? Color.FromArgb(255, 30, 35, 48) : Color.FromArgb(242, 28, 32, 44);
            var lightBg = solidFallback ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(248, 255, 255, 255);
            var lightHover = solidFallback ? Color.FromArgb(255, 248, 250, 252) : Color.FromArgb(255, 241, 245, 249);

            UpdateThemeDictionaryBrush(Application.Current.Resources, "Default", "GlassCardBackgroundBrush", darkBg);
            UpdateThemeDictionaryBrush(Application.Current.Resources, "Default", "GlassCardHoverBackgroundBrush", darkHover);
            UpdateThemeDictionaryBrush(Application.Current.Resources, "Light", "GlassCardBackgroundBrush", lightBg);
            UpdateThemeDictionaryBrush(Application.Current.Resources, "Light", "GlassCardHoverBackgroundBrush", lightHover);
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.ApplySolidSurfaceFallback", ex);
        }
    }

    private static void UpdateThemeDictionaryBrush(ResourceDictionary root, string themeKey, string brushKey, Color color)
    {
        if (root.ThemeDictionaries.TryGetValue(themeKey, out var tdObj) && tdObj is ResourceDictionary td &&
            td.TryGetValue(brushKey, out var brushObj) && brushObj is SolidColorBrush scb)
        {
            scb.Color = color;
        }
        foreach (var merged in root.MergedDictionaries)
        {
            UpdateThemeDictionaryBrush(merged, themeKey, brushKey, color);
        }
    }

    /// <summary>
    /// Resolves a resource by key for the specified <see cref="ElementTheme"/>, checking
    /// ThemeDictionaries across the application resource tree before falling back to top-level resources.
    /// </summary>
    public static T? ResolveThemeResource<T>(string key, ElementTheme theme) where T : class
    {
        var resources = Application.Current?.Resources;
        if (resources == null) return null;

        var effectiveTheme = theme == ElementTheme.Default
            ? (Application.Current?.RequestedTheme == ApplicationTheme.Dark ? ElementTheme.Dark : ElementTheme.Light)
            : theme;
        string themeKey = effectiveTheme == ElementTheme.Light ? "Light" : "Dark";

        if (TryFindInThemeDictionaries<T>(resources, themeKey, key, out var themed))
            return themed;

        if (effectiveTheme == ElementTheme.Dark && TryFindInThemeDictionaries<T>(resources, "Default", key, out var def))
            return def;

        if (resources.TryGetValue(key, out var fallback) && fallback is T typedFallback)
            return typedFallback;

        return null;
    }

    private static bool TryFindInThemeDictionaries<T>(ResourceDictionary root, string themeKey, string key, out T? result) where T : class
    {
        if (root.ThemeDictionaries.TryGetValue(themeKey, out var tdObj) &&
            tdObj is ResourceDictionary td &&
            td.TryGetValue(key, out var val) &&
            val is T typed)
        {
            result = typed;
            return true;
        }

        for (int i = root.MergedDictionaries.Count - 1; i >= 0; i--)
        {
            if (TryFindInThemeDictionaries(root.MergedDictionaries[i], themeKey, key, out result))
                return true;
        }

        result = null;
        return false;
    }

    public ElementTheme ResolveEffectiveTheme(string? preference)
    {
        if (string.Equals(preference, "Light", StringComparison.OrdinalIgnoreCase))
            return ElementTheme.Light;
        if (string.Equals(preference, "System", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var bg = _uiSettings?.GetColorValue(Windows.UI.ViewManagement.UIColorType.Background);
                if (bg.HasValue)
                {
                    // Light background has high luminance
                    bool isOsLight = (bg.Value.R + bg.Value.G + bg.Value.B) > 382;
                    return isOsLight ? ElementTheme.Light : ElementTheme.Dark;
                }
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.ResolveEffectiveTheme", ex);
            }
        }
        return ElementTheme.Dark;
    }

    public void ApplyThemePreference(string? preference)
    {
        ThemePreference = string.IsNullOrWhiteSpace(preference) ? "Dark" : preference;
        ApplyTheme(ResolveEffectiveTheme(ThemePreference));
    }

    public void RegisterWindow(Window window)
    {
        lock (_registeredWindows)
        {
            _registeredWindows.RemoveAll(wr => !wr.TryGetTarget(out _));
            if (!_registeredWindows.Exists(wr => wr.TryGetTarget(out var w) && ReferenceEquals(w, window)))
            {
                _registeredWindows.Add(new WeakReference<Window>(window));
            }
        }

        // Apply current theme and accent immediately to newly registered window
        ApplyThemeToWindow(window, CurrentTheme);
    }

    public void UnregisterWindow(Window window)
    {
        lock (_registeredWindows)
        {
            _registeredWindows.RemoveAll(wr => !wr.TryGetTarget(out var w) || ReferenceEquals(w, window));
        }
    }

    public void RegisterPage(Page page)
    {
        lock (_registeredPages)
        {
            _registeredPages.RemoveAll(wr => !wr.TryGetTarget(out _));
            if (!_registeredPages.Exists(wr => wr.TryGetTarget(out var p) && ReferenceEquals(p, page)))
            {
                _registeredPages.Add(new WeakReference<Page>(page));
            }
        }
        page.RequestedTheme = CurrentTheme;
    }

    public void UnregisterPage(Page page)
    {
        lock (_registeredPages)
        {
            _registeredPages.RemoveAll(wr => !wr.TryGetTarget(out var p) || ReferenceEquals(p, page));
        }
    }

    public void ApplyTheme(ElementTheme theme)
    {
        CurrentTheme = theme;

        if (App.MainWindowInstance is MainWindow win)
        {
            win.DispatcherQueue?.TryEnqueue(() =>
            {
                win.MainRootGrid.RequestedTheme = theme;
                win.MainThemeIcon.Glyph = (theme == ElementTheme.Dark) ? "\uE708" : "\uE706";
                string preferredBackdrop = Implementations.SettingsService.Instance.CurrentSettings?.BackdropType ?? "";
                if (!IsTransparencyEnabled)
                {
                    win.SetBackdropType("solid");
                }
                else if (string.IsNullOrEmpty(preferredBackdrop) || preferredBackdrop.Equals("default", StringComparison.OrdinalIgnoreCase))
                {
                    win.SetBackdropType((theme == ElementTheme.Dark) ? "micaalt" : "mica");
                }
                else
                {
                    win.SetBackdropType(preferredBackdrop);
                }
                win.ApplyTransparency(win.CurrentTransparencyLevel);
                ApplySolidSurfaceFallback();
            });
        }

        // Synchronize all registered windows
        lock (_registeredWindows)
        {
            _registeredWindows.RemoveAll(wr => !wr.TryGetTarget(out _));
            foreach (var wr in _registeredWindows)
            {
                if (wr.TryGetTarget(out var targetWindow))
                {
                    ApplyThemeToWindow(targetWindow, theme);
                }
            }
        }

        // Synchronize all registered pages
        lock (_registeredPages)
        {
            _registeredPages.RemoveAll(wr => !wr.TryGetTarget(out _));
            foreach (var wr in _registeredPages)
            {
                if (wr.TryGetTarget(out var targetPage))
                {
                    targetPage.DispatcherQueue?.TryEnqueue(() =>
                    {
                        targetPage.RequestedTheme = theme;
                    });
                }
            }
        }

        // Re-apply Accent to get theme-aware colors (High contrast vs Glowing)
        ApplyAccent(CurrentAccent);

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyThemeToWindow(Window targetWindow, ElementTheme theme)
    {
        try
        {
            targetWindow.DispatcherQueue?.TryEnqueue(() =>
            {
                if (targetWindow.Content is FrameworkElement root)
                {
                    root.RequestedTheme = theme;
                }

                // Apply Immersive Dark Mode attribute
                try
                {
                    var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(targetWindow);
                    if (hwnd != IntPtr.Zero)
                    {
                        int isDark = (theme == ElementTheme.Dark) ? 1 : 0;
                        DwmSetWindowAttribute(hwnd, 20, ref isDark, sizeof(int));
                    }
                }
                catch (Exception ex)
                {
                    WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.DwmSetWindowAttribute", ex);
                }

                // Title Bar customization
                try
                {
                    if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
                    {
                        var titleBar = targetWindow.AppWindow.TitleBar;
                        titleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Standard;
                        titleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
                        titleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;

                        if (theme == ElementTheme.Dark)
                        {
                            titleBar.ButtonForegroundColor = Microsoft.UI.Colors.White;
                            titleBar.ButtonHoverForegroundColor = Microsoft.UI.Colors.White;
                            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 45, 45, 45);
                            titleBar.ButtonPressedForegroundColor = Microsoft.UI.Colors.White;
                            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(255, 80, 80, 80);
                            titleBar.ButtonInactiveForegroundColor = Microsoft.UI.Colors.Gray;
                        }
                        else
                        {
                            titleBar.ButtonForegroundColor = Microsoft.UI.Colors.Black;
                            titleBar.ButtonHoverForegroundColor = Microsoft.UI.Colors.Black;
                            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 230, 230, 230);
                            titleBar.ButtonPressedForegroundColor = Microsoft.UI.Colors.Black;
                            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(255, 200, 200, 200);
                            titleBar.ButtonInactiveForegroundColor = Microsoft.UI.Colors.Gray;
                        }
                    }
                }
                catch (Exception ex)
                {
                    WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.TitleBarCustomization", ex);
                }
            });
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.ApplyThemeDispatch", ex);
        }
    }

    public void ApplyAccent(string tag)
    {
        CurrentAccent = string.IsNullOrWhiteSpace(tag) ? "Default" : tag;
        bool isDark = (CurrentTheme == ElementTheme.Dark);

        if (Application.Current?.Resources is null)
        {
            AccentChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        try
        {
            Color c0, c1, c2, cyber0, cyber1, cyber2;
            switch (CurrentAccent.ToLower())
            {
                case "green":
                    c0 = isDark ? Color.FromArgb(255, 16, 185, 129) : Color.FromArgb(255, 5, 150, 105);
                    c1 = isDark ? Color.FromArgb(255, 5, 150, 105) : Color.FromArgb(255, 13, 148, 136);
                    c2 = isDark ? Color.FromArgb(255, 4, 120, 87) : Color.FromArgb(255, 2, 132, 199);

                    cyber0 = isDark ? Color.FromArgb(255, 52, 211, 153) : Color.FromArgb(255, 16, 185, 129);
                    cyber1 = isDark ? Color.FromArgb(255, 16, 185, 129) : Color.FromArgb(255, 13, 148, 136);
                    cyber2 = isDark ? Color.FromArgb(255, 6, 182, 212) : Color.FromArgb(255, 2, 132, 199);
                    break;
                case "purple":
                    c0 = isDark ? Color.FromArgb(255, 139, 92, 246) : Color.FromArgb(255, 124, 58, 237);
                    c1 = isDark ? Color.FromArgb(255, 124, 58, 237) : Color.FromArgb(255, 109, 40, 217);
                    c2 = isDark ? Color.FromArgb(255, 109, 40, 217) : Color.FromArgb(255, 79, 70, 229);

                    cyber0 = isDark ? Color.FromArgb(255, 192, 132, 252) : Color.FromArgb(255, 168, 85, 247);
                    cyber1 = isDark ? Color.FromArgb(255, 139, 92, 246) : Color.FromArgb(255, 124, 58, 237);
                    cyber2 = isDark ? Color.FromArgb(255, 99, 102, 241) : Color.FromArgb(255, 99, 102, 241);
                    break;
                case "pink":
                    c0 = isDark ? Color.FromArgb(255, 236, 72, 153) : Color.FromArgb(255, 219, 39, 119);
                    c1 = isDark ? Color.FromArgb(255, 217, 70, 239) : Color.FromArgb(255, 192, 38, 211);
                    c2 = isDark ? Color.FromArgb(255, 192, 132, 252) : Color.FromArgb(255, 147, 51, 234);

                    cyber0 = isDark ? Color.FromArgb(255, 244, 114, 182) : Color.FromArgb(255, 236, 72, 153);
                    cyber1 = isDark ? Color.FromArgb(255, 236, 72, 153) : Color.FromArgb(255, 219, 39, 119);
                    cyber2 = isDark ? Color.FromArgb(255, 168, 85, 247) : Color.FromArgb(255, 168, 85, 247);
                    break;
                case "cyan":
                case "teal":
                    c0 = isDark ? Color.FromArgb(255, 6, 182, 212) : Color.FromArgb(255, 8, 145, 178);
                    c1 = isDark ? Color.FromArgb(255, 14, 165, 233) : Color.FromArgb(255, 2, 132, 199);
                    c2 = isDark ? Color.FromArgb(255, 20, 184, 166) : Color.FromArgb(255, 13, 148, 136);

                    cyber0 = isDark ? Color.FromArgb(255, 103, 232, 249) : Color.FromArgb(255, 6, 182, 212);
                    cyber1 = isDark ? Color.FromArgb(255, 6, 182, 212) : Color.FromArgb(255, 8, 145, 178);
                    cyber2 = isDark ? Color.FromArgb(255, 45, 212, 191) : Color.FromArgb(255, 20, 184, 166);
                    break;
                case "cyberpunk":
                case "neon":
                case "rainbow":
                    // Harmonious Cyberpunk Neon (Electric Cyan -> Royal Purple -> Cyber Pink)
                    c0 = isDark ? Color.FromArgb(255, 0, 242, 254) : Color.FromArgb(255, 6, 182, 212);    // Electric Cyan (#00F2FE / #06B6D4)
                    c1 = isDark ? Color.FromArgb(255, 127, 86, 217) : Color.FromArgb(255, 124, 58, 237);  // Royal Purple (#7F56D9 / #7C3AED)
                    c2 = isDark ? Color.FromArgb(255, 236, 72, 153) : Color.FromArgb(255, 219, 39, 119);  // Cyber Pink (#EC4899 / #DB2777)

                    cyber0 = isDark ? Color.FromArgb(255, 56, 189, 248) : Color.FromArgb(255, 14, 165, 233); // Sky Cyan (#38BDF8)
                    cyber1 = isDark ? Color.FromArgb(255, 168, 85, 247) : Color.FromArgb(255, 147, 51, 234); // Neon Purple (#A855F7)
                    cyber2 = isDark ? Color.FromArgb(255, 244, 114, 182) : Color.FromArgb(255, 236, 72, 153);// Soft Rose Pink (#F472B6)
                    break;
                case "amber":
                    c0 = isDark ? Color.FromArgb(255, 245, 158, 11) : Color.FromArgb(255, 217, 119, 6);
                    c1 = isDark ? Color.FromArgb(255, 217, 119, 6) : Color.FromArgb(255, 234, 88, 12);
                    c2 = isDark ? Color.FromArgb(255, 180, 83, 9) : Color.FromArgb(255, 225, 29, 72);

                    cyber0 = isDark ? Color.FromArgb(255, 251, 191, 36) : Color.FromArgb(255, 245, 158, 11);
                    cyber1 = isDark ? Color.FromArgb(255, 245, 158, 11) : Color.FromArgb(255, 234, 88, 12);
                    cyber2 = isDark ? Color.FromArgb(255, 239, 68, 68) : Color.FromArgb(255, 225, 29, 72);
                    break;
                case "radian":
                case "radiant":
                case "default":
                default: // Default Radiant (Azure - Cyan - Blue)
                    c0 = isDark ? Color.FromArgb(255, 15, 108, 189) : Color.FromArgb(255, 2, 132, 199);
                    c1 = isDark ? Color.FromArgb(255, 2, 132, 199) : Color.FromArgb(255, 14, 165, 233);
                    c2 = isDark ? Color.FromArgb(255, 37, 99, 235) : Color.FromArgb(255, 30, 64, 175);

                    cyber0 = isDark ? Color.FromArgb(255, 56, 189, 248) : Color.FromArgb(255, 14, 165, 233);
                    cyber1 = isDark ? Color.FromArgb(255, 2, 132, 199) : Color.FromArgb(255, 2, 132, 199);
                    cyber2 = isDark ? Color.FromArgb(255, 37, 99, 235) : Color.FromArgb(255, 37, 99, 235);
                    break;
            }

            if (Application.Current.Resources.TryGetValue("PrimaryAccentGradient", out var brushObj) && 
                brushObj is LinearGradientBrush brush)
            {
                if (brush.GradientStops.Count >= 3)
                {
                    brush.GradientStops[0].Color = c0;
                    brush.GradientStops[1].Color = c1;
                    brush.GradientStops[2].Color = c2;
                }
                else if (brush.GradientStops.Count == 2)
                {
                    brush.GradientStops[0].Color = c0;
                    brush.GradientStops[1].Color = c2;
                }
            }

            if (Application.Current.Resources.TryGetValue("CyberAccentGradient", out var cyberBrushObj) &&
                cyberBrushObj is LinearGradientBrush cyberBrush)
            {
                if (cyberBrush.GradientStops.Count >= 3)
                {
                    cyberBrush.GradientStops[0].Color = cyber0;
                    cyberBrush.GradientStops[1].Color = cyber1;
                    cyberBrush.GradientStops[2].Color = cyber2;
                }
                else if (cyberBrush.GradientStops.Count == 2)
                {
                    cyberBrush.GradientStops[0].Color = cyber0;
                    cyberBrush.GradientStops[1].Color = cyber2;
                }
            }

            if (Application.Current.Resources.TryGetValue("PrimaryAccentBrush", out var solidBrushObj) &&
                solidBrushObj is SolidColorBrush solidBrush)
            {
                solidBrush.Color = c0;
            }

            if (Application.Current.Resources.TryGetValue("PrimaryAccentLightBrush", out var lightBrushObj) &&
                lightBrushObj is SolidColorBrush lightBrush)
            {
                lightBrush.Color = Color.FromArgb(isDark ? (byte)28 : (byte)36, c0.R, c0.G, c0.B);
            }

            if (Application.Current.Resources.TryGetValue("PrimaryAccentBorderBrush", out var borderBrushObj) &&
                borderBrushObj is SolidColorBrush borderBrush)
            {
                borderBrush.Color = Color.FromArgb(isDark ? (byte)80 : (byte)120, c0.R, c0.G, c0.B);
            }

            if (Application.Current.Resources.TryGetValue("GlassBorderBrush", out var glassBrushObj) &&
                glassBrushObj is LinearGradientBrush glassBrush && glassBrush.GradientStops.Count >= 2)
            {
                glassBrush.GradientStops[0].Color = Color.FromArgb(isDark ? (byte)37 : (byte)50, c0.R, c0.G, c0.B);
                glassBrush.GradientStops[1].Color = Color.FromArgb(isDark ? (byte)15 : (byte)25, c1.R, c1.G, c1.B);
                if (glassBrush.GradientStops.Count >= 3)
                    glassBrush.GradientStops[2].Color = Color.FromArgb(isDark ? (byte)37 : (byte)50, c0.R, c0.G, c0.B);
            }

            if (Application.Current.Resources.TryGetValue("CyberGlassBorderBrush", out var cyberGlassBrushObj) &&
                cyberGlassBrushObj is LinearGradientBrush cyberGlassBrush && cyberGlassBrush.GradientStops.Count >= 2)
            {
                cyberGlassBrush.GradientStops[0].Color = Color.FromArgb(isDark ? (byte)53 : (byte)65, cyber0.R, cyber0.G, cyber0.B);
                cyberGlassBrush.GradientStops[1].Color = Color.FromArgb(isDark ? (byte)21 : (byte)30, cyber1.R, cyber1.G, cyber1.B);
                if (cyberGlassBrush.GradientStops.Count >= 3)
                    cyberGlassBrush.GradientStops[2].Color = Color.FromArgb(isDark ? (byte)37 : (byte)50, cyber2.R, cyber2.G, cyber2.B);
            }

            if (Application.Current.Resources.TryGetValue("NavActiveIndicatorBrush", out var navBrushObj))
            {
                if (navBrushObj is SolidColorBrush solidNavBrush)
                {
                    solidNavBrush.Color = c0;
                }
                else if (navBrushObj is LinearGradientBrush navBrush && navBrush.GradientStops.Count >= 2)
                {
                    navBrush.GradientStops[0].Color = c0;
                    navBrush.GradientStops[1].Color = c1;
                }
            }

            if (Application.Current.Resources.TryGetValue("AuroraGlowBorderBrush", out var auroraObj) &&
                auroraObj is SolidColorBrush auroraBrush)
            {
                auroraBrush.Color = Color.FromArgb(isDark ? (byte)45 : (byte)70, c0.R, c0.G, c0.B);
            }

            if (Application.Current.Resources.TryGetValue("AppOverlayStartupProgressBrush", out var startupBrushObj) &&
                startupBrushObj is SolidColorBrush startupBrush)
            {
                startupBrush.Color = c0;
            }

            if (Application.Current.Resources.TryGetValue("AppOverlayStartupPercentBrush", out var startupPercentBrushObj) &&
                startupPercentBrushObj is SolidColorBrush startupPercentBrush)
            {
                startupPercentBrush.Color = c0;
            }

            if (Application.Current.Resources.TryGetValue("Asc19ReactorGradient", out var reactorObj) &&
                reactorObj is LinearGradientBrush reactorBrush)
            {
                if (reactorBrush.GradientStops.Count >= 3)
                {
                    reactorBrush.GradientStops[0].Color = c0;
                    reactorBrush.GradientStops[1].Color = c1;
                    reactorBrush.GradientStops[2].Color = c2;
                }
                else if (reactorBrush.GradientStops.Count == 2)
                {
                    reactorBrush.GradientStops[0].Color = c0;
                    reactorBrush.GradientStops[1].Color = c1;
                }
            }

            if (Application.Current.Resources.TryGetValue("Asc19RadarSweepBrush", out var radarObj) &&
                radarObj is LinearGradientBrush radarBrush && radarBrush.GradientStops.Count >= 3)
            {
                radarBrush.GradientStops[0].Color = Color.FromArgb(144, c0.R, c0.G, c0.B);
                radarBrush.GradientStops[1].Color = Color.FromArgb(48, c0.R, c0.G, c0.B);
                radarBrush.GradientStops[2].Color = Color.FromArgb(0, c0.R, c0.G, c0.B);
            }

            // Sync System Accent & control resources
            try
            {
                Application.Current.Resources["SystemAccentColor"] = c0;
                Application.Current.Resources["SystemAccentColorLight1"] = cyber0;
                Application.Current.Resources["SystemAccentColorLight2"] = c1;
                Application.Current.Resources["SystemAccentColorLight3"] = c0;
                Application.Current.Resources["SystemAccentColorDark1"] = c1;
                Application.Current.Resources["SystemAccentColorDark2"] = c2;
                Application.Current.Resources["SystemAccentColorDark3"] = c2;

                SetOrCreateBrush(Application.Current.Resources, "SystemControlHighlightAccentBrush", c0);
                SetOrCreateBrush(Application.Current.Resources, "AccentFillColorDefaultBrush", c0);
                SetOrCreateBrush(Application.Current.Resources, "AccentButtonBackground", c0);
                SetOrCreateBrush(Application.Current.Resources, "AccentFillColorSecondaryBrush", c1);
                SetOrCreateBrush(Application.Current.Resources, "AccentFillColorTertiaryBrush", c2);

                UpdateThemeDictionaryTokens("Default", true, c0, c1, cyber0, cyber1);
                UpdateThemeDictionaryTokens("Dark", true, c0, c1, cyber0, cyber1);
                UpdateThemeDictionaryTokens("Light", false, c0, c1, cyber0, cyber1);
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.ApplyAccentTokens", ex);
            }
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.ApplyAccent", ex);
        }

        AccentChanged?.Invoke(this, EventArgs.Empty);
    }

    private static void UpdateThemeDictionaryTokens(string dictKey, bool dictIsDark, Color c0, Color c1, Color cyber0, Color cyber1)
    {
        try
        {
            if (Application.Current.Resources.ThemeDictionaries.TryGetValue(dictKey, out var dictObj) &&
                dictObj is ResourceDictionary dict)
            {
                SetOrCreateBrush(dict, "SystemAccentColor", c0);
                SetOrCreateBrush(dict, "SystemControlHighlightAccentBrush", c0);
                SetOrCreateBrush(dict, "AccentFillColorDefaultBrush", c0);
                SetOrCreateBrush(dict, "AccentButtonBackground", c0);
                SetOrCreateBrush(dict, "AppBadgeNeutralBg", Color.FromArgb(dictIsDark ? (byte)24 : (byte)32, c0.R, c0.G, c0.B));
                SetOrCreateBrush(dict, "AppBadgeNeutralBorder", Color.FromArgb(dictIsDark ? (byte)53 : (byte)80, c0.R, c0.G, c0.B));
                SetOrCreateBrush(dict, "AppBadgeNeutralFg", dictIsDark ? cyber0 : c0);
                SetOrCreateBrush(dict, "AppRamChipBg", Color.FromArgb(dictIsDark ? (byte)24 : (byte)32, c1.R, c1.G, c1.B));
                SetOrCreateBrush(dict, "AppRamChipBorder", Color.FromArgb(dictIsDark ? (byte)53 : (byte)80, c1.R, c1.G, c1.B));
                SetOrCreateBrush(dict, "AppRamChipFg", dictIsDark ? cyber1 : c1);
            }
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ThemeManager.UpdateThemeDictionaryTokens", ex);
        }
    }

    private static void SetOrCreateBrush(ResourceDictionary dict, string key, Color color)
    {
        if (dict.TryGetValue(key, out var obj) && obj is SolidColorBrush scb)
        {
            scb.Color = color;
        }
        else
        {
            dict[key] = new SolidColorBrush(color);
        }
    }

    [System.Runtime.InteropServices.LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
