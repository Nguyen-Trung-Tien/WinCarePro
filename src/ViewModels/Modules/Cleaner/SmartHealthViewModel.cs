using System;
using System.Collections.ObjectModel;
using System.Linq;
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

public sealed partial class SmartHealthViewModel : ViewModelBase, IDisposable
{
    private readonly SmartHealthEngine _engine;
    private readonly IDialogService? _dialogService;
    private CancellationTokenSource? _cts;

    public ObservableCollection<SmartDriveInfo> Drives { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public SmartHealthViewModel(SmartHealthEngine engine, IDialogService? dialogService = null)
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
            StatusMessage = "Inspecting S.M.A.R.T drive telemetry...";
        });

        try
        {
            var result = await _engine.InspectDrivesAsync(ct).ConfigureAwait(false);
            bool anyUnsupported = false;
            RunOnUI(() =>
            {
                Drives.Clear();
                if (result.IsSuccess && result.Data != null)
                {
                    foreach (var d in result.Data) Drives.Add(d);
                    anyUnsupported = Drives.Count > 0 && Drives.All(d => !d.IsSensorSupported);
                    StatusMessage = anyUnsupported
                        ? "Smart_SensorUnsupported".T()
                        : $"Detected {Drives.Count} physical drive(s).";
                }
                else
                {
                    StatusMessage = result.Message ?? "S.M.A.R.T inspection failed.";
                }
            });

            if (result.IsSuccess && anyUnsupported && _dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                    Title: "Modal_SmartUnsupported_Title".T(),
                    Message: ErrorCodes.ToI18nKey(ErrorCodes.SmartUnsupported).T(),
                    ErrorCode: ErrorCodes.SmartUnsupported,
                    CorrelationId: CrashLogger.CurrentCorrelationId)).ConfigureAwait(false);
            }
            else if (!result.IsSuccess && result.ErrorCode != ErrorCodes.OpCancelled && _dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                    Title: "Modal_OperationFailed_Title".T(),
                    Message: result.Message ?? "S.M.A.R.T inspection failed.",
                    ErrorCode: result.ErrorCode,
                    CorrelationId: CrashLogger.CurrentCorrelationId)).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("SmartHealthViewModel.RefreshAsync", ex);
        }
        finally
        {
            RunOnUI(() => IsBusy = false);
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
