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
    private const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/134.0.0.0 Safari/537.36";
    private const int DownloadStreams = 4;
    private const int UploadStreams = 2;
    private const int ReportIntervalMs = 100;

    private static readonly (string Name, string Url)[] PingEndpoints =
    {
        ("Cloudflare Edge", "https://speed.cloudflare.com/cdn-cgi/trace"),
        ("Cloudflare Global", "https://cloudflare.com/cdn-cgi/trace"),
        ("Google Edge", "https://www.google.com/generate_204")
    };

    private static readonly (string Name, string Url)[] DownloadEndpoints =
    {
        ("Cloudflare Speed", "https://speed.cloudflare.com/__down?bytes=25000000"),
        ("OVH Proof", "https://proof.ovh.net/files/10Mb.dat"),
        ("CacheFly CDN", "https://cachefly.cachefly.net/10mb.test")
    };

    private static readonly (string Name, string Url)[] UploadEndpoints =
    {
        ("Cloudflare Speed", "https://speed.cloudflare.com/__up"),
        ("Postman Echo", "https://postman-echo.com/post"),
        ("HttpBin", "https://httpbin.org/post")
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
                ConnectTimeout = TimeSpan.FromSeconds(5),
                MaxConnectionsPerServer = 8,
                AutomaticDecompression = System.Net.DecompressionMethods.None
            });

        client.Timeout = TimeSpan.FromSeconds(15);
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");
        return client;
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string url)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        req.Headers.TryAddWithoutValidation("Accept", "*/*");
        req.Headers.TryAddWithoutValidation("Cache-Control", "no-cache, no-store");
        if (url.Contains("speed.cloudflare.com", StringComparison.OrdinalIgnoreCase))
        {
            req.Headers.TryAddWithoutValidation("Origin", "https://speed.cloudflare.com");
            req.Headers.TryAddWithoutValidation("Referer", "https://speed.cloudflare.com/");
        }
        return req;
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

            if (downloadMbps <= 0 && uploadMbps <= 0)
            {
                progress?.Report(new NetworkSpeedTestProgress
                {
                    Phase = NetworkSpeedTestPhase.Error,
                    ProgressPercent = 0,
                    CurrentPingMs = pingMs,
                    CurrentJitterMs = jitterMs,
                    ServerName = serverName,
                    IspName = ispName
                });
                return OperationResult<NetworkSpeedTestResult>.Fail(
                    "Unable to measure download or upload throughput from any speed test server.",
                    errorCode: "NET_SPEEDTEST_NO_THROUGHPUT");
            }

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

            try
            {
                DbManager.SaveSpeedTestHistory(result);
            }
            catch (Exception dbEx)
            {
                CrashLogger.LogException("SpeedTestEngine.SaveHistory", dbEx);
            }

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
                    using var req = CreateRequest(HttpMethod.Get, url);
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
            long warmupBytes = 0;
            double warmupElapsed = 0;
            bool warmupCaptured = false;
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
                    if (!warmupCaptured && elapsed >= 1.5)
                    {
                        warmupBytes = bytesNow;
                        warmupElapsed = elapsed;
                        warmupCaptured = true;
                    }
                    double mbps = warmupCaptured && elapsed > warmupElapsed + 0.1
                        ? CalculateMbps(bytesNow - warmupBytes, elapsed - warmupElapsed)
                        : CalculateMbps(bytesNow, elapsed);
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
                    using var req = CreateRequest(HttpMethod.Get, url);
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
                double totalElapsed = Math.Max(0.005, sw.Elapsed.TotalSeconds);
                double finalMbps = warmupCaptured && totalElapsed >= 2.0 && totalBytes > warmupBytes
                    ? CalculateMbps(totalBytes - warmupBytes, totalElapsed - warmupElapsed)
                    : CalculateMbps(totalBytes, totalElapsed);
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
        var payload = new byte[512 * 1024]; // 512 KB chunk for broad server compatibility
        Random.Shared.NextBytes(payload);

        foreach (var (epName, url) in UploadEndpoints)
        {
            ct.ThrowIfCancellationRequested();
            long totalSent = 0;
            long warmupSent = 0;
            double warmupElapsed = 0;
            bool warmupCaptured = false;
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
                    if (!warmupCaptured && elapsed >= 1.5)
                    {
                        warmupSent = sentNow;
                        warmupElapsed = elapsed;
                        warmupCaptured = true;
                    }
                    double mbps = warmupCaptured && elapsed > warmupElapsed + 0.1
                        ? CalculateMbps(sentNow - warmupSent, elapsed - warmupElapsed)
                        : CalculateMbps(sentNow, elapsed);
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

            var uploadTasks = new List<Task>(UploadStreams);
            for (int s = 0; s < UploadStreams; s++)
            {
                uploadTasks.Add(Task.Run(async () =>
                {
                    for (int i = 0; i < 10 && !ulCts.IsCancellationRequested; i++)
                    {
                        using var content = new ProgressByteArrayContent(payload, bytes => Interlocked.Add(ref totalSent, bytes));
                        using var req = CreateRequest(HttpMethod.Post, url);
                        req.Content = content;
                        using var resp = await client.SendAsync(req, ulCts.Token).ConfigureAwait(false);
                        if (!resp.IsSuccessStatusCode)
                        {
                            throw new HttpRequestException($"Upload endpoint {epName} returned {(int)resp.StatusCode} ({resp.StatusCode}).");
                        }
                    }
                }, ulCts.Token));
            }

            try
            {
                await Task.WhenAll(uploadTasks).ConfigureAwait(false);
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
                double totalElapsed = Math.Max(0.005, sw.Elapsed.TotalSeconds);
                return warmupCaptured && totalElapsed >= 2.0 && totalSent > warmupSent
                    ? CalculateMbps(totalSent - warmupSent, totalElapsed - warmupElapsed)
                    : CalculateMbps(totalSent, totalElapsed);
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
            Headers.TryAddWithoutValidation("Content-Type", "application/octet-stream");
        }

        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
            => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context, CancellationToken cancellationToken)
        {
            const int chunkSize = 65536;
            for (int offset = 0; offset < _data.Length; offset += chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int count = Math.Min(chunkSize, _data.Length - offset);
                await stream.WriteAsync(_data.AsMemory(offset, count), cancellationToken).ConfigureAwait(false);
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
