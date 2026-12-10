using System.Threading;
using WinCarePro.Core.Helpers;
using WinCarePro.Infrastructure.Services;
using WinCarePro.Shared.Animations;
using Xunit;

namespace WinCarePro.Tests.Regression;

public sealed class Phase10MotionAndJankTests
{
    [Fact]
    public void TelemetryHubService_CadenceAdaptsToActiveInactiveDashboardAndTray()
    {
        using var hub = new TelemetryHubService();
        Assert.Equal(1000, hub.CurrentIntervalMs); // Active + Dashboard

        hub.SetWindowActive(false);
        Assert.Equal(5000, hub.CurrentIntervalMs); // Throttled when Inactive

        hub.SetWindowActive(true);
        hub.SetDashboardActive(false);
        Assert.Equal(Timeout.Infinite, hub.CurrentIntervalMs); // Paused on other Workspaces

        hub.SetHudVisible(true);
        Assert.Equal(1000, hub.CurrentIntervalMs); // Active when HUD visible

        hub.SetHudVisible(false);
        hub.SetDashboardActive(true);
        hub.SetTrayHidden(true);
        Assert.Equal(Timeout.Infinite, hub.CurrentIntervalMs); // Paused in System Tray
    }

    [Fact]
    public void ReducedMotionHelper_DisablesAnimationsWhenWindowInactive()
    {
        bool previous = ReducedMotionHelper.IsWindowActive;
        try
        {
            ReducedMotionHelper.IsWindowActive = false;
            Assert.False(ReducedMotionHelper.AreAnimationsEnabled);

            ReducedMotionHelper.IsWindowActive = true;
            // Restores to system/user setting (no exception thrown)
            _ = ReducedMotionHelper.AreAnimationsEnabled;
        }
        finally
        {
            ReducedMotionHelper.IsWindowActive = previous;
        }
    }

    [Fact]
    public void ProgressThrottle_DropsRapidBursts_AndPreservesTerminalValues()
    {
        var throttle = new ProgressThrottle(120);

        Assert.True(throttle.ShouldDispatch(0, nowMs: 1000));
        Assert.True(throttle.ShouldDispatch(10, nowMs: 1120));
        Assert.False(throttle.ShouldDispatch(15, nowMs: 1150)); // Within 120ms
        Assert.False(throttle.ShouldDispatch(20, nowMs: 1200)); // Within 120ms
        Assert.True(throttle.ShouldDispatch(25, nowMs: 1250));  // >= 120ms elapsed
        Assert.True(throttle.ShouldDispatch(100, nowMs: 1260)); // Terminal 100% always passes
    }
}
