using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.ViewModels;

public sealed partial class DiskAnalyzerViewModel : ViewModelBase, IDisposable
{
    private readonly DiskAnalyzerEngine _engine;
    private CancellationTokenSource? _cts;

    public ObservableCollection<DiskFolderEntry> TopFolders { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _selectedDrive = "C:\\";
    [ObservableProperty] private string _summaryText = string.Empty;
    [ObservableProperty] private double _usedPercent;

    public DiskAnalyzerViewModel(DiskAnalyzerEngine engine)
    {
        _engine = engine;
    }

    [RelayCommand]
    public async Task AnalyzeAsync()
    {
        if (IsBusy) return;
        Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        RunOnUI(() =>
        {
            IsBusy = true;
            StatusMessage = "Analyzing drive space...";
        });

        try
        {
            var result = await _engine.AnalyzeDriveAsync(SelectedDrive, ct).ConfigureAwait(false);
            RunOnUI(() =>
            {
                TopFolders.Clear();
                if (result.IsSuccess && result.Data != null)
                {
                    var data = result.Data;
                    double usedGb = data.UsedBytes / (1024.0 * 1024 * 1024);
                    double totalGb = data.TotalBytes / (1024.0 * 1024 * 1024);
                    UsedPercent = data.TotalBytes > 0 ? Math.Round((double)data.UsedBytes / data.TotalBytes * 100.0, 1) : 0;
                    SummaryText = $"{data.DriveRoot} — {usedGb:F1} GB / {totalGb:F1} GB ({UsedPercent:F1}%)";
                    foreach (var folder in data.TopFolders)
                    {
                        TopFolders.Add(folder);
                    }
                    StatusMessage = $"Scanned {TopFolders.Count} top folders.";
                }
                else
                {
                    StatusMessage = result.Message ?? "Disk analysis failed.";
                }
            });
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DiskAnalyzerViewModel.AnalyzeAsync", ex);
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
