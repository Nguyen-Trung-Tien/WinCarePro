using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.Core.Helpers;
using WinCarePro.Core.Models;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;

namespace WinCarePro.ViewModels;

public sealed partial class DiskAnalyzerViewModel : ViewModelBase, IDisposable
{
    private readonly DiskAnalyzerEngine _engine;
    private readonly IDialogService? _dialogService;
    private CancellationTokenSource? _cts;

    public ObservableCollection<DiskFolderEntry> TopFolders { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _selectedDrive = "C:\\";
    [ObservableProperty] private string _summaryText = string.Empty;
    [ObservableProperty] private double _usedPercent;

    public DiskAnalyzerViewModel(DiskAnalyzerEngine engine, IDialogService? dialogService = null)
    {
        _engine = engine;
        _dialogService = dialogService ?? App.Services?.GetService<IDialogService>();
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

        OperationResult<DiskAnalysisResult>? result = null;
        try
        {
            if (_dialogService != null)
            {
                await _dialogService.ShowProgressModalAsync(
                    new ProgressModalOptions(
                        "Modal_DiskScan_Title".T(),
                        string.Format("Modal_DiskScan_Status".T(), SelectedDrive),
                        IsIndeterminate: true,
                        AllowCancel: true,
                        BlockLightDismiss: true),
                    async (progress, modalCt) =>
                    {
                        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, modalCt);
                        result = await _engine.AnalyzeDriveAsync(SelectedDrive, linked.Token).ConfigureAwait(false);
                    }).ConfigureAwait(false);
            }
            else
            {
                result = await _engine.AnalyzeDriveAsync(SelectedDrive, ct).ConfigureAwait(false);
            }

            RunOnUI(() =>
            {
                TopFolders.Clear();
                if (result is { IsSuccess: true, Data: not null })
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
                    StatusMessage = result?.Message ?? "Disk analysis failed.";
                }
            });

            if (result is { IsSuccess: false } && result.ErrorCode != ErrorCodes.OpCancelled && _dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                    Title: "Modal_OperationFailed_Title".T(),
                    Message: result.Message ?? "Disk analysis failed.",
                    ErrorCode: result.ErrorCode,
                    CorrelationId: CrashLogger.CurrentCorrelationId)).ConfigureAwait(false);
            }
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

    [RelayCommand]
    public async Task DeleteFolderAsync(DiskFolderEntry? entry)
    {
        if (entry == null || IsBusy) return;

        if (_dialogService != null)
        {
            bool confirmed = await _dialogService.ShowConfirmModalAsync(new ConfirmModalOptions(
                Title: "Modal_DiskDelete_Title".T(),
                Message: string.Format("Modal_DiskDelete_Message".T(), entry.FullPath),
                ConfirmText: "Delete".T(),
                CancelText: "Cancel".T(),
                IsDanger: true)).ConfigureAwait(false);
            if (!confirmed) return;
        }

        if (!SafePathGuard.IsSafeToDelete(entry.FullPath))
        {
            if (_dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                    Title: "Modal_OperationFailed_Title".T(),
                    Message: ErrorCodes.ToI18nKey(ErrorCodes.IoPathBlocked).T(),
                    ErrorCode: ErrorCodes.IoPathBlocked,
                    CorrelationId: CrashLogger.CurrentCorrelationId)).ConfigureAwait(false);
            }
            return;
        }

        try
        {
            if (Directory.Exists(entry.FullPath))
            {
                Directory.Delete(entry.FullPath, recursive: true);
            }
            else if (File.Exists(entry.FullPath))
            {
                File.Delete(entry.FullPath);
            }

            RunOnUI(() => TopFolders.Remove(entry));
            if (_dialogService != null)
            {
                await _dialogService.ShowSuccessModalAsync(new SuccessModalOptions(
                    Title: "Modal_DiskDelete_SuccessTitle".T(),
                    Message: entry.FullPath,
                    ReclaimedBytes: entry.SizeBytes)).ConfigureAwait(false);
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            CrashLogger.LogException("DiskAnalyzerViewModel.DeleteFolderAsync", ex);
            if (_dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                    Title: "Modal_OperationFailed_Title".T(),
                    Message: ex.Message,
                    ErrorCode: ErrorCodes.OsPermElevationRequired,
                    CorrelationId: CrashLogger.CurrentCorrelationId,
                    ShowRunAsAdminButton: true)).ConfigureAwait(false);
            }
        }
        catch (IOException ex)
        {
            CrashLogger.LogException("DiskAnalyzerViewModel.DeleteFolderAsync", ex);
            if (_dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                    Title: "Modal_OperationFailed_Title".T(),
                    Message: ex.Message,
                    ErrorCode: ErrorCodes.IoFileLocked,
                    CorrelationId: CrashLogger.CurrentCorrelationId)).ConfigureAwait(false);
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
