using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Concurrency;
using WinCarePro.Core.Models;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Services;
using WinCarePro.Services;
using WinCarePro.Services.Implementations;
using Xunit;

namespace WinCarePro.Tests.Regression;

public class Phase6LeanConsolidationTests
{
    private static string GetSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "WinCarePro.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("WinCarePro.sln not found.");
    }

    [Fact]
    public async Task SystemMaintenanceMutex_PreventsConcurrentLease_AndReleasesOnDispose()
    {
        var mutex = new SystemMaintenanceMutex();
        using var lease1 = await mutex.TryAcquireAsync("TestOp1");
        Assert.NotNull(lease1);
        Assert.True(mutex.IsBusy);
        Assert.Equal("TestOp1", mutex.ActiveOperation);

        using var lease2 = await mutex.TryAcquireAsync("TestOp2");
        Assert.Null(lease2);

        lease1.Dispose();
        Assert.False(mutex.IsBusy);

        using var lease3 = await mutex.TryAcquireAsync("TestOp3");
        Assert.NotNull(lease3);
    }

    [Fact]
    public void ErrorCodes_ConflictMaintenanceBusy_HasI18nParity()
    {
        Assert.True(ErrorCodes.IsKnownCode(ErrorCodes.ConflictMaintenanceBusy));
        string key = ErrorCodes.ToI18nKey(ErrorCodes.ConflictMaintenanceBusy);
        Assert.Equal("Err_ConflictMaintenanceBusy", key);

        var vi = TranslationManager.Instance.GetTranslationForLanguage(key, AppLanguage.Vietnamese);
        var en = TranslationManager.Instance.GetTranslationForLanguage(key, AppLanguage.English);
        Assert.False(string.IsNullOrWhiteSpace(vi));
        Assert.False(string.IsNullOrWhiteSpace(en));
        Assert.NotEqual(key, vi);
        Assert.NotEqual(key, en);
    }

    [Fact]
    public void TelemetryHubService_AdaptsPollingCadence_ByWindowAndTrayState()
    {
        using var hub = new TelemetryHubService();
        Assert.Equal(1000, hub.CurrentIntervalMs);

        hub.SetWindowActive(false);
        Assert.Equal(5000, hub.CurrentIntervalMs);

        hub.SetTrayHidden(true);
        Assert.Equal(Timeout.Infinite, hub.CurrentIntervalMs);

        hub.SetHudVisible(true);
        Assert.Equal(1000, hub.CurrentIntervalMs);

        var snap = hub.PollNow();
        Assert.InRange(snap.RamPercent, 0, 100);
        Assert.InRange(snap.DiskPercent, 0, 100);
    }

    [Fact]
    public async Task ServicesEngine_BlocksProtectedServices_WithSvcProtected()
    {
        var engine = new ServicesEngine(new ServiceSafetyService());
        var res = await engine.SetServiceRunningAsync("RpcSs", start: false);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCodes.SvcProtected, res.ErrorCode);
    }

    [Fact]
    public async Task NewEngines_RespectPreCancelledToken()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var diskRes = await new DiskAnalyzerEngine().AnalyzeDriveAsync("C:\\", cts.Token);
        Assert.False(diskRes.IsSuccess);
        Assert.Equal(ErrorCodes.OpCancelled, diskRes.ErrorCode);

        var smartRes = await new SmartHealthEngine().InspectDrivesAsync(cts.Token);
        Assert.False(smartRes.IsSuccess);
        Assert.Equal(ErrorCodes.OpCancelled, smartRes.ErrorCode);

        var startupRes = await new StartupEngine().GetStartupItemsAsync(cts.Token);
        Assert.False(startupRes.IsSuccess);
        Assert.Equal(ErrorCodes.OpCancelled, startupRes.ErrorCode);

        var privacyRes = await new DefenderPrivacyEngine().GetStatusAsync(cts.Token);
        Assert.False(privacyRes.IsSuccess);
        Assert.Equal(ErrorCodes.OpCancelled, privacyRes.ErrorCode);
    }

    [Fact]
    public void LeanPruning_Contracts_AreEnforcedInSource()
    {
        string root = GetSolutionRoot();

        // 1. SpeedTest removed
        Assert.False(File.Exists(Path.Combine(root, "src", "Engines", "Monitoring", "NetworkEngine.SpeedTest.cs")));
        Assert.False(File.Exists(Path.Combine(root, "src", "Core", "Models", "SpeedTestResult.cs")));

        // 2. AmbientAuraMesh & Shimmer removed
        string mainWindowXaml = File.ReadAllText(Path.Combine(root, "src", "Presentation", "Views", "MainWindow.xaml"));
        Assert.DoesNotContain("AmbientAuraMesh", mainWindowXaml);

        string appStyles = File.ReadAllText(Path.Combine(root, "src", "Presentation", "Styles", "AppStyles.xaml"));
        Assert.DoesNotContain("ShimmerSweepBrush", appStyles);

        // 3. Registry Cleaner UI removed from RepairPage
        string repairXaml = File.ReadAllText(Path.Combine(root, "src", "Presentation", "Views", "Repair", "RepairPage.xaml"));
        Assert.DoesNotContain("BtnTabRegistry", repairXaml);
        Assert.DoesNotContain("SectionRegistry", repairXaml);

        // 4. System-wide EmptyWorkingSet removed from DesktopHudWindow
        string hudCs = File.ReadAllText(Path.Combine(root, "src", "Presentation", "Views", "Hud", "DesktopHudWindow.xaml.cs"));
        Assert.DoesNotContain("EmptyWorkingSet", hudCs);

        // 5. 6+1 Workspaces present in MainPage.xaml
        string mainPageXaml = File.ReadAllText(Path.Combine(root, "src", "Presentation", "Views", "MainPage.xaml"));
        Assert.Contains("NavDashboard", mainPageXaml);
        Assert.Contains("NavCleanupDisk", mainPageXaml);
        Assert.Contains("NavAppsUpdates", mainPageXaml);
        Assert.Contains("NavStartupServices", mainPageXaml);
        Assert.Contains("NavRepair", mainPageXaml);
        Assert.Contains("NavNetworkPrivacy", mainPageXaml);
        Assert.Contains("NavSettings", mainPageXaml);
    }
}
