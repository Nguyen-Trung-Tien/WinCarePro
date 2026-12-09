using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using WinCarePro.Core.Helpers;

namespace WinCarePro.Engines;

public partial class NetworkEngine
{
    public async Task<bool> FlushDnsAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Flushing DNS cache...");
        bool ok = await RunProcessAsync("ipconfig.exe", "/flushdns");
        Database.DbManager.LogAction("Flush DNS", "Network Repair", ok ? "Success" : "Failed");
        Database.DbManager.InsertAuditLog("NetworkRepair", "FlushDns", "ipconfig /flushdns", ok ? "SUCCESS" : "FAILED", correlationId: Infrastructure.Logging.CrashLogger.CurrentCorrelationId);
        return ok;
    }

    public async Task<bool> ResetWinsockAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Resetting Winsock Catalog (requires restart)...");
        bool ok = await RunProcessAsync("netsh.exe", "winsock", "reset");
        Database.DbManager.LogAction("Reset Winsock", "Network Repair", ok ? "Success" : "Failed");
        Database.DbManager.InsertAuditLog("NetworkRepair", "ResetWinsock", "netsh winsock reset", ok ? "SUCCESS" : "FAILED", privilegeMode: "Elevated", correlationId: Infrastructure.Logging.CrashLogger.CurrentCorrelationId);
        return ok;
    }

    public async Task<bool> ResetTcpIpAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Resetting TCP/IP stack...");
        bool ok = await RunProcessAsync("netsh.exe", "int", "ip", "reset");
        Database.DbManager.LogAction("Reset TCP/IP", "Network Repair", ok ? "Success" : "Failed");
        Database.DbManager.InsertAuditLog("NetworkRepair", "ResetTcpIp", "netsh int ip reset", ok ? "SUCCESS" : "FAILED", privilegeMode: "Elevated", correlationId: Infrastructure.Logging.CrashLogger.CurrentCorrelationId);
        return ok;
    }

    public async Task<bool> ReleaseRenewIpAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Releasing IP Address...");
        await RunProcessAsync("ipconfig.exe", "/release");
        await Task.Delay(1000, ct);
        Log("Renewing IP Address...");
        bool ok = await RunProcessAsync("ipconfig.exe", "/renew");
        Database.DbManager.LogAction("Release/Renew IP", "Network Repair", ok ? "Success" : "Failed");
        Database.DbManager.InsertAuditLog("NetworkRepair", "ReleaseRenewIp", "ipconfig /renew", ok ? "SUCCESS" : "FAILED", correlationId: Infrastructure.Logging.CrashLogger.CurrentCorrelationId);
        return ok;
    }

    public async Task<bool> ResetFirewallAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Resetting Windows Firewall to defaults...");
        bool ok = await RunProcessAsync("netsh.exe", "advfirewall", "reset");
        Database.DbManager.LogAction("Reset Firewall", "Network Repair", ok ? "Success" : "Failed");
        Database.DbManager.InsertAuditLog("NetworkRepair", "ResetFirewall", "netsh advfirewall reset", ok ? "SUCCESS" : "FAILED", privilegeMode: "Elevated", correlationId: Infrastructure.Logging.CrashLogger.CurrentCorrelationId);
        return ok;
    }

    public async Task<bool> ResetProxyAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Resetting proxy settings...");
        try
        {
            // Reset WinHTTP proxy
            await RunProcessAsync("netsh.exe", "winhttp", "reset", "proxy");

            // Disable internet settings proxy
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", true);
            if (key != null)
            {
                key.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
                key.DeleteValue("ProxyServer", false);
                key.DeleteValue("ProxyOverride", false);
            }
            Log("Proxy settings cleared in Registry.");
            Database.DbManager.LogAction("Reset Proxy", "Network Repair", "Success");
            return true;
        }
        catch (Exception ex)
        {
            Log($"Failed to reset proxy: {ex.Message}");
            return false;
        }
    }

    public async Task<bool> RestartNetworkAdapterAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Attempting network adapters restart...");
        try
        {
            // We run a powershell command to restart enabled network adapters
            var result = await ProcessRunner.RunAsync(
                "powershell.exe",
                new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | Restart-NetAdapter -Confirm:$false" },
                TimeSpan.FromSeconds(45),
                onOutput: Log,
                onError: Log,
                cancellationToken: ct
            );
            if (result.ExitCode != 0 && !ProcessRunner.IsRunningAsAdministrator())
            {
                Log("Standard adapter restart failed due to permissions. Requesting elevated privileges (UAC)...");
                result = await ProcessRunner.RunElevatedAsync(
                    "powershell.exe",
                    new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | Restart-NetAdapter -Confirm:$false" },
                    TimeSpan.FromSeconds(60)
                );
            }
            if (result.ExitCode == 0)
            {
                Log("Restart adapter command triggered via PowerShell.");
                Database.DbManager.LogAction("Restart Adapter", "Network Repair", "Success");
                return true;
            }
            else
            {
                Log($"Failed to restart adapter. PowerShell exited with code {result.ExitCode}.");
                Database.DbManager.LogAction("Restart Adapter", "Network Repair", "Failed");
            }
        }
        catch (Exception ex)
        {
            Log($"Failed to restart adapter: {ex.Message}");
        }
        return false;
    }

    private async Task<bool> RunProcessAsync(string filename, params string[] arguments)
    {
        try
        {
            var result = await ProcessRunner.RunAsync(
                filename,
                arguments,
                TimeSpan.FromSeconds(30),
                onOutput: Log,
                onError: Log
            );
            if (result.ExitCode != 0 && !ProcessRunner.IsRunningAsAdministrator())
            {
                Log($"Execution of {filename} failed with code {result.ExitCode}. Requesting elevated privileges (UAC)...");
                result = await ProcessRunner.RunElevatedAsync(
                    filename,
                    arguments,
                    TimeSpan.FromSeconds(45)
                );
            }
            return result.ExitCode == 0;
        }
        catch (Exception ex)
        {
            Log($"Process error running {filename}: {ex.Message}");
            return false;
        }
    }

    public async Task<bool> ResetHostsFileAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Resetting Hosts file to system defaults...");
        try
        {
            string hostsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers\\etc\\hosts");
            if (File.Exists(hostsPath))
            {
                // Clear ReadOnly attribute if present (prevents UnauthorizedAccessException on Windows)
                var attr = File.GetAttributes(hostsPath);
                if ((attr & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(hostsPath, attr & ~FileAttributes.ReadOnly);
                }

                string backupPath = hostsPath + ".bak";
                File.Copy(hostsPath, backupPath, true);
                Log($"Hosts file backup created at: {backupPath}");
            }

            string defaultHosts = "# Created by WinCare Pro Network Repair Tools\r\n" +
                                 "127.0.0.1       localhost\r\n" +
                                 "::1             localhost\r\n";
            await File.WriteAllTextAsync(hostsPath, defaultHosts, ct);
            Log("Hosts file successfully reset to defaults.");
            Database.DbManager.LogAction("Reset Hosts File", "Network Repair", "Success");
            return true;
        }
        catch (Exception ex)
        {
            Log($"Failed to reset Hosts file (Requires Administrator privileges): {ex.Message}");
            Database.DbManager.LogAction("Reset Hosts File", "Network Repair", "Failed");
            return false;
        }
    }

    public async Task<bool> OptimizeTcpAutoTuningAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Optimizing TCP Window Auto-Tuning level...");
        bool ok = await RunProcessAsync("netsh.exe", "int", "tcp", "set", "global", "autotuninglevel=normal");
        Database.DbManager.LogAction("Optimize TCP AutoTuning", "Network Repair", ok ? "Success" : "Failed");
        return ok;
    }

    public async Task<bool> DisableEnergyEfficientEthernetAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Disabling network adapter energy saving features (Green/EEE)...");
        try
        {
            string script = "Get-NetAdapterAdvancedProperty | Where-Object { $_.DisplayName -like '*Energy*' -or $_.DisplayName -like '*Green*' -or $_.DisplayName -like '*Power Saving*' } | " +
                            "foreach { Set-NetAdapterAdvancedProperty -Name $_.InterfaceAlias -RegistryKeyword $_.RegistryKeyword -RegistryValue '0' -NoRestart; }";
            var result = await ProcessRunner.RunAsync(
                "powershell.exe",
                new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script },
                TimeSpan.FromSeconds(45),
                onOutput: Log,
                onError: Log,
                cancellationToken: ct
            );
            if (result.ExitCode == 0)
            {
                Log("Energy saving Ethernet properties set to Disabled via PowerShell.");
                Database.DbManager.LogAction("Disable Green Ethernet", "Network Repair", "Success");
                return true;
            }
            else
            {
                Log($"Failed to disable energy saving features. PowerShell exited with code {result.ExitCode}.");
            }
        }
        catch (Exception ex)
        {
            Log($"Failed to disable energy saving features (Requires Administrator privileges): {ex.Message}");
        }
        Database.DbManager.LogAction("Disable Green Ethernet", "Network Repair", "Failed");
        return false;
    }

    public async Task<bool> IsDohEnabledAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log("Checking DNS over HTTPS (DoH) status...");
        try
        {
            string script = "if (Get-Command Get-DnsClientDohServerAddress -ErrorAction SilentlyContinue) { Get-DnsClientDohServerAddress | Where-Object { $_.DohState -eq 'Enabled' -or $_.DohState -eq 'Required' } | ConvertTo-Json } else { write-output '' }";
            var result = await ProcessRunner.RunAsync(
                "powershell.exe",
                new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script },
                TimeSpan.FromSeconds(15),
                cancellationToken: ct
            );
            return !string.IsNullOrWhiteSpace(result.Output) && result.Output.Contains("Enabled");
        }
        catch (Exception ex)
        {
            Log($"Failed to check DoH status: {ex.Message}");
            return false;
        }
    }

    public async Task<bool> SetDohSettingsAsync(bool enable, string primaryDns, string secondaryDns, string dohTemplate, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        string actionName = enable ? "Enable DoH" : "Disable DoH";
        Log(enable ? $"Enabling DNS over HTTPS with primary: {primaryDns}, template: {dohTemplate}..." : "Disabling DNS over HTTPS and resetting DNS to automatic (DHCP)...");
        
        try
        {
            string script;
            if (enable)
            {
                if (!System.Net.IPAddress.TryParse(primaryDns?.Trim(), out _) ||
                    !System.Net.IPAddress.TryParse(secondaryDns?.Trim(), out _))
                {
                    Log("Validation Error: Invalid IP address for Primary or Secondary DNS server.");
                    Database.DbManager.LogAction(actionName, "Network Center", "Failed");
                    return false;
                }

                if (string.IsNullOrWhiteSpace(dohTemplate) ||
                    !Uri.TryCreate(dohTemplate, UriKind.Absolute, out var dohUri) ||
                    dohUri.Scheme != Uri.UriSchemeHttps ||
                    dohTemplate.IndexOfAny(new[] { '\'', '\"', ';', '&', '|', '`', '$', '<', '>', '\r', '\n' }) >= 0)
                {
                    Log("Validation Error: Invalid or unsafe DoH template URI. Must be a valid HTTPS URL without shell metacharacters.");
                    Database.DbManager.LogAction(actionName, "Network Center", "Failed");
                    return false;
                }

                string pDns = primaryDns.Trim();
                string sDns = secondaryDns.Trim();
                string template = dohTemplate.Trim();

                script = "$adapters = Get-NetAdapter | Where-Object { $_.Status -eq 'Up' }; " +
                         $"foreach ($adapter in $adapters) {{ Set-DnsClientServerAddress -InterfaceIndex $adapter.InterfaceIndex -ServerAddresses ('{pDns}', '{sDns}') }}; " +
                         "if (Get-Command Set-DnsClientDohServerAddress -ErrorAction SilentlyContinue) { " +
                         $"  Set-DnsClientDohServerAddress -ServerAddress '{pDns}' -DohTemplate '{template}' -AllowFallbackToUdp $true -AutoUpgrade $true; " +
                         $"  Set-DnsClientDohServerAddress -ServerAddress '{sDns}' -DohTemplate '{template}' -AllowFallbackToUdp $true -AutoUpgrade $true; " +
                         "}";
            }
            else
            {
                script = "$adapters = Get-NetAdapter | Where-Object { $_.Status -eq 'Up' }; " +
                         "foreach ($adapter in $adapters) { Set-DnsClientServerAddress -InterfaceIndex $adapter.InterfaceIndex -ResetServerAddresses }; " +
                         "if (Get-Command Clear-DnsClientDohServerAddress -ErrorAction SilentlyContinue) { Clear-DnsClientDohServerAddress }";
            }

            var result = await ProcessRunner.RunAsync(
                "powershell.exe",
                new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script },
                TimeSpan.FromSeconds(30),
                onOutput: Log,
                onError: Log
            );

            bool ok = result.ExitCode == 0;
            Database.DbManager.LogAction(actionName, "Network Center", ok ? "Success" : "Failed");
            return ok;
        }
        catch (Exception ex)
        {
            Log($"Failed to set DoH settings: {ex.Message}");
            Database.DbManager.LogAction(actionName, "Network Center", "Failed");
            return false;
        }
    }

    public async Task<bool> TestDohLatencyAndFallbackAsync(string primaryDns, int timeoutMs = 2000, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Log($"Testing DoH Server latency for {primaryDns}...");
        try
        {
            using var ping = new System.Net.NetworkInformation.Ping();
            var reply = await ping.SendPingAsync(primaryDns, timeoutMs);
            if (reply.Status == System.Net.NetworkInformation.IPStatus.Success)
            {
                Log($"DoH Server ({primaryDns}) latency is {reply.RoundtripTime} ms.");
                return true;
            }
            
            Log($"Warning: DoH Server ({primaryDns}) ping failed or timed out ({reply.Status}). Triggering DNS fallback...");
            await SetDohSettingsAsync(enable: false, "", "", "");
            return false;
        }
        catch (Exception ex)
        {
            Log($"DoH Latency Check Error: {ex.Message}. Falling back to default DNS.");
            await SetDohSettingsAsync(enable: false, "", "", "");
            return false;
        }
    }
}


