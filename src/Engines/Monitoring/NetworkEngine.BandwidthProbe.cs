using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;

namespace WinCarePro.Engines;

public partial class NetworkEngine
{
    private const string SpeedTestUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private static readonly string[] PingEndpoints =
    {
        "https://1.1.1.1/cdn-cgi/trace",
        "https://www.google.com/generate_204",
        "https://speed.cloudflare.com/__down?bytes=0"
    };

    private static readonly string[] DownloadEndpoints =
    {
        "https://speed.cloudflare.com/__down?bytes=15000000",
        "https://proof.ovh.net/files/10Mb.dat",
        "https://ash-speed.hetzner.com/10MB.bin"
    };

    private static readonly string[] UploadEndpoints =
    {
        "https://speed.cloudflare.com/__up",
        "https://httpbin.org/post",
        "https://postman-echo.com/post"
    };

    private static readonly HttpClient _speedTestHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public static double CalculateMbps(long bytesTransferred, double elapsedSeconds)
    {
        if (bytesTransferred <= 0 || elapsedSeconds <= 0.001) return 0.0;
        return Math.Round((bytesTransferred * 8.0) / (elapsedSeconds * 1_000_000.0), 2);
    }

    public static HttpRequestMessage CreateSpeedTestRequest(HttpMethod method, string url)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.TryAddWithoutValidation("User-Agent", SpeedTestUserAgent);
        req.Headers.TryAddWithoutValidation("Accept", "*/*");
        if (url.Contains("speed.cloudflare.com", StringComparison.OrdinalIgnoreCase))
        {
            req.Headers.TryAddWithoutValidation("Origin", "https://speed.cloudflare.com");
            req.Headers.TryAddWithoutValidation("Referer", "https://speed.cloudflare.com/");
        }
        return req;
    }

    public async Task<OperationResult<NetworkSpeedTestResult>> RunSpeedTestAsync(
        IProgress<NetworkSpeedTestProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var totalSw = Stopwatch.StartNew();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Log("Speed Test started...");

            // Phase 1: Ping & Jitter (0% -> 20%)
            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Ping,
                ProgressPercent = 5
            });

            var (pingMs, jitterMs) = await MeasurePingWithFallbackAsync(cancellationToken).ConfigureAwait(false);
            Log($"Speed Test Ping: {pingMs:F1} ms | Jitter: {jitterMs:F1} ms");

            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Ping,
                ProgressPercent = 20,
                CurrentPingMs = pingMs,
                CurrentJitterMs = jitterMs
            });

            // Phase 2: Download Mbps (20% -> 65%)
            var (downloadMbps, activeServer) = await MeasureDownloadWithFallbackAsync(pingMs, jitterMs, progress, cancellationToken).ConfigureAwait(false);
            Log($"Speed Test Download ({activeServer}): {downloadMbps:F2} Mbps");

            // Phase 3: Upload Mbps (65% -> 100%)
            double uploadMbps = await MeasureUploadWithFallbackAsync(pingMs, jitterMs, downloadMbps, progress, cancellationToken).ConfigureAwait(false);
            Log($"Speed Test Upload: {uploadMbps:F2} Mbps");

            var result = new NetworkSpeedTestResult
            {
                PingMs = pingMs,
                JitterMs = jitterMs,
                DownloadMbps = downloadMbps,
                UploadMbps = uploadMbps,
                ServerName = activeServer,
                Timestamp = DateTime.Now
            };

            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Completed,
                ProgressPercent = 100,
                CurrentPingMs = pingMs,
                CurrentJitterMs = jitterMs,
                CurrentDownloadMbps = downloadMbps,
                CurrentUploadMbps = uploadMbps
            });

            Log($"Speed Test complete in {totalSw.Elapsed.TotalSeconds:F1}s: {downloadMbps:F2} Mbps Down / {uploadMbps:F2} Mbps Up ({pingMs:F1} ms).");
            return OperationResult<NetworkSpeedTestResult>.Ok(result, "Speed test completed.", totalSw.Elapsed);
        }
        catch (OperationCanceledException)
        {
            Log("Speed Test cancelled by user.");
            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Cancelled,
                ProgressPercent = 0
            });
            return new OperationResult<NetworkSpeedTestResult>
            {
                Status = OperationStatus.Cancelled,
                Message = "Speed test cancelled.",
                ErrorCode = "SPEEDTEST_CANCELLED",
                Duration = totalSw.Elapsed
            };
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NetworkEngine.RunSpeedTestAsync", ex);
            Log($"Speed Test failed: {ex.Message}");
            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Error,
                ProgressPercent = 0
            });
            return OperationResult<NetworkSpeedTestResult>.Fail($"Speed test failed: {ex.Message}", ex, "SPEEDTEST_ERROR", duration: totalSw.Elapsed);
        }
    }

    private static (double Avg, double Jitter) ComputeLatencyAndJitter(IReadOnlyList<double> samples)
    {
        if (samples.Count == 0) return (0.0, 0.0);
        double avg = Math.Round(samples.Average(), 1);
        double jitter = 0.0;
        if (samples.Count > 1)
        {
            double diffSum = 0;
            for (int i = 1; i < samples.Count; i++)
            {
                diffSum += Math.Abs(samples[i] - samples[i - 1]);
            }
            jitter = Math.Round(diffSum / (samples.Count - 1), 1);
        }
        return (avg, jitter);
    }

    private async Task<(double PingMs, double JitterMs)> MeasurePingWithFallbackAsync(CancellationToken ct)
    {
        foreach (var url in PingEndpoints)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var samples = new List<double>(4);
                for (int i = 0; i < 4; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var sw = Stopwatch.StartNew();
                    using var req = CreateSpeedTestRequest(HttpMethod.Get, url);
                    using var resp = await _speedTestHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                    resp.EnsureSuccessStatusCode();
                    sw.Stop();
                    samples.Add(sw.Elapsed.TotalMilliseconds);
                }
                return ComputeLatencyAndJitter(samples);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log($"Ping probe fallback from {new Uri(url).Host}: {ex.Message}");
            }
        }

        // Fallback to ICMP Ping
        var icmpSamples = new List<double>(4);
        using var ping = new Ping();
        for (int i = 0; i < 4; i++)
        {
            ct.ThrowIfCancellationRequested();
            var reply = await ping.SendPingAsync("1.1.1.1", 1500).ConfigureAwait(false);
            if (reply.Status == IPStatus.Success)
            {
                icmpSamples.Add(reply.RoundtripTime);
            }
        }
        if (icmpSamples.Count > 0) return ComputeLatencyAndJitter(icmpSamples);

        throw new HttpRequestException("All ping probes failed.");
    }

    private async Task<(double DownloadMbps, string ServerName)> MeasureDownloadWithFallbackAsync(
        double pingMs,
        double jitterMs,
        IProgress<NetworkSpeedTestProgress>? progress,
        CancellationToken ct)
    {
        Exception? lastEx = null;
        foreach (var url in DownloadEndpoints)
        {
            ct.ThrowIfCancellationRequested();
            string host = new Uri(url).Host;
            using var dlCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            dlCts.CancelAfter(TimeSpan.FromSeconds(8));

            var sw = Stopwatch.StartNew();
            long totalBytes = 0;

            try
            {
                using var req = CreateSpeedTestRequest(HttpMethod.Get, url);
                using var resp = await _speedTestHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, dlCts.Token).ConfigureAwait(false);
                resp.EnsureSuccessStatusCode();
                await using var stream = await resp.Content.ReadAsStreamAsync(dlCts.Token).ConfigureAwait(false);

                var buffer = new byte[65536];
                var lastReportMs = 0.0;
                while (true)
                {
                    int read = await stream.ReadAsync(buffer, dlCts.Token).ConfigureAwait(false);
                    if (read <= 0) break;
                    totalBytes += read;

                    double elapsedMs = sw.Elapsed.TotalMilliseconds;
                    if (elapsedMs - lastReportMs >= 120)
                    {
                        lastReportMs = elapsedMs;
                        double liveMbps = CalculateMbps(totalBytes, sw.Elapsed.TotalSeconds);
                        double pct = 20.0 + Math.Min(45.0, (totalBytes / 10_000_000.0) * 45.0);
                        progress?.Report(new NetworkSpeedTestProgress
                        {
                            Phase = NetworkSpeedTestPhase.Download,
                            ProgressPercent = pct,
                            CurrentPingMs = pingMs,
                            CurrentJitterMs = jitterMs,
                            CurrentDownloadMbps = liveMbps
                        });
                    }
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && totalBytes > 0)
            {
                // 8-second cap reached gracefully after receiving data
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastEx = ex;
                Log($"Download endpoint {host} skipped: {ex.Message}");
                continue;
            }

            if (totalBytes > 0)
            {
                sw.Stop();
                double finalMbps = CalculateMbps(totalBytes, sw.Elapsed.TotalSeconds);
                progress?.Report(new NetworkSpeedTestProgress
                {
                    Phase = NetworkSpeedTestPhase.Download,
                    ProgressPercent = 65,
                    CurrentPingMs = pingMs,
                    CurrentJitterMs = jitterMs,
                    CurrentDownloadMbps = finalMbps
                });
                return (finalMbps, host);
            }
        }

        throw lastEx ?? new HttpRequestException("All download speed test endpoints failed.");
    }

    private async Task<double> MeasureUploadWithFallbackAsync(
        double pingMs,
        double jitterMs,
        double downloadMbps,
        IProgress<NetworkSpeedTestProgress>? progress,
        CancellationToken ct)
    {
        const int payloadBytes = 2_000_000;
        var payload = new byte[payloadBytes];
        Random.Shared.NextBytes(payload);

        foreach (var url in UploadEndpoints)
        {
            ct.ThrowIfCancellationRequested();
            string host = new Uri(url).Host;
            using var ulCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            ulCts.CancelAfter(TimeSpan.FromSeconds(8));

            var sw = Stopwatch.StartNew();
            long sentBytes = 0;

            try
            {
                using var req = CreateSpeedTestRequest(HttpMethod.Post, url);
                req.Content = new ProgressByteArrayContent(payload, bytesSent =>
                {
                    sentBytes = bytesSent;
                    double liveMbps = CalculateMbps(bytesSent, sw.Elapsed.TotalSeconds);
                    double pct = 65.0 + Math.Min(35.0, (bytesSent / (double)payloadBytes) * 35.0);
                    progress?.Report(new NetworkSpeedTestProgress
                    {
                        Phase = NetworkSpeedTestPhase.Upload,
                        ProgressPercent = pct,
                        CurrentPingMs = pingMs,
                        CurrentJitterMs = jitterMs,
                        CurrentDownloadMbps = downloadMbps,
                        CurrentUploadMbps = liveMbps
                    });
                });

                using var resp = await _speedTestHttpClient.SendAsync(req, ulCts.Token).ConfigureAwait(false);
                resp.EnsureSuccessStatusCode();
                sentBytes = payloadBytes;
                sw.Stop();
                return CalculateMbps(sentBytes, sw.Elapsed.TotalSeconds);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && sentBytes > 0)
            {
                sw.Stop();
                return CalculateMbps(sentBytes, sw.Elapsed.TotalSeconds);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log($"Upload endpoint {host} skipped: {ex.Message}");
            }
        }

        Log("Upload test unavailable on current network; preserving Ping & Download results.");
        return 0.0;
    }

    private sealed class ProgressByteArrayContent : HttpContent
    {
        private readonly byte[] _data;
        private readonly Action<long> _onProgress;

        public ProgressByteArrayContent(byte[] data, Action<long> onProgress)
        {
            _data = data;
            _onProgress = onProgress;
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            const int chunkSize = 65536;
            long totalSent = 0;
            var sw = Stopwatch.StartNew();
            double lastReportMs = 0;

            for (int offset = 0; offset < _data.Length; offset += chunkSize)
            {
                int count = Math.Min(chunkSize, _data.Length - offset);
                await stream.WriteAsync(_data.AsMemory(offset, count)).ConfigureAwait(false);
                totalSent += count;

                if (sw.Elapsed.TotalMilliseconds - lastReportMs >= 120 || totalSent == _data.Length)
                {
                    lastReportMs = sw.Elapsed.TotalMilliseconds;
                    _onProgress(totalSent);
                }
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _data.Length;
            return true;
        }
    }
}
