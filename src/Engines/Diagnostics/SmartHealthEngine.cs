using System;
using System.Collections.Generic;
using System.Management;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Engines;

public sealed record SmartDriveInfo(
    string Model,
    string InterfaceType,
    long SizeBytes,
    string Status,
    bool PredictFailure,
    double TemperatureCelsius);

public sealed class SmartHealthEngine
{
    public async Task<OperationResult<IReadOnlyList<SmartDriveInfo>>> InspectDrivesAsync(CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            return await Task.Run(() =>
            {
                var drives = new List<SmartDriveInfo>();
                using var searcher = new ManagementObjectSearcher("SELECT Model, InterfaceType, Size, Status FROM Win32_DiskDrive");
                foreach (ManagementObject obj in searcher.Get())
                {
                    ct.ThrowIfCancellationRequested();
                    string model = obj["Model"]?.ToString() ?? "Unknown Drive";
                    string iface = obj["InterfaceType"]?.ToString() ?? "NVMe/SATA";
                    long size = long.TryParse(obj["Size"]?.ToString(), out long s) ? s : 0;
                    string status = obj["Status"]?.ToString() ?? "OK";

                    drives.Add(new SmartDriveInfo(model, iface, size, status, PredictFailure: false, TemperatureCelsius: 0));
                }

                // Best-effort S.M.A.R.T PredictFailure check (requires elevation on some controllers)
                try
                {
                    using var smartSearcher = new ManagementObjectSearcher(@"root\WMI", "SELECT PredictFailure FROM MSStorageDriver_FailurePredictStatus");
                    int idx = 0;
                    foreach (ManagementObject smartObj in smartSearcher.Get())
                    {
                        ct.ThrowIfCancellationRequested();
                        if (idx >= drives.Count) break;
                        bool predict = smartObj["PredictFailure"] is bool b && b;
                        if (predict)
                        {
                            var d = drives[idx];
                            drives[idx] = d with { PredictFailure = true, Status = "Warning" };
                        }
                        idx++;
                    }
                }
                catch
                {
                    // WMI root\WMI S.M.A.R.T namespace may require Administrator privileges
                }

                return OperationResult<IReadOnlyList<SmartDriveInfo>>.Ok(drives);
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<IReadOnlyList<SmartDriveInfo>>.Fail("S.M.A.R.T inspection cancelled.", ErrorCodes.OpCancelled);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("SmartHealthEngine.InspectDrivesAsync", ex);
            return OperationResult<IReadOnlyList<SmartDriveInfo>>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }
}
