using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.ViewModels;

public sealed partial class StartupViewModel : ViewModelBase, IDisposable
{
    private readonly StartupEngine _engine;
    private CancellationTokenSource? _cts;

    public ObservableCollection<StartupItemInfo> Items { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public StartupViewModel(StartupEngine engine)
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
        var ct = _cts?.Token ?? CancellationToken.None;
        RunOnUI(() => IsBusy = true);
        try
        {
            var res = await _engine.SetStartupEnabledAsync(item, enable, ct).ConfigureAwait(false);
            RunOnUI(() => StatusMessage = res.IsSuccess ? $"Updated '{item.Name}'." : (res.Message ?? "Failed."));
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
