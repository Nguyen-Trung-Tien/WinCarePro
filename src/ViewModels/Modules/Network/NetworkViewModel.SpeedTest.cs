using System;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;
using WinCarePro.Services;

namespace WinCarePro.ViewModels;

public partial class NetworkViewModel
{
    private CancellationTokenSource? _speedTestCts;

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

    private string _speedTestPhaseText = "Ready";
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

    private string _speedTestLastRunText = "Not tested yet";
    public string SpeedTestLastRunText
    {
        get => _speedTestLastRunText;
        set => SetProperty(ref _speedTestLastRunText, value);
    }

    public async Task StartSpeedTestAsync()
    {
        if (IsSpeedTesting) return;

        CancelSpeedTest();
        _speedTestCts = new CancellationTokenSource();
        var ct = _speedTestCts.Token;

        IsSpeedTesting = true;
        SpeedTestProgressPercent = 2;
        SpeedTestPhaseText = "Measuring Ping & Jitter...".T();

        var progress = new Progress<NetworkSpeedTestProgress>(p =>
        {
            RunOnUI(() =>
            {
                SpeedTestProgressPercent = p.ProgressPercent;
                if (p.CurrentPingMs > 0) SpeedTestPingMs = p.CurrentPingMs;
                if (p.CurrentJitterMs > 0) SpeedTestJitterMs = p.CurrentJitterMs;
                if (p.CurrentDownloadMbps > 0) SpeedTestDownloadMbps = p.CurrentDownloadMbps;
                if (p.CurrentUploadMbps > 0) SpeedTestUploadMbps = p.CurrentUploadMbps;

                SpeedTestPhaseText = p.Phase switch
                {
                    NetworkSpeedTestPhase.Ping => "Measuring Ping & Jitter...".T(),
                    NetworkSpeedTestPhase.Download => "Testing Download Speed...".T(),
                    NetworkSpeedTestPhase.Upload => "Testing Upload Speed...".T(),
                    NetworkSpeedTestPhase.Completed => "SpeedTest_Completed".T(),
                    NetworkSpeedTestPhase.Cancelled => "SpeedTest_Cancelled".T(),
                    NetworkSpeedTestPhase.Error => "SpeedTest_Failed".T(),
                    _ => "SpeedTest_Ready".T()
                };
            });
        });

        try
        {
            var result = await _engine.RunSpeedTestAsync(progress, ct).ConfigureAwait(false);

            RunOnUI(() =>
            {
                if (result.Status == OperationStatus.Success && result.Data != null)
                {
                    SpeedTestPingMs = result.Data.PingMs;
                    SpeedTestJitterMs = result.Data.JitterMs;
                    SpeedTestDownloadMbps = result.Data.DownloadMbps;
                    SpeedTestUploadMbps = result.Data.UploadMbps;
                    SpeedTestProgressPercent = 100;
                    SpeedTestPhaseText = "SpeedTest_Completed".T();
                    SpeedTestLastRunText = $"{result.Data.ServerName} • {result.Data.Timestamp:HH:mm:ss}";

                    // Sync with main telemetry cards & charts
                    LatencyMs = result.Data.PingMs;
                    JitterMs = result.Data.JitterMs;
                    DownloadSpeedMbps = result.Data.DownloadMbps;
                    UploadSpeedMbps = result.Data.UploadMbps;
                    AddHistoryPoint(DownloadSpeedHistory, result.Data.DownloadMbps);
                    AddHistoryPoint(UploadSpeedHistory, result.Data.UploadMbps);
                }
                else if (result.Status == OperationStatus.Cancelled)
                {
                    SpeedTestPhaseText = "SpeedTest_Cancelled".T();
                    SpeedTestProgressPercent = 0;
                }
                else
                {
                    SpeedTestPhaseText = result.Message ?? "SpeedTest_Failed".T();
                    SpeedTestProgressPercent = 0;
                }
            });
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkViewModel.StartSpeedTestAsync", ex);
            RunOnUI(() =>
            {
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
