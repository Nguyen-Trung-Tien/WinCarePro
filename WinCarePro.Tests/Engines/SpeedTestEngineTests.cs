using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Engines;
using WinCarePro.Database;
using WinCarePro.Models;
using Xunit;

namespace WinCarePro.Tests.Engines;

[Collection("DatabaseTestCollection")]
public class SpeedTestEngineTests
{
    [Fact]
    public void CalculateMbps_ComputesExactThroughput()
    {
        Assert.Equal(100.0, SpeedTestEngine.CalculateMbps(12_500_000, 1.0));
        Assert.Equal(0.0, SpeedTestEngine.CalculateMbps(0, 1.0));
        Assert.Equal(0.0, SpeedTestEngine.CalculateMbps(1024, 0.0));
    }

    [Fact]
    public void CalculateJitterMs_ComputesAverageDelta()
    {
        var samples = new List<double> { 10.0, 14.0, 12.0, 16.0 };
        // |14-10|=4, |12-14|=2, |16-12|=4 -> avg = 10/3 = 3.33
        Assert.Equal(3.33, SpeedTestEngine.CalculateJitterMs(samples));
        Assert.Equal(0.0, SpeedTestEngine.CalculateJitterMs(new List<double> { 10.0 }));
    }

    [Fact]
    public async Task RunSpeedTestAsync_PreCancelledToken_ReturnsCancelled()
    {
        var engine = new SpeedTestEngine(new StubHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await engine.RunSpeedTestAsync(ct: cts.Token);
        Assert.Equal(OperationStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task RunSpeedTestAsync_PrimaryEndpointFails_FallsBackToSecondary()
    {
        DbManager.InitializeDatabase();
        var handler = new StubHandler(async (req, ct) =>
        {
            var url = req.RequestUri?.ToString() ?? string.Empty;
            if (req.Content != null)
            {
                await req.Content.ReadAsByteArrayAsync(ct);
            }
            // Fail primary ping/download/upload endpoints
            if (url.Contains("1.1.1.1") || url.Contains("speed.cloudflare.com"))
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }
            // Succeed on fallback endpoints
            var resp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[32768])
            };
            return resp;
        });

        var engine = new SpeedTestEngine(handler);
        var result = await engine.RunSpeedTestAsync();

        Assert.Equal(OperationStatus.Success, result.Status);
        Assert.NotNull(result.Data);
        Assert.True(result.Data!.PingMs > 0);
        Assert.True(result.Data.DownloadMbps > 0);
        Assert.True(result.Data.UploadMbps > 0);
    }

    [Fact]
    public void SaveAndGetSpeedTestHistory_PersistsToSqlite()
    {
        DbManager.InitializeDatabase();
        var item = new NetworkSpeedTestResult
        {
            PingMs = 12.5,
            JitterMs = 1.8,
            DownloadMbps = 250.4,
            UploadMbps = 120.2,
            ServerName = "Test Edge",
            IspName = "Test ISP",
            Timestamp = DateTime.Now
        };

        DbManager.SaveSpeedTestHistory(item);
        var history = DbManager.GetSpeedTestHistory(5);

        Assert.NotEmpty(history);
        Assert.Contains(history, h => h.ServerName == "Test Edge" && Math.Abs(h.DownloadMbps - 250.4) < 0.01);
    }

    [Fact]
    public async Task RunSpeedTestAsync_CloudflareRequestsIncludeOriginAndRefererHeaders()
    {
        DbManager.InitializeDatabase();
        bool sawCloudflareHeaders = false;

        var handler = new StubHandler(async (req, ct) =>
        {
            var url = req.RequestUri?.ToString() ?? string.Empty;
            if (req.Content != null)
            {
                await req.Content.ReadAsByteArrayAsync(ct);
            }

            if (url.Contains("speed.cloudflare.com", StringComparison.OrdinalIgnoreCase) &&
                req.Headers.TryGetValues("Origin", out var origins) &&
                req.Headers.TryGetValues("Referer", out var referers))
            {
                if (string.Join("", origins).Contains("speed.cloudflare.com") &&
                    string.Join("", referers).Contains("speed.cloudflare.com"))
                {
                    sawCloudflareHeaders = true;
                }
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[32768])
            };
        });

        var engine = new SpeedTestEngine(handler);
        var result = await engine.RunSpeedTestAsync();

        Assert.Equal(OperationStatus.Success, result.Status);
        Assert.True(sawCloudflareHeaders);
    }

    [Fact]
    public async Task RunSpeedTestAsync_AllThroughputEndpointsFail_ReturnsNoThroughputError()
    {
        var handler = new StubHandler((req, _) =>
        {
            var url = req.RequestUri?.ToString() ?? string.Empty;
            if (url.Contains("cdn-cgi/trace") || url.Contains("generate_204"))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("colo=SIN\nloc=VN\n")
                });
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
        });

        var engine = new SpeedTestEngine(handler);
        var result = await engine.RunSpeedTestAsync();

        Assert.Equal(OperationStatus.Failed, result.Status);
        Assert.Equal("NET_SPEEDTEST_NO_THROUGHPUT", result.ErrorCode);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _fn;
        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> fn) => _fn = fn;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _fn(request, cancellationToken);
    }
}
