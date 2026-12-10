using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.Core.Models;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;

namespace WinCarePro.ViewModels;

public sealed partial class DefenderPrivacyViewModel : ViewModelBase, IDisposable
{
    private readonly DefenderPrivacyEngine _engine;
    private readonly IDialogService? _dialogService;
    private CancellationTokenSource? _cts;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _realTimeProtectionEnabled;
    [ObservableProperty] private bool _antivirusEnabled;
    [ObservableProperty] private string _signatureVersion = "Unknown";
    [ObservableProperty] private bool _advertisingIdDisabled;
    [ObservableProperty] private bool _diagnosticTelemetryMinimized;

    public DefenderPrivacyViewModel(DefenderPrivacyEngine engine, IDialogService? dialogService = null)
    {
        _engine = engine;
        _dialogService = dialogService ?? App.Services?.GetService<IDialogService>();
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsBusy) return;
        Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        RunOnUI(() =>
        {
            IsBusy = true;
            StatusMessage = "Checking Windows Defender & Privacy status...";
        });

        try
        {
            var res = await _engine.GetStatusAsync(ct).ConfigureAwait(false);
            RunOnUI(() =>
            {
                if (res.IsSuccess && res.Data != null)
                {
                    RealTimeProtectionEnabled = res.Data.RealTimeProtectionEnabled;
                    AntivirusEnabled = res.Data.AntivirusEnabled;
                    SignatureVersion = res.Data.SignatureVersion;
                    AdvertisingIdDisabled = res.Data.AdvertisingIdDisabled;
                    DiagnosticTelemetryMinimized = res.Data.DiagnosticTelemetryMinimized;
                    StatusMessage = RealTimeProtectionEnabled ? "Windows Defender Active" : "Defender Status Unavailable";
                }
                else
                {
                    StatusMessage = res.Message ?? "Failed to read Defender status.";
                }
            });
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DefenderPrivacyViewModel.RefreshAsync", ex);
        }
        finally
        {
            RunOnUI(() => IsBusy = false);
        }
    }

    public async Task ToggleAdvertisingIdAsync(bool disable)
    {
        bool previous = AdvertisingIdDisabled;
        if (_dialogService != null)
        {
            bool confirmed = await _dialogService.ShowConfirmModalAsync(new ConfirmModalOptions(
                Title: "Modal_PrivacyPolicy_Title".T(),
                Message: "Modal_PrivacyPolicy_Message".T(),
                ConfirmText: "Confirm".T(),
                CancelText: "Cancel".T())).ConfigureAwait(false);
            if (!confirmed)
            {
                RunOnUI(() => AdvertisingIdDisabled = previous);
                return;
            }
        }

        var ct = _cts?.Token ?? CancellationToken.None;
        var res = await _engine.SetAdvertisingIdDisabledAsync(disable, ct).ConfigureAwait(false);
        if (res.IsSuccess)
        {
            RunOnUI(() => AdvertisingIdDisabled = disable);
            _dialogService?.ShowToast("Modal_ToggleSaved_Title".T(), "Advertising ID", ToastSeverity.Success);
        }
        else
        {
            RunOnUI(() => AdvertisingIdDisabled = previous);
            if (_dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                    Title: "Modal_OperationFailed_Title".T(),
                    Message: res.Message ?? "Modal_OperationFailed_Generic".T(),
                    ErrorCode: res.ErrorCode,
                    CorrelationId: CrashLogger.CurrentCorrelationId,
                    ShowRunAsAdminButton: res.ErrorCode == ErrorCodes.OsPermElevationRequired)).ConfigureAwait(false);
            }
        }
    }

    public async Task ToggleTailoredExperiencesAsync(bool disable)
    {
        bool previous = DiagnosticTelemetryMinimized;
        if (_dialogService != null)
        {
            bool confirmed = await _dialogService.ShowConfirmModalAsync(new ConfirmModalOptions(
                Title: "Modal_PrivacyPolicy_Title".T(),
                Message: "Modal_PrivacyPolicy_Message".T(),
                ConfirmText: "Confirm".T(),
                CancelText: "Cancel".T())).ConfigureAwait(false);
            if (!confirmed)
            {
                RunOnUI(() => DiagnosticTelemetryMinimized = previous);
                return;
            }
        }

        var ct = _cts?.Token ?? CancellationToken.None;
        var res = await _engine.SetTailoredExperiencesDisabledAsync(disable, ct).ConfigureAwait(false);
        if (res.IsSuccess)
        {
            RunOnUI(() => DiagnosticTelemetryMinimized = disable);
            _dialogService?.ShowToast("Modal_ToggleSaved_Title".T(), "Tailored Experiences", ToastSeverity.Success);
        }
        else
        {
            RunOnUI(() => DiagnosticTelemetryMinimized = previous);
            if (_dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                    Title: "Modal_OperationFailed_Title".T(),
                    Message: res.Message ?? "Modal_OperationFailed_Generic".T(),
                    ErrorCode: res.ErrorCode,
                    CorrelationId: CrashLogger.CurrentCorrelationId,
                    ShowRunAsAdminButton: res.ErrorCode == ErrorCodes.OsPermElevationRequired)).ConfigureAwait(false);
            }
        }
    }

    public void Cancel()
    {
        try { _cts?.Cancel(); } catch { /* ignore */ }
        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose() => Cancel();
}
