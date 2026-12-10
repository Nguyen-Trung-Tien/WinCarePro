using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using WinCarePro.Core.Helpers;
using WinCarePro.Core.Models;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Services;
using WinCarePro.Models;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;
using WinCarePro.Services.Implementations;
using WinCarePro.ViewModels;
using Xunit;

namespace WinCarePro.Tests.Regression;

public sealed class Phase9AuditRegressionTests
{
    private sealed class MockDialogService : IDialogService
    {
        public bool ConfirmResult { get; set; } = true;
        public int ConfirmCalls { get; private set; }
        public int ProgressCalls { get; private set; }
        public int AlertCalls { get; private set; }
        public int SuccessCalls { get; private set; }
        public int ToastCalls { get; private set; }
        public AlertModalOptions? LastAlert { get; private set; }
        public ConfirmModalOptions? LastConfirm { get; private set; }

        public void SetXamlRoot(XamlRoot xamlRoot) { }
        public Task<CleaningAction> ShowLockingAppsDialogAsync(List<LockingAppInfo> apps) => Task.FromResult(default(CleaningAction));
        public Task<bool> ShowForceClosePromptAsync(string appName) => Task.FromResult(false);
        public Task ShowMessageAsync(string title, string content) => Task.CompletedTask;
        public Task<bool> ShowForceUninstallPromptAsync(string appName) => Task.FromResult(false);
        public Task<bool> ShowConfirmAsync(string title, string message, string confirmText = "Confirm", string cancelText = "Cancel", bool isDestructive = false) => Task.FromResult(ConfirmResult);
        public Task ShowSuccessAsync(string title, string message, string? detailLog = null) => Task.CompletedTask;
        public Task ShowWarningAsync(string title, string message, string? detailLog = null) => Task.CompletedTask;
        public Task ShowErrorAsync(string title, string message, string? detailLog = null) => Task.CompletedTask;

        public Task<bool> ShowConfirmModalAsync(ConfirmModalOptions options)
        {
            ConfirmCalls++;
            LastConfirm = options;
            return Task.FromResult(ConfirmResult);
        }

        public async Task<bool> ShowProgressModalAsync(ProgressModalOptions options, Func<IProgress<DialogProgressUpdate>, CancellationToken, Task> work)
        {
            ProgressCalls++;
            await work(new Progress<DialogProgressUpdate>(), CancellationToken.None);
            return true;
        }

        public Task<AlertModalResult> ShowAlertModalAsync(AlertModalOptions options)
        {
            AlertCalls++;
            LastAlert = options;
            return Task.FromResult(AlertModalResult.Closed);
        }

        public Task ShowSuccessModalAsync(SuccessModalOptions options)
        {
            SuccessCalls++;
            return Task.CompletedTask;
        }

        public void ShowToast(string title, string message, ToastSeverity severity = ToastSeverity.Success, int durationMs = 3500)
        {
            ToastCalls++;
        }
    }

    [Fact]
    public async Task ProcessRunner_NonZeroExitCode_ReturnsFailureWithExitCode()
    {
        var res = await ProcessRunner.RunAsync(
            "cmd.exe",
            new[] { "/c", "exit", "42" },
            TimeSpan.FromSeconds(5));

        Assert.False(res.Success);
        Assert.Equal(42, res.ExitCode);
    }

    [Fact]
    public async Task ProcessRunner_Timeout_PreservesTimeoutErrorMessage()
    {
        var res = await ProcessRunner.RunAsync(
            "powershell.exe",
            new[] { "-NoProfile", "-Command", "Start-Sleep -Seconds 5" },
            TimeSpan.FromMilliseconds(200));

        Assert.False(res.Success);
        Assert.True(res.TimedOut);
        Assert.False(string.IsNullOrWhiteSpace(res.Error));
    }

    [Fact]
    public void DiskAnalyzerEngine_SkipsReparsePoints_AndCountsNormalFiles()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"WinCare_DiskTest_{Guid.NewGuid():N}");
        string normalDir = Path.Combine(tempRoot, "Normal");
        string linkDir = Path.Combine(tempRoot, "LinkFolder");
        Directory.CreateDirectory(normalDir);
        string filePath = Path.Combine(normalDir, "sample.bin");
        File.WriteAllBytes(filePath, new byte[4096]);

        try
        {
            bool symlinkCreated = false;
            try
            {
                Directory.CreateSymbolicLink(linkDir, normalDir);
                symlinkCreated = true;
            }
            catch
            {
                // Creating symlinks may require Developer Mode or Admin on some CI machines
            }

            long size = DiskAnalyzerEngine.CalculateDirectorySizeSafe(new DirectoryInfo(tempRoot), 0, 3, CancellationToken.None);
            Assert.Equal(4096, size);
            if (symlinkCreated)
            {
                Assert.True((new DirectoryInfo(linkDir).Attributes & FileAttributes.ReparsePoint) != 0);
            }
        }
        finally
        {
            if (Directory.Exists(linkDir)) Directory.Delete(linkDir, false);
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    [Fact]
    public void SmartDriveInfo_UnsupportedSensor_NeverDisplaysZeroCelsius()
    {
        var unsupported = new SmartDriveInfo(
            Model: "NVMe Test Drive",
            InterfaceType: "NVMe",
            SizeBytes: 512_000_000_000,
            Status: "OK",
            PredictFailure: false,
            TemperatureCelsius: null,
            IsSensorSupported: false,
            SensorStatusReason: ErrorCodes.SmartUnsupported);

        Assert.Null(unsupported.TemperatureCelsius);
        Assert.False(unsupported.IsSensorSupported);
        Assert.DoesNotContain("0 °C", unsupported.TemperatureDisplay, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\My App\\unins000.exe\" /SILENT /NORESTART", "C:\\Program Files\\My App\\unins000.exe", new[] { "/SILENT", "/NORESTART" })]
    [InlineData("\"C:\\Program Files\\App\\uninstall.exe\" /D=\"C:\\Program Files\\My Data\"", "C:\\Program Files\\App\\uninstall.exe", new[] { "/D=C:\\Program Files\\My Data" })]
    [InlineData("msiexec.exe /X{12345678-1234-1234-1234-1234567890AB} /qn", "msiexec.exe", new[] { "/X{12345678-1234-1234-1234-1234567890AB}", "/qn" })]
    public void UninstallEngine_ParseUninstallCommand_HandlesQuotedPathsAndQuotedArgs(
        string commandLine,
        string expectedExe,
        string[] expectedArgs)
    {
        var (exe, args) = UninstallEngine.ParseUninstallCommand(commandLine);

        Assert.Equal(expectedExe, exe);
        Assert.Equal(expectedArgs, args);
    }

    [Fact]
    public void SpeedTestEngine_CalculateMbps_ExactFormula()
    {
        // 12,500,000 bytes in 1.0 second = 100.0 Mbps
        double mbps = SpeedTestEngine.CalculateMbps(12_500_000, 1.0);
        Assert.Equal(100.0, mbps);
    }

    [Fact]
    public async Task ServicesViewModel_ProtectedService_ShowsAlertModalAndDoesNotSucceed()
    {
        var mockDialog = new MockDialogService { ConfirmResult = true };
        var vm = new ServicesViewModel(new ServicesEngine(new ServiceSafetyService()), mockDialog);

        await vm.SetRunningAsync("RpcSs", start: false);

        Assert.Equal(1, mockDialog.ConfirmCalls);
        Assert.Equal(1, mockDialog.AlertCalls);
        Assert.Equal(ErrorCodes.SvcProtected, mockDialog.LastAlert?.ErrorCode);
    }

    [Fact]
    public async Task DefenderPrivacyViewModel_WhenConfirmCancelled_RevertsToggleState()
    {
        var mockDialog = new MockDialogService { ConfirmResult = false };
        var vm = new DefenderPrivacyViewModel(new DefenderPrivacyEngine(), mockDialog)
        {
            AdvertisingIdDisabled = false
        };

        await vm.ToggleAdvertisingIdAsync(disable: true);

        Assert.Equal(1, mockDialog.ConfirmCalls);
        Assert.False(vm.AdvertisingIdDisabled);
    }

    [Fact]
    public async Task SettingsViewModel_DirtyStateGuard_PromptsAndRespectsCancel()
    {
        var mockDialog = new MockDialogService { ConfirmResult = false };
        var vm = new SettingsViewModel(mockDialog);
        vm.MarkDirty();

        bool canLeave = await vm.ConfirmLeaveAsync();

        Assert.False(canLeave);
        Assert.Equal(1, mockDialog.ConfirmCalls);
        Assert.True(mockDialog.LastConfirm?.IsDanger);
        Assert.True(vm.HasUnsavedChanges);

        mockDialog.ConfirmResult = true;
        bool canLeaveAfterConfirm = await vm.ConfirmLeaveAsync();

        Assert.True(canLeaveAfterConfirm);
        Assert.False(vm.HasUnsavedChanges);
    }
}
