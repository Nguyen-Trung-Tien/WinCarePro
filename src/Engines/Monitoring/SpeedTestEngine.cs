using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Contracts;
using WinCarePro.Core.Models;
using WinCarePro.Database;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;

namespace WinCarePro.Engines;

/// <summary>
/// Pure .NET 10 Speed Test Engine with multi-endpoint fallback, bounded parallel
/// multi-stream download/upload, 100ms telemetry ticks, and SQLite history persistence.
/// </summary>
public sealed class SpeedTestEngine : ISpeedTestEngine
{
    private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) WinCarePro/7.0";
    private const int DownloadStreams = 3;
    private const int ReportIntervalMs = 100;

    private static readonly (string Name, string Url)[] PingEndpoints =
    {
        ("Cloudflare Edge", "https://1.1.1.1/cdn-cgi/trace"),
        ("Cloudflare Speed", "https://speed.cloudflare.com/__down?bytes=0"),
        ("Google Edge", "https://www.google.com/generate_204")
    };

    private static readonly (string Name, string Url)[] DownloadEndpoints =
    {
        ("Cloudflare Speed", "https://speed.cloudflare.com/__down?bytes=12000000"),
        ("OVH Proof", "https://proof.ovh.net/files/10Mb.dat"),
        ("Hetzner Ashburn", "https://ash-speed.hetzner.com/10MB.bin")
    };

    private static readonly (string Name, string Url)[] UploadEndpoints =
    {
        ("Cloudflare Speed", "https://speed.cloudflare.com/__up"),
        ("HttpBin", "https://httpbin.org/post"),
        ("Postman Echo", "https://postman-echo.com/post")
    };

    private readonly HttpMessageHandler? _customHandler;

    public SpeedTestEngine()
    {
    }

    public SpeedTestEngine(HttpMessageHandler customHandler)
    {
        _customHandler = customHandler;
    }

    private HttpClient CreateClient()
    {
        var client = _customHandler != null
            ? new HttpClient(_customHandler, disposeHandler: false)
            : new HttpClient(new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(6)
            });

        client.Timeout = TimeSpan.FromSeconds(15);
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");
        return client;
    }

    public static double CalculateMbps(long bytesTransferred, double elapsedSeconds)
    {
        if (bytesTransferred <= 0 || elapsedSeconds <= 0.001) return 0.0;
        return Math.Round((bytesTransferred * 8.0) / (elapsedSeconds * 1_000_000.0), 2);
    }

    public static double CalculateJitterMs(IReadOnlyList<double> pingSamples)
    {
        if (pingSamples.Count < 2) return 0.0;
        double sumDiff = 0;
        for (int i = 1; i < pingSamples.Count; i++)
        {
            sumDiff += Math.Abs(pingSamples[i] - pingSamples[i - 1]);
        }
        return Math.Round(sumDiff / (pingSamples.Count - 1), 2);
    }

    public async Task<OperationResult<NetworkSpeedTestResult>> RunSpeedTestAsync(
        IProgress<NetworkSpeedTestProgress>? progress = null,
        CancellationToken ct = default)
    {
        using var client = CreateClient();

        try
        {
            ct.ThrowIfCancellationRequested();

            // 1. Ping, Jitter & Server/ISP metadata
            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Ping,
                ProgressPercent = 5
            });

            var (pingMs, jitterMs, serverName, ispName) = await MeasurePingAndMetadataAsync(client, ct).ConfigureAwait(false);
            if (pingMs <= 0)
            {
                progress?.Report(new NetworkSpeedTestProgress
                {
                    Phase = NetworkSpeedTestPhase.Error,
                    ProgressPercent = 0
                });
                return OperationResult<NetworkSpeedTestResult>.Fail(
                    "All speed test endpoints are unreachable.",
                    errorCode: "NET_SPEEDTEST_OFFLINE");
            }

            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Ping,
                ProgressPercent = 20,
                CurrentPingMs = pingMs,
                CurrentJitterMs = jitterMs,
                ServerName = serverName,
                IspName = ispName
            });

            // 2. Multi-stream Download with 100ms ticks
            var downloadSamples = new List<double>();
            var (downloadMbps, dlServer) = await MeasureDownloadAsync(client, pingMs, jitterMs, serverName, ispName, downloadSamples, progress, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(dlServer)) serverName = dlServer;

            // 3. Upload with 100ms ticks
            var uploadSamples = new List<double>();
            double uploadMbps = await MeasureUploadAsync(client, pingMs, jitterMs, downloadMbps, serverName, ispName, uploadSamples, progress, ct).ConfigureAwait(false);

            var result = new NetworkSpeedTestResult
            {
                PingMs = pingMs,
                JitterMs = jitterMs,
                DownloadMbps = downloadMbps,
                UploadMbps = uploadMbps,
                ServerName = serverName,
                IspName = ispName,
                Timestamp = DateTime.Now,
                DownloadSamples = downloadSamples,
                UploadSamples = uploadSamples
            };

            DbManager.SaveSpeedTestHistory(result);

            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Completed,
                ProgressPercent = 100,
                CurrentPingMs = pingMs,
                CurrentJitterMs = jitterMs,
                CurrentDownloadMbps = downloadMbps,
                CurrentUploadMbps = uploadMbps,
                InstantaneousMbps = downloadMbps,
                ServerName = serverName,
                IspName = ispName
            });

            return OperationResult<NetworkSpeedTestResult>.Ok(result);
        }
        catch (OperationCanceledException)
        {
            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Cancelled,
                ProgressPercent = 0
            });
            return new OperationResult<NetworkSpeedTestResult>
            {
                Status = OperationStatus.Cancelled,
                Message = "Speed test cancelled by user.",
                ErrorCode = "SPEEDTEST_CANCELLED"
            };
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("SpeedTestEngine.RunSpeedTestAsync", ex);
            progress?.Report(new NetworkSpeedTestProgress
            {
                Phase = NetworkSpeedTestPhase.Error,
                ProgressPercent = 0
            });
            return OperationResult<NetworkSpeedTestResult>.Fail(ex.Message, ex, "NET_SPEEDTEST_FAILED");
        }
    }

    public Task<OperationResult<IReadOnlyList<NetworkSpeedTestResult>>> GetHistoryAsync(
        int limit = 20,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var items = DbManager.GetSpeedTestHistory(limit);
        return Task.FromResult(OperationResult<IReadOnlyList<NetworkSpeedTestResult>>.Ok(items));
    }

    private static async Task<(double PingMs, double JitterMs, string ServerName, string IspName)> MeasurePingAndMetadataAsync(
        HttpClient client,
        CancellationToken ct)
    {
        foreach (var (name, url) in PingEndpoints)
        {
            var samples = new List<double>();
            string detectedColo = name;
            string detectedIsp = "Auto-Detected";

            for (int i = 0; i < 4; i++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var sw = Stopwatch.StartNew();
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                    sw.Stop();

                    if (resp.IsSuccessStatusCode)
                    {
                        samples.Add(sw.Elapsed.TotalMilliseconds);
                        if (i == 0 && url.Contains("cdn-cgi/trace", StringComparison.OrdinalIgnoreCase))
                        {
                            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                            foreach (var line in body.Split('\n'))
                            {
                                if (line.StartsWith("colo=", StringComparison.OrdinalIgnoreCase))
                                    detectedColo = $"Cloudflare ({line[5..].Trim()})";
                                else if (line.StartsWith("loc=", StringComparison.OrdinalIgnoreCase))
                                    detectedIsp = $"Region: {line[4..].Trim()}";
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    // Try next sample or fallback endpoint
                }
            }

            if (samples.Count > 0)
            {
                // Drop warm-up sample if we have >= 3
                var trimmed = samples.Count >= 3 ? samples.Skip(1).ToList() : samples;
                double avgPing = Math.Max(0.1, Math.Round(trimmed.Average(), 1));
                double jitter = CalculateJitterMs(trimmed);
                return (avgPing, jitter, detectedColo, detectedIsp);
            }
        }

        return (0, 0, "Unavailable", "Offline");
    }

    private static async Task<(double Mbps, string ServerName)> MeasureDownloadAsync(
        HttpClient client,
        double pingMs,
        double jitterMs,
        string serverName,
        string ispName,
        List<double> samples,
        IProgress<NetworkSpeedTestProgress>? progress,
        CancellationToken ct)
    {
        foreach (var (epName, url) in DownloadEndpoints)
        {
            ct.ThrowIfCancellationRequested();
            long totalBytes = 0;
            var sw = Stopwatch.StartNew();

            using var dlCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            dlCts.CancelAfter(TimeSpan.FromSeconds(8));

            var reporterTask = Task.Run(async () =>
            {
                while (!dlCts.IsCancellationRequested)
                {
                    try
                    {
                        await Task.Delay(ReportIntervalMs, dlCts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    double elapsed = sw.Elapsed.TotalSeconds;
                    long bytesNow = Interlocked.Read(ref totalBytes);
                    double mbps = CalculateMbps(bytesNow, elapsed);
                    if (mbps > 0)
                    {
                        lock (samples) samples.Add(mbps);
                    }

                    double pct = Math.Min(60.0, 20.0 + (elapsed / 8.0) * 40.0);
                    progress?.Report(new NetworkSpeedTestProgress
                    {
                        Phase = NetworkSpeedTestPhase.Download,
                        ProgressPercent = pct,
                        CurrentPingMs = pingMs,
                        CurrentJitterMs = jitterMs,
                        CurrentDownloadMbps = mbps,
                        InstantaneousMbps = mbps,
                        ServerName = epName,
                        IspName = ispName
                    });
                }
            }, CancellationToken.None);

            var streamTasks = new List<Task>(DownloadStreams);
            for (int s = 0; s < DownloadStreams; s++)
            {
                streamTasks.Add(Task.Run(async () =>
                {
                    var buffer = new byte[65536];
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, dlCts.Token).ConfigureAwait(false);
                    resp.EnsureSuccessStatusCode();
                    await using var stream = await resp.Content.ReadAsStreamAsync(dlCts.Token).ConfigureAwait(false);
                    int read;
                    while ((read = await stream.ReadAsync(buffer, dlCts.Token).ConfigureAwait(false)) > 0)
                    {
                        Interlocked.Add(ref totalBytes, read);
                    }
                }, dlCts.Token));
            }

            try
            {
                await Task.WhenAll(streamTasks).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // 8s window elapsed normally
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                CrashLogger.LogMessage("SpeedTestEngine.DownloadFallback", $"Endpoint {epName} failed: {ex.Message}");
            }
            finally
            {
                dlCts.Cancel();
                await reporterTask.ConfigureAwait(false);
                sw.Stop();
            }

            ct.ThrowIfCancellationRequested();

            if (totalBytes > 0)
            {
                double finalMbps = CalculateMbps(totalBytes, Math.Max(0.005, sw.Elapsed.TotalSeconds));
                return (finalMbps, epName);
            }
        }

        return (0.0, serverName);
    }

    private static async Task<double> MeasureUploadAsync(
        HttpClient client,
        double pingMs,
        double jitterMs,
        double downloadMbps,
        string serverName,
        string ispName,
        List<double> samples,
        IProgress<NetworkSpeedTestProgress>? progress,
        CancellationToken ct)
    {
        var payload = new byte[2 * 1024 * 1024]; // 2 MB chunk
        Random.Shared.NextBytes(payload);

        foreach (var (epName, url) in UploadEndpoints)
        {
            ct.ThrowIfCancellationRequested();
            long totalSent = 0;
            var sw = Stopwatch.StartNew();
            using var ulCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            ulCts.CancelAfter(TimeSpan.FromSeconds(7));

            var reporterTask = Task.Run(async () =>
            {
                while (!ulCts.IsCancellationRequested)
                {
                    try
                    {
                        await Task.Delay(ReportIntervalMs, ulCts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    double elapsed = sw.Elapsed.TotalSeconds;
                    long sentNow = Interlocked.Read(ref totalSent);
                    double mbps = CalculateMbps(sentNow, elapsed);
                    if (mbps > 0)
                    {
                        lock (samples) samples.Add(mbps);
                    }

                    double pct = Math.Min(98.0, 60.0 + (elapsed / 7.0) * 38.0);
                    progress?.Report(new NetworkSpeedTestProgress
                    {
                        Phase = NetworkSpeedTestPhase.Upload,
                        ProgressPercent = pct,
                        CurrentPingMs = pingMs,
                        CurrentJitterMs = jitterMs,
                        CurrentDownloadMbps = downloadMbps,
                        CurrentUploadMbps = mbps,
                        InstantaneousMbps = mbps,
                        ServerName = serverName,
                        IspName = ispName
                    });
                }
            }, CancellationToken.None);

            try
            {
                for (int i = 0; i < 3 && !ulCts.IsCancellationRequested; i++)
                {
                    using var content = new ProgressByteArrayContent(payload, bytes => Interlocked.Add(ref totalSent, bytes));
                    using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
                    using var resp = await client.SendAsync(req, ulCts.Token).ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode) break;
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // 7s window elapsed normally
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                CrashLogger.LogMessage("SpeedTestEngine.UploadFallback", $"Endpoint {epName} failed: {ex.Message}");
            }
            finally
            {
                ulCts.Cancel();
                await reporterTask.ConfigureAwait(false);
                sw.Stop();
            }

            ct.ThrowIfCancellationRequested();

            if (totalSent > 0)
            {
                return CalculateMbps(totalSent, Math.Max(0.005, sw.Elapsed.TotalSeconds));
            }
        }

        return 0.0;
    }

    private sealed class ProgressByteArrayContent : HttpContent
    {
        private readonly byte[] _data;
        private readonly Action<int> _onChunkSent;

        public ProgressByteArrayContent(byte[] data, Action<int> onChunkSent)
        {
            _data = data;
            _onChunkSent = onChunkSent;
        }

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
        {
            const int chunkSize = 65536;
            for (int offset = 0; offset < _data.Length; offset += chunkSize)
            {
                int count = Math.Min(chunkSize, _data.Length - offset);
                await stream.WriteAsync(_data.AsMemory(offset, count)).ConfigureAwait(false);
                _onChunkSent(count);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _data.Length;
            return true;
        }
    }
}
