using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.ViewModels;

public sealed partial class ServicesViewModel : ViewModelBase, IDisposable
{
    private readonly ServicesEngine _engine;
    private CancellationTokenSource? _cts;

    public ObservableCollection<ServiceEntryInfo> Services { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public ServicesViewModel(ServicesEngine engine)
    {
        _engine = engine;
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
        var ct = _cts?.Token ?? CancellationToken.None;
        RunOnUI(() => IsBusy = true);
        try
        {
            var res = await _engine.SetServiceRunningAsync(serviceName, start, ct).ConfigureAwait(false);
            RunOnUI(() => StatusMessage = res.IsSuccess ? $"Service '{serviceName}' updated." : (res.Message ?? "Operation blocked."));
        }
        finally
        {
            RunOnUI(() => IsBusy = false);
        }
        await LoadAsync();
    }

    public void Cancel()
    {
        try { _cts?.Cancel(); } catch { /* ignore */ }
        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose() => Cancel();
}
