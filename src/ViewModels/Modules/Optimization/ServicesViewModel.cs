using System;
using System.Collections.ObjectModel;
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

public sealed partial class ServicesViewModel : ViewModelBase, IDisposable
{
    private readonly ServicesEngine _engine;
    private readonly IDialogService? _dialogService;
    private CancellationTokenSource? _cts;

    public ObservableCollection<ServiceEntryInfo> Services { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public ServicesViewModel(ServicesEngine engine, IDialogService? dialogService = null)
    {
        _engine = engine;
        _dialogService = dialogService ?? App.Services?.GetService<IDialogService>();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        RunOnUI(() =>
        {
            IsBusy = true;
            StatusMessage = "Enumerating Windows services...";
        });

        try
        {
            var result = await _engine.GetServicesAsync(ct).ConfigureAwait(false);
            RunOnUI(() =>
            {
                Services.Clear();
                if (result.IsSuccess && result.Data != null)
                {
                    foreach (var s in result.Data) Services.Add(s);
                    StatusMessage = $"Loaded {Services.Count} services.";
                }
                else
                {
                    StatusMessage = result.Message ?? "Failed to enumerate services.";
                }
            });
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("ServicesViewModel.LoadAsync", ex);
        }
        finally
        {
            RunOnUI(() => IsBusy = false);
        }
    }

    public async Task SetRunningAsync(string serviceName, bool start)
    {
        if (IsBusy) return;

        if (!start && _dialogService != null)
        {
            bool confirmed = await _dialogService.ShowConfirmModalAsync(new ConfirmModalOptions(
                Title: "Modal_ServiceStop_Title".T(),
                Message: string.Format("Modal_ServiceStop_Message".T(), serviceName),
                ConfirmText: "Confirm".T(),
                CancelText: "Cancel".T(),
                IsDanger: true)).ConfigureAwait(false);

            if (!confirmed)
            {
                await LoadAsync().ConfigureAwait(false);
                return;
            }
        }

        var ct = _cts?.Token ?? CancellationToken.None;
        RunOnUI(() => IsBusy = true);
        OperationResult? res = null;
        try
        {
            res = await _engine.SetServiceRunningAsync(serviceName, start, ct).ConfigureAwait(false);
            RunOnUI(() => StatusMessage = res.IsSuccess ? $"Service '{serviceName}' updated." : (res.Message ?? "Operation blocked."));
        }
        finally
        {
            RunOnUI(() => IsBusy = false);
        }

        if (res != null && !res.IsSuccess && _dialogService != null)
        {
            await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                Title: "Modal_OperationFailed_Title".T(),
                Message: res.Message ?? "Modal_OperationFailed_Generic".T(),
                ErrorCode: res.ErrorCode,
                CorrelationId: CrashLogger.CurrentCorrelationId,
                ShowRunAsAdminButton: res.ErrorCode == ErrorCodes.OsPermElevationRequired)).ConfigureAwait(false);
        }
        else if (res is { IsSuccess: true })
        {
            _dialogService?.ShowToast("Modal_ToggleSaved_Title".T(), serviceName, ToastSeverity.Success);
        }

        // Always re-sync UI state with actual OS service state (reverts toggle on failure)
        await LoadAsync().ConfigureAwait(false);
    }

    public void Cancel()
    {
        try { _cts?.Cancel(); } catch { /* ignore */ }
        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose() => Cancel();
}
