using System;
using System.Management;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Engines;

public sealed record DefenderPrivacyStatus(
    bool RealTimeProtectionEnabled,
    bool AntivirusEnabled,
    string SignatureVersion,
    bool AdvertisingIdDisabled,
    bool DiagnosticTelemetryMinimized);

public sealed class DefenderPrivacyEngine
{
    private const string AdvertisingKey = @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo";
    private const string DataCollectionKey = @"Software\Microsoft\Windows\CurrentVersion\Privacy";

    public async Task<OperationResult<DefenderPrivacyStatus>> GetStatusAsync(CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            return await Task.Run(() =>
            {
                bool rtp = false;
                bool av = false;
                string sigVersion = "Unknown";

                try
                {
                    using var searcher = new ManagementObjectSearcher(
                        @"root\Microsoft\Windows\Defender",
                        "SELECT RealTimeProtectionEnabled, AntivirusEnabled, AntivirusSignatureVersion FROM MSFT_MpComputerStatus");
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        ct.ThrowIfCancellationRequested();
                        rtp = obj["RealTimeProtectionEnabled"] is bool b1 && b1;
                        av = obj["AntivirusEnabled"] is bool b2 && b2;
                        sigVersion = obj["AntivirusSignatureVersion"]?.ToString() ?? "Unknown";
                        break;
                    }
                }
                catch
                {
                    // Fallback if Defender WMI provider is unavailable
                }

                bool adDisabled = false;
                using (var adKey = Registry.CurrentUser.OpenSubKey(AdvertisingKey, writable: false))
                {
                    if (adKey?.GetValue("Enabled") is int val) adDisabled = val == 0;
                }

                bool telemetryMin = false;
                using (var privKey = Registry.CurrentUser.OpenSubKey(DataCollectionKey, writable: false))
                {
                    if (privKey?.GetValue("TailoredExperiencesWithDiagnosticDataEnabled") is int val) telemetryMin = val == 0;
                }

                return OperationResult<DefenderPrivacyStatus>.Ok(
                    new DefenderPrivacyStatus(rtp, av, sigVersion, adDisabled, telemetryMin));
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<DefenderPrivacyStatus>.Fail("Defender & Privacy check cancelled.", ErrorCodes.OpCancelled);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DefenderPrivacyEngine.GetStatusAsync", ex);
            return OperationResult<DefenderPrivacyStatus>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }

    public async Task<OperationResult<bool>> SetAdvertisingIdDisabledAsync(bool disable, CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            return await Task.Run(() =>
            {
                using var key = Registry.CurrentUser.CreateSubKey(AdvertisingKey);
                if (key == null) return OperationResult<bool>.Fail("Failed to open AdvertisingInfo key.", ErrorCodes.InternalUnexpected);
                key.SetValue("Enabled", disable ? 0 : 1, RegistryValueKind.DWord);
                return OperationResult<bool>.Ok(true);
            }, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DefenderPrivacyEngine.SetAdvertisingIdDisabledAsync", ex);
            return OperationResult<bool>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }

    public async Task<OperationResult<bool>> SetTailoredExperiencesDisabledAsync(bool disable, CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            return await Task.Run(() =>
            {
                using var key = Registry.CurrentUser.CreateSubKey(DataCollectionKey);
                if (key == null) return OperationResult<bool>.Fail("Failed to open Privacy key.", ErrorCodes.InternalUnexpected);
                key.SetValue("TailoredExperiencesWithDiagnosticDataEnabled", disable ? 0 : 1, RegistryValueKind.DWord);
                return OperationResult<bool>.Ok(true);
            }, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DefenderPrivacyEngine.SetTailoredExperiencesDisabledAsync", ex);
            return OperationResult<bool>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }
}
