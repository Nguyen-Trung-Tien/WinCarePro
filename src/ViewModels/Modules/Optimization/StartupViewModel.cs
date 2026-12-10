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

public sealed partial class StartupViewModel : ViewModelBase, IDisposable
{
    private readonly StartupEngine _engine;
    private readonly IDialogService? _dialogService;
    private CancellationTokenSource? _cts;

    public ObservableCollection<StartupItemInfo> Items { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public StartupViewModel(StartupEngine engine, IDialogService? dialogService = null)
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
            StatusMessage = "Scanning Windows startup entries...";
        });

        try
        {
            var result = await _engine.GetStartupItemsAsync(ct).ConfigureAwait(false);
            RunOnUI(() =>
            {
                Items.Clear();
                if (result.IsSuccess && result.Data != null)
                {
                    foreach (var item in result.Data) Items.Add(item);
                    StatusMessage = $"Loaded {Items.Count} startup entries.";
                }
                else
                {
                    StatusMessage = result.Message ?? "Failed to load startup entries.";
                }
            });
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("StartupViewModel.LoadAsync", ex);
        }
        finally
        {
            RunOnUI(() => IsBusy = false);
        }
    }

    public async Task ToggleAsync(StartupItemInfo item, bool enable)
    {
        if (IsBusy) return;

        if (!enable && _dialogService != null)
        {
            bool confirmed = await _dialogService.ShowConfirmModalAsync(new ConfirmModalOptions(
                Title: "Modal_StartupDisable_Title".T(),
                Message: string.Format("Modal_StartupDisable_Message".T(), item.Name),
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
            res = await _engine.SetStartupEnabledAsync(item, enable, ct).ConfigureAwait(false);
            RunOnUI(() => StatusMessage = res.IsSuccess ? $"Updated '{item.Name}'." : (res.Message ?? "Failed."));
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
            _dialogService?.ShowToast("Modal_ToggleSaved_Title".T(), item.Name, ToastSeverity.Success);
        }

        // Always re-sync UI state with actual OS registry state (reverts toggle on failure)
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
