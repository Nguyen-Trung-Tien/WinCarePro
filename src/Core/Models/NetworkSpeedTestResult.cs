using System;
using System.Collections.Generic;

namespace WinCarePro.Models;

public enum NetworkSpeedTestPhase
{
    Idle,
    Ping,
    Download,
    Upload,
    Completed,
    Cancelled,
    Error
}

public sealed class NetworkSpeedTestProgress
{
    public NetworkSpeedTestPhase Phase { get; init; }
    public double ProgressPercent { get; init; }
    public double CurrentPingMs { get; init; }
    public double CurrentJitterMs { get; init; }
    public double CurrentDownloadMbps { get; init; }
    public double CurrentUploadMbps { get; init; }
    public double InstantaneousMbps { get; init; }
    public string? ServerName { get; init; }
    public string? IspName { get; init; }
}

public sealed class NetworkSpeedTestResult
{
    public long Id { get; init; }
    public double PingMs { get; init; }
    public double JitterMs { get; init; }
    public double DownloadMbps { get; init; }
    public double UploadMbps { get; init; }
    public string ServerName { get; init; } = "Cloudflare Edge";
    public string IspName { get; init; } = "Local ISP";
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public IReadOnlyList<double> DownloadSamples { get; init; } = Array.Empty<double>();
    public IReadOnlyList<double> UploadSamples { get; init; } = Array.Empty<double>();
}
