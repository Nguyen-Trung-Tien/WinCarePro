using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Engines;
using WinCarePro.Models;
using Xunit;

namespace WinCarePro.Tests.Engines;

public class NetworkSpeedTestTests
{
    [Fact]
    public void CalculateMbps_ComputesExpectedBandwidth()
    {
        // 12,500,000 bytes in 1.0 second = 100.0 Mbps
        double mbps = NetworkEngine.CalculateMbps(12_500_000, 1.0);
        Assert.Equal(100.0, mbps);
    }

    [Fact]
    public void CalculateMbps_ZeroOrInvalidInputs_ReturnsZero()
    {
        Assert.Equal(0.0, NetworkEngine.CalculateMbps(0, 1.0));
        Assert.Equal(0.0, NetworkEngine.CalculateMbps(1000, 0.0));
        Assert.Equal(0.0, NetworkEngine.CalculateMbps(-500, 1.0));
    }

    [Fact]
    public async Task RunSpeedTestAsync_PreCancelledToken_ReturnsCancelledResult()
    {
        var engine = new NetworkEngine();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = await engine.RunSpeedTestAsync(cancellationToken: cts.Token);

        Assert.Equal(OperationStatus.Cancelled, result.Status);
        Assert.Equal("SPEEDTEST_CANCELLED", result.ErrorCode);
    }

    [Fact]
    public void NetworkSpeedTestResult_DefaultServerName_IsCloudflareEdge()
    {
        var res = new NetworkSpeedTestResult();
        Assert.Equal("Cloudflare Edge", res.ServerName);
    }

    [Fact]
    public void CreateSpeedTestRequest_CloudflareUrl_AttachesBrowserHeaders()
    {
        using var req = NetworkEngine.CreateSpeedTestRequest(HttpMethod.Get, "https://speed.cloudflare.com/__down?bytes=0");
        Assert.True(req.Headers.Contains("User-Agent"));
        Assert.Equal("https://speed.cloudflare.com", req.Headers.GetValues("Origin").FirstOrDefault());
        Assert.Equal("https://speed.cloudflare.com/", req.Headers.GetValues("Referer").FirstOrDefault());
    }
}
