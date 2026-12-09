using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.ViewModels;

public sealed partial class SmartHealthViewModel : ViewModelBase, IDisposable
{
    private readonly SmartHealthEngine _engine;
    private CancellationTokenSource? _cts;

    public ObservableCollection<SmartDriveInfo> Drives { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public SmartHealthViewModel(SmartHealthEngine engine)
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
            StatusMessage = "Inspecting S.M.A.R.T drive telemetry...";
        });

        try
        {
            var result = await _engine.InspectDrivesAsync(ct).ConfigureAwait(false);
            RunOnUI(() =>
            {
                Drives.Clear();
                if (result.IsSuccess && result.Data != null)
                {
                    foreach (var d in result.Data) Drives.Add(d);
                    StatusMessage = $"Detected {Drives.Count} physical drive(s).";
                }
                else
                {
                    StatusMessage = result.Message ?? "S.M.A.R.T inspection failed.";
                }
            });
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
