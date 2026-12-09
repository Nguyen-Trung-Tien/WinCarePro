using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.ViewModels;

public sealed partial class DefenderPrivacyViewModel : ViewModelBase, IDisposable
{
    private readonly DefenderPrivacyEngine _engine;
    private CancellationTokenSource? _cts;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _realTimeProtectionEnabled;
    [ObservableProperty] private bool _antivirusEnabled;
    [ObservableProperty] private string _signatureVersion = "Unknown";
    [ObservableProperty] private bool _advertisingIdDisabled;
    [ObservableProperty] private bool _diagnosticTelemetryMinimized;

    public DefenderPrivacyViewModel(DefenderPrivacyEngine engine)
    {
        _engine = engine;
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
        var ct = _cts?.Token ?? CancellationToken.None;
        var res = await _engine.SetAdvertisingIdDisabledAsync(disable, ct).ConfigureAwait(false);
        if (res.IsSuccess)
        {
            RunOnUI(() => AdvertisingIdDisabled = disable);
        }
    }

    public async Task ToggleTailoredExperiencesAsync(bool disable)
    {
        var ct = _cts?.Token ?? CancellationToken.None;
        var res = await _engine.SetTailoredExperiencesDisabledAsync(disable, ct).ConfigureAwait(false);
        if (res.IsSuccess)
        {
            RunOnUI(() => DiagnosticTelemetryMinimized = disable);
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
