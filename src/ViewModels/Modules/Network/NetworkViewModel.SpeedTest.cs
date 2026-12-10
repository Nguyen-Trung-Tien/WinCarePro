using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.Core.Contracts;
using WinCarePro.Core.Models;
using WinCarePro.Engines;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;

namespace WinCarePro.ViewModels;

public partial class NetworkViewModel
{
    private CancellationTokenSource? _speedTestCts;
    private ISpeedTestEngine? _speedTestEngine;

    private ISpeedTestEngine SpeedTestEngineInstance =>
        _speedTestEngine ??= App.Services?.GetService<ISpeedTestEngine>() ?? new SpeedTestEngine();

    public ObservableCollection<NetworkSpeedTestResult> SpeedTestHistory { get; } = new();
    public ObservableCollection<double> SpeedTestLiveSamples { get; } = new();

    private bool _isSpeedTesting;
    public bool IsSpeedTesting
    {
        get => _isSpeedTesting;
        set
        {
            if (SetProperty(ref _isSpeedTesting, value))
            {
                OnPropertyChanged(nameof(IsNotSpeedTesting));
            }
        }
    }

    public bool IsNotSpeedTesting => !IsSpeedTesting;

    private bool _isSpeedTestError;
    public bool IsSpeedTestError
    {
        get => _isSpeedTestError;
        set => SetProperty(ref _isSpeedTestError, value);
    }

    private string _speedTestErrorMessage = string.Empty;
    public string SpeedTestErrorMessage
    {
        get => _speedTestErrorMessage;
        set => SetProperty(ref _speedTestErrorMessage, value);
    }

    public bool HasSpeedTestHistory => SpeedTestHistory.Count > 0;
    public bool IsSpeedTestHistoryEmpty => SpeedTestHistory.Count == 0;

    private string _speedTestPhaseText = "SpeedTest_Ready".T();
    public string SpeedTestPhaseText
    {
        get => _speedTestPhaseText;
        set => SetProperty(ref _speedTestPhaseText, value);
    }

    private double _speedTestProgressPercent;
    public double SpeedTestProgressPercent
    {
        get => _speedTestProgressPercent;
        set => SetProperty(ref _speedTestProgressPercent, value);
    }

    private double _speedTestInstantMbps;
    public double SpeedTestInstantMbps
    {
        get => _speedTestInstantMbps;
        set => SetProperty(ref _speedTestInstantMbps, value);
    }

    private double _speedTestPingMs;
    public double SpeedTestPingMs
    {
        get => _speedTestPingMs;
        set => SetProperty(ref _speedTestPingMs, value);
    }

    private double _speedTestJitterMs;
    public double SpeedTestJitterMs
    {
        get => _speedTestJitterMs;
        set => SetProperty(ref _speedTestJitterMs, value);
    }

    private double _speedTestDownloadMbps;
    public double SpeedTestDownloadMbps
    {
        get => _speedTestDownloadMbps;
        set => SetProperty(ref _speedTestDownloadMbps, value);
    }

    private double _speedTestUploadMbps;
    public double SpeedTestUploadMbps
    {
        get => _speedTestUploadMbps;
        set => SetProperty(ref _speedTestUploadMbps, value);
    }

    private string _speedTestServerName = "Auto-Select";
    public string SpeedTestServerName
    {
        get => _speedTestServerName;
        set => SetProperty(ref _speedTestServerName, value);
    }

    private string _speedTestIspName = "Detecting...";
    public string SpeedTestIspName
    {
        get => _speedTestIspName;
        set => SetProperty(ref _speedTestIspName, value);
    }

    private string _speedTestLastRunText = "SpeedTest_NotTested".T();
    public string SpeedTestLastRunText
    {
        get => _speedTestLastRunText;
        set => SetProperty(ref _speedTestLastRunText, value);
    }

    public async Task LoadSpeedTestHistoryAsync(CancellationToken ct = default)
    {
        try
        {
            var res = await SpeedTestEngineInstance.GetHistoryAsync(15, ct).ConfigureAwait(false);
            if (res.Status == OperationStatus.Success && res.Data != null)
            {
                RunOnUI(() =>
                {
                    SpeedTestHistory.Clear();
                    foreach (var item in res.Data)
                    {
                        SpeedTestHistory.Add(item);
                    }
                    OnPropertyChanged(nameof(HasSpeedTestHistory));
                    OnPropertyChanged(nameof(IsSpeedTestHistoryEmpty));
                });
            }
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkViewModel.LoadSpeedTestHistoryAsync", ex);
        }
    }

    public async Task StartSpeedTestAsync()
    {
        if (IsSpeedTesting) return;

        CancelSpeedTest();
        _speedTestCts = new CancellationTokenSource();
        var ct = _speedTestCts.Token;

        RunOnUI(() =>
        {
            IsSpeedTesting = true;
            IsSpeedTestError = false;
            SpeedTestErrorMessage = string.Empty;
            SpeedTestProgressPercent = 2;
            SpeedTestInstantMbps = 0;
            SpeedTestLiveSamples.Clear();
            SpeedTestPhaseText = "SpeedTest_MeasuringPing".T();
        });

        var progress = new Progress<NetworkSpeedTestProgress>(p =>
        {
            RunOnUI(() =>
            {
                SpeedTestProgressPercent = p.ProgressPercent;
                if (p.CurrentPingMs > 0) SpeedTestPingMs = p.CurrentPingMs;
                if (p.CurrentJitterMs > 0) SpeedTestJitterMs = p.CurrentJitterMs;
                if (p.CurrentDownloadMbps > 0) SpeedTestDownloadMbps = p.CurrentDownloadMbps;
                if (p.CurrentUploadMbps > 0) SpeedTestUploadMbps = p.CurrentUploadMbps;
                if (p.InstantaneousMbps >= 0)
                {
                    SpeedTestInstantMbps = p.InstantaneousMbps;
                    if (p.Phase is NetworkSpeedTestPhase.Download or NetworkSpeedTestPhase.Upload && p.InstantaneousMbps > 0)
                    {
                        SpeedTestLiveSamples.Add(p.InstantaneousMbps);
                        if (SpeedTestLiveSamples.Count > 40)
                        {
                            SpeedTestLiveSamples.RemoveAt(0);
                        }
                    }
                }
                if (!string.IsNullOrWhiteSpace(p.ServerName)) SpeedTestServerName = p.ServerName;
                if (!string.IsNullOrWhiteSpace(p.IspName)) SpeedTestIspName = p.IspName;

                SpeedTestPhaseText = p.Phase switch
                {
                    NetworkSpeedTestPhase.Ping => "SpeedTest_MeasuringPing".T(),
                    NetworkSpeedTestPhase.Download => "SpeedTest_TestingDownload".T(),
                    NetworkSpeedTestPhase.Upload => "SpeedTest_TestingUpload".T(),
                    NetworkSpeedTestPhase.Completed => "SpeedTest_Completed".T(),
                    NetworkSpeedTestPhase.Cancelled => "SpeedTest_Cancelled".T(),
                    NetworkSpeedTestPhase.Error => "SpeedTest_Failed".T(),
                    _ => "SpeedTest_Ready".T()
                };
            });
        });

        try
        {
            var result = await SpeedTestEngineInstance.RunSpeedTestAsync(progress, ct).ConfigureAwait(false);

            if (result.Status == OperationStatus.Success && result.Data != null)
            {
                RunOnUI(() =>
                {
                    SpeedTestPingMs = result.Data.PingMs;
                    SpeedTestJitterMs = result.Data.JitterMs;
                    SpeedTestDownloadMbps = result.Data.DownloadMbps;
                    SpeedTestUploadMbps = result.Data.UploadMbps;
                    SpeedTestInstantMbps = result.Data.DownloadMbps;
                    SpeedTestServerName = result.Data.ServerName;
                    SpeedTestIspName = result.Data.IspName;
                    SpeedTestProgressPercent = 100;
                    SpeedTestPhaseText = "SpeedTest_Completed".T();
                    SpeedTestLastRunText = $"{result.Data.ServerName} • {result.Data.Timestamp:HH:mm:ss}";

                    SpeedTestHistory.Insert(0, result.Data);
                    while (SpeedTestHistory.Count > 15) SpeedTestHistory.RemoveAt(SpeedTestHistory.Count - 1);
                    OnPropertyChanged(nameof(HasSpeedTestHistory));
                    OnPropertyChanged(nameof(IsSpeedTestHistoryEmpty));

                    // Sync with main telemetry cards & charts
                    LatencyMs = result.Data.PingMs;
                    JitterMs = result.Data.JitterMs;
                    DownloadSpeedMbps = result.Data.DownloadMbps;
                    UploadSpeedMbps = result.Data.UploadMbps;
                    AddHistoryPoint(DownloadSpeedHistory, result.Data.DownloadMbps);
                    AddHistoryPoint(UploadSpeedHistory, result.Data.UploadMbps);
                });

                var dialogService = App.Services?.GetService<IDialogService>();
                if (dialogService != null)
                {
                    await dialogService.ShowSuccessModalAsync(new SuccessModalOptions(
                        Title: "SpeedTest_Completed".T(),
                        Message: $"Download: {result.Data.DownloadMbps:F2} Mbps • Upload: {result.Data.UploadMbps:F2} Mbps • Ping: {result.Data.PingMs:F1} ms ({result.Data.ServerName})"));
                }
            }
            else if (result.Status == OperationStatus.Cancelled)
            {
                RunOnUI(() =>
                {
                    SpeedTestPhaseText = "SpeedTest_Cancelled".T();
                    SpeedTestProgressPercent = 0;
                    SpeedTestInstantMbps = 0;
                });
            }
            else
            {
                RunOnUI(() =>
                {
                    IsSpeedTestError = true;
                    SpeedTestErrorMessage = string.IsNullOrWhiteSpace(result.Message)
                        ? "SpeedTest_Failed".T()
                        : result.Message;
                    SpeedTestPhaseText = SpeedTestErrorMessage;
                    SpeedTestProgressPercent = 0;
                    SpeedTestInstantMbps = 0;
                });

                var dialogService = App.Services?.GetService<IDialogService>();
                if (dialogService != null)
                {
                    var alertRes = await dialogService.ShowAlertModalAsync(new AlertModalOptions(
                        Title: "SpeedTest_Failed".T(),
                        Message: result.Message ?? "SpeedTest_Failed".T(),
                        ErrorCode: result.ErrorCode ?? "NET_SPEEDTEST_FAILED",
                        RetryButtonText: "Retry".T()));

                    if (alertRes == AlertModalResult.Retry)
                    {
                        _ = StartSpeedTestAsync();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkViewModel.StartSpeedTestAsync", ex);
            RunOnUI(() =>
            {
                IsSpeedTestError = true;
                SpeedTestErrorMessage = string.IsNullOrWhiteSpace(ex.Message)
                    ? "SpeedTest_Failed".T()
                    : ex.Message;
                SpeedTestPhaseText = "SpeedTest_Failed".T();
                SpeedTestProgressPercent = 0;
            });
        }
        finally
        {
            RunOnUI(() => IsSpeedTesting = false);
        }
    }

    public void CancelSpeedTest()
    {
        try
        {
            _speedTestCts?.Cancel();
            _speedTestCts?.Dispose();
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkViewModel.CancelSpeedTest", ex);
        }
        finally
        {
            _speedTestCts = null;
        }
    }
}
