using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Engines;

public sealed record StartupItemInfo(
    string Name,
    string Command,
    string Scope,
    bool IsEnabled,
    string ImpactEstimate);

public sealed class StartupEngine
{
    private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedRunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public async Task<OperationResult<IReadOnlyList<StartupItemInfo>>> GetStartupItemsAsync(CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            return await Task.Run(() =>
            {
                var items = new List<StartupItemInfo>();
                ReadRunHive(Registry.CurrentUser, "CurrentUser", items, ct);
                ReadRunHive(Registry.LocalMachine, "LocalMachine", items, ct);
                return OperationResult<IReadOnlyList<StartupItemInfo>>.Ok(items);
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<IReadOnlyList<StartupItemInfo>>.Fail("Startup scan cancelled.", ErrorCodes.OpCancelled);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("StartupEngine.GetStartupItemsAsync", ex);
            return OperationResult<IReadOnlyList<StartupItemInfo>>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }

    public async Task<OperationResult<bool>> SetStartupEnabledAsync(StartupItemInfo item, bool enabled, CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            if (item == null || string.IsNullOrWhiteSpace(item.Name))
            {
                return OperationResult<bool>.Fail("Invalid startup item.", ErrorCodes.ValidationInvalidInput);
            }

            return await Task.Run(() =>
            {
                var root = item.Scope == "LocalMachine" ? Registry.LocalMachine : Registry.CurrentUser;
                using var approvedKey = root.OpenSubKey(ApprovedRunSubKey, writable: true) ?? root.CreateSubKey(ApprovedRunSubKey);
                if (approvedKey == null)
                {
                    return OperationResult<bool>.Fail("Unable to open StartupApproved registry key.", ErrorCodes.OsPermElevationRequired);
                }

                // Windows StartupApproved binary format: byte[0] == 0x02 (Enabled) or 0x03 (Disabled)
                byte[] stateBytes = new byte[12];
                stateBytes[0] = enabled ? (byte)0x02 : (byte)0x03;
                approvedKey.SetValue(item.Name, stateBytes, RegistryValueKind.Binary);
                return OperationResult<bool>.Ok(true);
            }, ct).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException)
        {
            return OperationResult<bool>.Fail("Administrator privileges required to modify LocalMachine startup items.", ErrorCodes.OsPermElevationRequired);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<bool>.Fail("Startup toggle cancelled.", ErrorCodes.OpCancelled);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("StartupEngine.SetStartupEnabledAsync", ex);
            return OperationResult<bool>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }

    private static void ReadRunHive(RegistryKey root, string scope, List<StartupItemInfo> items, CancellationToken ct)
    {
        try
        {
            using var runKey = root.OpenSubKey(RunSubKey, writable: false);
            if (runKey == null) return;

            using var approvedKey = root.OpenSubKey(ApprovedRunSubKey, writable: false);
            foreach (string name in runKey.GetValueNames())
            {
                ct.ThrowIfCancellationRequested();
                string cmd = runKey.GetValue(name)?.ToString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(cmd)) continue;

                bool isEnabled = true;
                if (approvedKey?.GetValue(name) is byte[] raw && raw.Length > 0)
                {
                    isEnabled = raw[0] != 0x03;
                }

                string impact = cmd.Contains("OneDrive", StringComparison.OrdinalIgnoreCase) ||
                                cmd.Contains("Teams", StringComparison.OrdinalIgnoreCase) ||
                                cmd.Contains("Steam", StringComparison.OrdinalIgnoreCase)
                    ? "High"
                    : "Medium";

                items.Add(new StartupItemInfo(name, cmd, scope, isEnabled, impact));
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            CrashLogger.LogException($"StartupEngine.ReadRunHive({scope})", ex);
        }
    }
}
