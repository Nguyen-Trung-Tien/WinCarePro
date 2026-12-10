using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;
using WinCarePro.Services;

namespace WinCarePro.ViewModels;

public partial class NetworkViewModel
{
    public async Task StartDnsBenchmarkAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        LogText("Initiating DNS query resolution benchmark...".T());
        CancelDnsBenchmark();
        _dnsCts = new System.Threading.CancellationTokenSource();
        var token = _dnsCts.Token;
        try
        {
            var result = await _engine.RunDnsBenchmarkAsync(token);
            if (token.IsCancellationRequested || (_cts != null && _cts.IsCancellationRequested)) return;
            try
            {
                _dispatcherQueue?.TryEnqueue(() =>
                {
                    try
                    {
                        if (token.IsCancellationRequested || (_cts != null && _cts.IsCancellationRequested)) return;
                        DnsServers.Clear();
                        foreach (var server in result)
                        {
                            DnsServers.Add(server);
                        }
                        var fastest = result.FirstOrDefault(d => d.IsFastest);
                        _fastestDns = fastest;
                        if (fastest == null)
                        {
                            FastestDnsText = "Failed";
                        }
                        else
                        {
                            OnPropertyChanged(nameof(FastestDnsText));
                        }
                        OnPropertyChanged(nameof(IsDnsServersEmpty));
                    }
                    catch (Exception ex)
                    {
                        WinCarePro.Infrastructure.Logging.CrashLogger.LogException("NetworkViewModel.DnsBenchmarkUI", ex);
                    }
                });
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("NetworkViewModel.DnsBenchmarkEnqueue", ex);
            }

            await _historyService.SaveDnsBenchmarkResultAsync(result);
            _notificationService?.ShowSuccess("DNS Benchmark Completed".T(), string.Format("Fastest server: {0}".T(), FastestDnsText));
        }
        catch (OperationCanceledException)
        {
            // Do not update UI or log if cancelled
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested && (_cts == null || !_cts.IsCancellationRequested))
            {
                LogText($"DNS benchmark error: {ex.Message}");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ApplyDnsAsync(DnsServerInfo server)
    {
        if (IsBusy || server == null) return;
        IsBusy = true;
        try
        {
            var token = _cts?.Token ?? default;
            bool ok = await _engine.ApplyDnsSettingsAsync(server.Name, server.PrimaryIp, server.SecondaryIp, token);
            if (_cts == null || _cts.IsCancellationRequested) return;
            if (ok)
            {
                LogText(string.Format("Successfully applied DNS: {0}".T(), server.Name));
                _notificationService?.ShowSuccess("DNS Server Updated".T(), string.Format("Active interface configured to use {0}.".T(), server.Name));
            }
            else
            {
                LogText("Failed to apply DNS settings (Requires administrator privilege).".T());
                _notificationService?.ShowError("DNS Setup Failed".T(), "Administrative privileges required.".T());
            }
            await RunDiagnosticsAsync();
        }
        catch (OperationCanceledException)
        {
            // Clean exit on cancellation
        }
        catch (Exception ex)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogText($"Error applying DNS settings: {ex.Message}");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task SwitchToFastestDnsAsync()
    {
        if (_fastestDns != null)
        {
            await ApplyDnsAsync(_fastestDns);
        }
        else if (DnsServers.Any(d => d.AverageQueryMs > 0))
        {
            var best = DnsServers.Where(d => d.AverageQueryMs > 0).OrderBy(d => d.AverageQueryMs).FirstOrDefault();
            if (best != null)
            {
                await ApplyDnsAsync(best);
            }
        }
        else
        {
            await StartDnsBenchmarkAsync();
            if (_fastestDns != null)
            {
                await ApplyDnsAsync(_fastestDns);
            }
        }
    }

    public async Task RestoreDefaultDnsAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        LogText("Restoring DNS to Automatic (DHCP)...".T());
        try
        {
            var token = _cts?.Token ?? default;
            bool ok = await _engine.ApplyDnsSettingsAsync("DHCP (Automatic)", "", "", token);
            if (_cts == null || _cts.IsCancellationRequested) return;
            if (ok)
            {
                LogText("Successfully reset DNS to Automatic (DHCP).".T());
                _notificationService?.ShowSuccess("DNS Restored".T(), "Network adapter configured to obtain DNS automatically.".T());
            }
            else
            {
                LogText("Failed to reset DNS (Requires Administrator privilege).".T());
                _notificationService?.ShowError("DNS Setup Failed".T(), "Administrative privileges required.".T());
            }
            await RunDiagnosticsAsync();
            LoadAdapters();
        }
        catch (OperationCanceledException)
        {
            // Clean exit on cancellation
        }
        catch (Exception ex)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogText($"Error resetting DNS: {ex.Message}");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RunRepairOperationAsync(string operation)
    {
        if (IsBusy) return;

        var dialogService = App.Services?.GetService<Services.Contracts.IDialogService>();
        bool needsConfirm = operation.ToLowerInvariant() is "smartrepair" or "autorepairall" or "winsock" or "resetwinsock" or "tcpip" or "resettcp" or "resettcpip" or "firewall" or "repairfirewall" or "resetfirewall" or "adapter" or "resetadapters" or "restartadapter";
        if (needsConfirm && dialogService != null)
        {
            bool confirmed = await dialogService.ShowConfirmModalAsync(new Core.Models.ConfirmModalOptions(
                Title: "Modal_NetReset_Title".T(),
                Message: "Modal_NetReset_Confirm".T(),
                ConfirmText: "Confirm".T(),
                CancelText: "Cancel".T(),
                IsDanger: true));
            if (!confirmed) return;
        }

        IsBusy = true;
        LogText(string.Format("Initiating repair action: {0}...".T(), operation));
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            if (operation.Equals("smartrepair", StringComparison.OrdinalIgnoreCase) ||
                operation.Equals("autorepairall", StringComparison.OrdinalIgnoreCase))
            {
                LogText("[Smart Auto-Repair] Step 1/5: Flushing DNS & ARP cache...".T());
                await _engine.FlushDnsAsync();

                LogText("[Smart Auto-Repair] Step 2/5: Resetting Winsock socket catalogs...".T());
                await _engine.ResetWinsockAsync();

                LogText("[Smart Auto-Repair] Step 3/5: Rebuilding TCP/IP network stack...".T());
                await _engine.ResetTcpIpAsync();

                LogText("[Smart Auto-Repair] Step 4/5: Rebinding IP & DHCP lease...".T());
                await _engine.ReleaseRenewIpAsync();

                LogText("[Smart Auto-Repair] Step 5/5: Optimizing TCP Auto-Tuning throughput...".T());
                await _engine.OptimizeTcpAutoTuningAsync();

                LogText("[Smart Auto-Repair] Completed: Network stack, DNS cache and socket routing successfully restored.".T());
                _notificationService?.ShowSuccess("Smart Network Repair".T(), "Network stack, DNS cache and socket routing successfully restored and optimized.".T());
                SummaryNetworkText = "Network stack, DNS cache and socket routing successfully restored and optimized.".T();
                IsSummaryCardVisible = true;
                await RunDiagnosticsAsync();
                return;
            }

            bool ok = operation.ToLower() switch
            {
                "dns" or "flushdns" => await _engine.FlushDnsAsync(),
                "winsock" or "resetwinsock" => await _engine.ResetWinsockAsync(),
                "tcpip" or "resettcp" or "resettcpip" => await _engine.ResetTcpIpAsync(),
                "iprenew" or "renewdhcp" or "renewip" => await _engine.ReleaseRenewIpAsync(),
                "adapter" or "resetadapters" or "restartadapter" => await _engine.RestartNetworkAdapterAsync(),
                "firewall" or "repairfirewall" or "resetfirewall" => await _engine.ResetFirewallAsync(),
                "proxy" or "resetproxy" => await _engine.ResetProxyAsync(),
                "hosts" or "resethosts" => await _engine.ResetHostsFileAsync(),
                "optimize" or "optimizetcp" => await _engine.OptimizeTcpAutoTuningAsync(),
                "green" or "disableeee" => await _engine.DisableEnergyEfficientEthernetAsync(),
                _ => false
            };

            if (_cts == null || _cts.IsCancellationRequested) return;

            if (ok)
            {
                LogText("Repair operation succeeded.".T());
                _notificationService?.ShowSuccess("Network Repair".T(), string.Format("Operation '{0}' completed successfully.".T(), operation));
                SummaryNetworkText = string.Format("Operation '{0}' completed successfully. Network adapter refreshed.".T(), operation);
                IsSummaryCardVisible = true;
                if (needsConfirm && dialogService != null)
                {
                    await dialogService.ShowSuccessModalAsync(new Core.Models.SuccessModalOptions(
                        Title: "Network Repair".T(),
                        Message: SummaryNetworkText,
                        Duration: sw.Elapsed));
                }
            }
            else
            {
                LogText("Repair operation encountered errors.".T());
                _notificationService?.ShowWarning("Network Repair".T(), string.Format("Operation '{0}' failed or requires Administrator elevation.".T(), operation));
                if (dialogService != null)
                {
                    await dialogService.ShowAlertModalAsync(new Core.Models.AlertModalOptions(
                        Title: "Modal_OperationFailed_Title".T(),
                        Message: string.Format("Operation '{0}' failed or requires Administrator elevation.".T(), operation),
                        ErrorCode: Core.Models.ErrorCodes.OsPermElevationRequired,
                        CorrelationId: CrashLogger.CurrentCorrelationId,
                        ShowRunAsAdminButton: true));
                }
            }
            await RunDiagnosticsAsync(); // refresh connectivity status
        }
        catch (Exception ex)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogText(string.Format("Repair failed: {0}".T(), ex.Message));
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool _isDohEnabled;
    public bool IsDohEnabled
    {
        get => _isDohEnabled;
        set => SetPropertyOnUI(() => _isDohEnabled, v => _isDohEnabled = v, value);
    }

    private string _selectedDohProvider = "Cloudflare";
    public string SelectedDohProvider
    {
        get => _selectedDohProvider;
        set => SetPropertyOnUI(() => _selectedDohProvider, v => _selectedDohProvider = v, value);
    }

    public async Task InitializeDohAsync()
    {
        try
        {
            bool isEnabled = await _engine.IsDohEnabledAsync();
            _dispatcherQueue?.TryEnqueue(() =>
            {
                _isDohEnabled = isEnabled;
                OnPropertyChanged(nameof(IsDohEnabled));
            });
        }
        catch (Exception ex)
        {
            LogText($"Failed to detect DoH state: {ex.Message}");
        }
    }

    public async Task ApplyDohSettingsAsync()
    {
        if (IsBusy) return;
        IsBusy = true;

        try
        {
            bool enable = IsDohEnabled;
            string primaryIp = "";
            string secondaryIp = "";
            string template = "";

            if (enable)
            {
                switch (SelectedDohProvider)
                {
                    case "Google":
                        primaryIp = "8.8.8.8";
                        secondaryIp = "8.8.4.4";
                        template = "https://dns.google/dns-query";
                        break;
                    case "AdGuard":
                        primaryIp = "94.140.14.14";
                        secondaryIp = "94.140.15.15";
                        template = "https://dns.adguard-dns.com/dns-query";
                        break;
                    case "NextDNS":
                        primaryIp = "45.90.28.0";
                        secondaryIp = "45.90.30.0";
                        template = "https://dns.nextdns.io";
                        break;
                    case "Cloudflare":
                    default:
                        primaryIp = "1.1.1.1";
                        secondaryIp = "1.0.0.1";
                        template = "https://cloudflare-dns.com/dns-query";
                        break;
                }
            }

            bool success = await _engine.SetDohSettingsAsync(enable, primaryIp, secondaryIp, template);

            _dispatcherQueue?.TryEnqueue(() =>
            {
                if (success)
                {
                    LogText(enable ? "DNS over HTTPS successfully enabled.".T() : "DNS over HTTPS successfully disabled.".T());
                    _notificationService?.ShowSuccess("Secure DNS Updated".T(), enable ? "DNS over HTTPS configured successfully." : "DNS config reset to automatic.");
                }
                else
                {
                    LogText("Failed to update DNS over HTTPS configuration. Admin rights required.".T());
                    _notificationService?.ShowError("Secure DNS Failed".T(), "Administrative privileges required.");
                    // Revert state
                    _isDohEnabled = !enable;
                    OnPropertyChanged(nameof(IsDohEnabled));
                }
            });

            await RunDiagnosticsAsync();
        }
        catch (Exception ex)
        {
            LogText($"Error updating DoH: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }
}

