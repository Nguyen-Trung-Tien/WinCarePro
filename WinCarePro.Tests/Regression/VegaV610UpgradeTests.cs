using System;
using System.IO;
using System.Threading.Tasks;
using WinCarePro.Core;
using WinCarePro.Shared.Animations;
using WinCarePro.ViewModels;
using Xunit;

namespace WinCarePro.Tests.Regression;

[Collection("Database Tests")]
public class VegaV610UpgradeTests
{
    private static string GetSolutionRoot()
    {
        var current = AppDomain.CurrentDomain.BaseDirectory;
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(Path.Combine(current, "WinCarePro.sln")) || Directory.Exists(Path.Combine(current, "src")))
                return current;
            current = Directory.GetParent(current)?.FullName ?? "";
        }
        return Directory.GetCurrentDirectory();
    }

    [Fact]
    public async Task NotificationViewModel_LoadsAndResetsBusyStateCleanly()
    {
        var vm = new NotificationViewModel();

        var notifResult = await vm.LoadNotificationsAsync();
        Assert.True(notifResult.IsSuccess);
        Assert.False(vm.IsBusy);

        var logsResult = await vm.LoadLogsAsync();
        Assert.True(logsResult.IsSuccess);
        Assert.False(vm.IsBusy);

        var markReadResult = await vm.MarkAllNotificationsAsReadAsync();
        Assert.True(markReadResult.IsSuccess);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public void SettingsViewModel_ResolvesV610VegaMetadata()
    {
        var vm = new SettingsViewModel();
        Assert.Equal(AppConstants.DisplayVersion, vm.AppVersion);
        Assert.Equal($"{AppConstants.DisplayVersion} {AppConstants.Codename}", vm.VersionWithCodename);
        Assert.Contains(AppConstants.VersionString, vm.SystemBadgeText);
        Assert.Contains(AppConstants.Codename, vm.SystemBadgeText);
    }

    [Fact]
    public void NormalizedServiceFilenames_AndDiRegistrations_AreConsistent()
    {
        var root = GetSolutionRoot();

        Assert.True(File.Exists(Path.Combine(root, "src", "Engines", "Diagnostics", "SystemSnapshotService.cs")));
        Assert.True(File.Exists(Path.Combine(root, "src", "Engines", "Repair", "SmartFixService.cs")));
        Assert.True(File.Exists(Path.Combine(root, "src", "Engines", "Repair", "UndoManagerService.cs")));

        Assert.False(File.Exists(Path.Combine(root, "src", "Engines", "Diagnostics", "SystemSnapshotEngine.cs")));
        Assert.False(File.Exists(Path.Combine(root, "src", "Engines", "Repair", "SmartFixEngine.cs")));
        Assert.False(File.Exists(Path.Combine(root, "src", "Engines", "Repair", "UndoManagerEngine.cs")));

        var appCs = File.ReadAllText(Path.Combine(root, "src", "App.xaml.cs"));
        Assert.Contains("ISmartFixService, SmartFixService", appCs);
        Assert.Contains("AddSingleton<UndoManagerService>()", appCs);
        Assert.Contains("AddTransient<NotificationViewModel>()", appCs);
    }

    [Fact]
    public void AllEightModulePages_AdoptAuraPageHeader()
    {
        var root = GetSolutionRoot();
        string[] pages =
        {
            Path.Combine("Dashboard", "DashboardPage.xaml"),
            Path.Combine("Cleaner", "JunkPage.xaml"),
            Path.Combine("Network", "NetworkPage.xaml"),
            Path.Combine("Notifications", "NotificationPage.xaml"),
            Path.Combine("Repair", "RepairPage.xaml"),
            Path.Combine("Settings", "SettingsPage.xaml"),
            Path.Combine("Uninstall", "UninstallPage.xaml"),
            Path.Combine("Updates", "UpdaterPage.xaml")
        };

        foreach (var rel in pages)
        {
            var fullPath = Path.Combine(root, "src", "Presentation", "Views", rel);
            Assert.True(File.Exists(fullPath), $"Missing page XAML: {fullPath}");
            var content = File.ReadAllText(fullPath);
            Assert.Contains("<controls:AuraPageHeader", content);
        }
    }

    [Fact]
    public void Fluent2DesignTokens_DefinesAuraSemanticTokensAcrossThemes()
    {
        var root = GetSolutionRoot();
        var tokensContent = File.ReadAllText(Path.Combine(root, "src", "Presentation", "Styles", "Fluent2DesignTokens.xaml"));

        Assert.Contains("x:Key=\"Default\"", tokensContent);
        Assert.Contains("x:Key=\"Light\"", tokensContent);
        Assert.Contains("x:Key=\"HighContrast\"", tokensContent);
        Assert.Contains("x:Key=\"AuraAccentGoodBrush\"", tokensContent);
        Assert.Contains("x:Key=\"AuraBadgeWarningFg\"", tokensContent);
        Assert.Contains("x:Key=\"AuraHeroOnAccentBrush\"", tokensContent);
    }

    [Fact]
    public void FluidAnimationHelper_HandlesNullInputsSafely_AndUsesRealGpuHoverLift()
    {
        var ex = Record.Exception(() =>
        {
            FluidAnimationHelper.ApplyCardHoverElevation(null!);
            FluidAnimationHelper.ApplyButtonPressPhysics(null!);
            FluidAnimationHelper.ApplyShimmerEffect(null!);
            FluidAnimationHelper.StopShimmerEffect(null!);
            FluidAnimationHelper.ApplyPulseGlow(null!);
            FluidAnimationHelper.StopPulseGlow(null!);
            FluidAnimationHelper.AnimateFloatingDeck(null!, true);
        });
        Assert.Null(ex);

        var root = GetSolutionRoot();
        var helperSrc = File.ReadAllText(Path.Combine(root, "src", "Presentation", "Styles", "Animations", "FluidAnimationHelper.cs"));
        Assert.Contains("Translation.Y", helperSrc);
        Assert.Contains("PointerCanceled", helperSrc);
        Assert.Contains("element.Unloaded +=", helperSrc);
        Assert.Contains("ReducedMotionHelper.AreAnimationsEnabled", helperSrc);
    }
}
