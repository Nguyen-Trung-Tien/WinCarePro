using System;
using Windows.UI.ViewManagement;

namespace WinCarePro.Shared.Animations;

/// <summary>
/// Provides global accessibility checks for Reduced Motion / Windows animation settings.
/// When animations are disabled by the user or system accessibility options, transitions
/// execute instantaneously or with gentle fades to maintain smooth usability.
/// </summary>
public static class ReducedMotionHelper
{
    private static UISettings? _uiSettings;
    private static bool _animationsEnabled = true;

    public static bool IsWindowActive { get; set; } = true;

    public static event EventHandler? SystemAnimationsEnabledChanged;

    static ReducedMotionHelper()
    {
        try
        {
            _uiSettings = new UISettings();
            _animationsEnabled = _uiSettings.AnimationsEnabled;

            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            {
                _uiSettings.AnimationsEnabledChanged += (s, e) =>
                {
                    _animationsEnabled = s.AnimationsEnabled;
                    SystemAnimationsEnabledChanged?.Invoke(null, EventArgs.Empty);
                };
            }
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ReducedMotionHelper.ctor", ex);
            _animationsEnabled = true;
        }
    }

    /// <summary>
    /// Gets whether animations are enabled (checking both app settings and system accessibility settings).
    /// </summary>
    public static bool AreAnimationsEnabled
    {
        get
        {
            if (!_animationsEnabled || !IsWindowActive) return false;
            try
            {
                if (!WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings.EnableAnimations)
                {
                    return false;
                }
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ReducedMotionHelper.AreAnimationsEnabled", ex);
            }
            return true;
        }
    }
}
