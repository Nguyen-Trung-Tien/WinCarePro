using System;
using System.Linq;
using WinCarePro.Core.Models;
using WinCarePro.Services.Contracts;
using Xunit;

namespace WinCarePro.Tests.Services;

public class DialogServiceContractTests
{
    [Fact]
    public void ConfirmModalOptions_SupportsDangerAndBackupStatus()
    {
        var opts = new ConfirmModalOptions(
            Title: "Delete",
            Message: "Confirm?",
            ConfirmText: "Delete",
            CancelText: "Cancel",
            IsDanger: true,
            BackupStatusText: "Backup ready");

        Assert.True(opts.IsDanger);
        Assert.Equal("Backup ready", opts.BackupStatusText);
    }

    [Fact]
    public void ProgressModalOptions_BlocksLightDismissByDefault()
    {
        var opts = new ProgressModalOptions("Repairing");
        Assert.True(opts.BlockLightDismiss);
        Assert.True(opts.AllowCancel);
    }

    [Fact]
    public void AlertModalOptions_PreservesErrorCodeAndCorrelationId()
    {
        var opts = new AlertModalOptions(
            Title: "Permission Denied",
            Message: "Admin required",
            ErrorCode: "OS_PERM_ADMIN_REQUIRED",
            CorrelationId: "ABC12345",
            RetryButtonText: "Retry");

        Assert.Equal("OS_PERM_ADMIN_REQUIRED", opts.ErrorCode);
        Assert.Equal("ABC12345", opts.CorrelationId);
        Assert.Equal("Retry", opts.RetryButtonText);
    }

    [Fact]
    public void SuccessModalOptions_StoresStructuredMetrics()
    {
        var opts = new SuccessModalOptions(
            Title: "Cleaned",
            Message: "Done",
            ItemsCount: 42,
            ReclaimedBytes: 1_073_741_824,
            Duration: TimeSpan.FromSeconds(3.5));

        Assert.Equal(42, opts.ItemsCount);
        Assert.Equal(1_073_741_824, opts.ReclaimedBytes);
        Assert.Equal(3.5, opts.Duration!.Value.TotalSeconds);
    }

    [Fact]
    public void IDialogService_ExposesAllFourModalContractsAndToast()
    {
        var methods = typeof(IDialogService).GetMethods().Select(m => m.Name).ToHashSet();
        Assert.Contains(nameof(IDialogService.ShowConfirmModalAsync), methods);
        Assert.Contains(nameof(IDialogService.ShowProgressModalAsync), methods);
        Assert.Contains(nameof(IDialogService.ShowAlertModalAsync), methods);
        Assert.Contains(nameof(IDialogService.ShowSuccessModalAsync), methods);
        Assert.Contains(nameof(IDialogService.ShowToast), methods);
    }
}
