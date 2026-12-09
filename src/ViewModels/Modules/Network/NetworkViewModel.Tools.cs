using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using WinCarePro.Models;
using WinCarePro.Services;

namespace WinCarePro.ViewModels;

public partial class NetworkViewModel
{
    public async Task RunDiagnosticsAsync(bool userTriggered = false)
    {
        if (userTriggered && IsBusy) return;
        if (userTriggered) IsBusy = true;
        
        LogText("Starting connectivity diagnosis...".T());

        try
        {
            var internetTask = Task.Run(() => _engine.CheckInternetConnection());
            var gwTask = Task.Run(() => _engine.GetGatewayAddress());
            var gwReachTask = Task.Run(() => _engine.CheckGatewayReachability());
            var dnsTask = _engine.CheckDnsResolutionAsync(_cts?.Token ?? default);
            var ipTask = Task.Run(() => _engine.CheckIpStatus());
            var pingTask = _engine.AnalyzePingQualityAsync("1.1.1.1", 3);

            await Task.WhenAll(internetTask, gwTask, gwReachTask, dnsTask, ipTask, pingTask);

            if (_cts == null || _cts.IsCancellationRequested) return;

            var isInternet = await internetTask;
            var gw = await gwTask;
            var isGwReach = await gwReachTask;
            var isDnsOk = await dnsTask;
            var (v4, v6) = await ipTask;
            var (loss, latency, jitter) = await pingTask;

            InternetStatus = isInternet ? "Connected".T() : "No Internet".T();
            GatewayAddress = gw;
            GatewayReachability = isGwReach ? "Reachable".T() : "Unreachable".T();
            DnsStatus = isDnsOk ? "Resolving".T() : "Failed".T();

            string v4Status = v4 ? "Active".T() : "Inactive".T();
            string v6Status = v6 ? "Active".T() : "Inactive".T();
            IpStatus = $"IPv4: {v4Status}, IPv6: {v6Status}";

            LatencyMs = Math.Round(latency, 1);
            PacketLossPercent = Math.Round(loss, 1);
            JitterMs = Math.Round(jitter, 1);

            // Connection quality mapping
            if (loss > 10.0 || latency > 150.0)
                ConnectionQuality = "Poor".T();
            else if (loss > 2.0 || latency > 60.0 || jitter > 15.0)
                ConnectionQuality = "Moderate".T();
            else
                ConnectionQuality = "Good".T();
            
            // Add point to history charts
            AddHistoryPoint(PingHistory, LatencyMs);

            LogText(string.Format("Diagnostics complete. Latency: {0}ms, Jitter: {1}ms, Packet Loss: {2}%.".T(), LatencyMs, JitterMs, PacketLossPercent));
        }
        catch (Exception ex)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogText(string.Format("Diagnostics error: {0}".T(), ex.Message));
            }
        }
        finally
        {
            if (userTriggered)
            {
                IsBusy = false;
            }
        }
    }

    public async Task RunPingTestAsync()
    {
        string host = string.IsNullOrWhiteSpace(TestHost) ? "8.8.8.8" : TestHost.Trim();
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var token = _cts?.Token ?? default;
            await _engine.RunPingTestAsync(host, 4, token);
        }
        catch (OperationCanceledException)
        {
            // Clean cancellation
        }
        catch (Exception ex)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogText(string.Format("Ping test failed: {0}".T(), ex.Message));
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("NetworkViewModel.RunPingTest", ex);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RunTracerouteAsync()
    {
        string host = string.IsNullOrWhiteSpace(TestHost) ? "8.8.8.8" : TestHost.Trim();
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var token = _cts?.Token ?? default;
            await _engine.RunTracerouteAsync(host, 30, token);
        }
        catch (OperationCanceledException)
        {
            // Clean cancellation
        }
        catch (Exception ex)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogText(string.Format("Traceroute failed: {0}".T(), ex.Message));
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("NetworkViewModel.RunTraceroute", ex);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RunDnsLookupAsync()
    {
        string host = string.IsNullOrWhiteSpace(TestHost) ? "google.com" : TestHost.Trim();
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var token = _cts?.Token ?? default;
            await _engine.RunDnsLookupAsync(host, token);
        }
        catch (OperationCanceledException)
        {
            // Clean cancellation
        }
        catch (Exception ex)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogText(string.Format("DNS Lookup failed: {0}".T(), ex.Message));
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("NetworkViewModel.RunDnsLookup", ex);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RunPortScanAsync()
    {
        string host = string.IsNullOrWhiteSpace(TestHost) ? (string.IsNullOrWhiteSpace(PortScannerHost) ? "127.0.0.1" : PortScannerHost.Trim()) : TestHost.Trim();
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var ports = PortScannerPorts.Split(',')
                .Select(p => int.TryParse(p.Trim(), out int val) ? val : -1)
                .Where(v => v > 0)
                .ToArray();

            if (ports.Length == 0)
            {
                ports = new[] { 80, 443, 3389, 8080, 22 };
            }

            var token = _cts?.Token ?? default;
            await _engine.RunPortScanAsync(host, ports, token);
        }
        catch (OperationCanceledException)
        {
            // Clean cancellation
        }
        catch (Exception ex)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogText(string.Format("Port scan failed: {0}".T(), ex.Message));
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("NetworkViewModel.RunPortScan", ex);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}
