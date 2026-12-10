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
    double? TemperatureCelsius,
    bool IsSensorSupported = false,
    string? SensorStatusReason = null)
{
    public string TemperatureDisplay =>
        IsSensorSupported && TemperatureCelsius.HasValue
            ? $"{TemperatureCelsius.Value:F0} °C"
            : WinCarePro.Services.TranslationManager.Instance.GetString("Smart_SensorUnsupported");
}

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
                var driveIndices = new List<string>();

                using var searcher = new ManagementObjectSearcher("SELECT Index, Model, InterfaceType, Size, Status FROM Win32_DiskDrive");
                foreach (ManagementObject obj in searcher.Get())
                {
                    ct.ThrowIfCancellationRequested();
                    string model = obj["Model"]?.ToString() ?? "Unknown Drive";
                    string iface = obj["InterfaceType"]?.ToString() ?? "NVMe/SATA";
                    long size = long.TryParse(obj["Size"]?.ToString(), out long s) ? s : 0;
                    string status = obj["Status"]?.ToString() ?? "OK";
                    string indexStr = obj["Index"]?.ToString() ?? string.Empty;

                    drives.Add(new SmartDriveInfo(
                        model,
                        iface,
                        size,
                        status,
                        PredictFailure: false,
                        TemperatureCelsius: null,
                        IsSensorSupported: false,
                        SensorStatusReason: ErrorCodes.SmartUnsupported));
                    driveIndices.Add(indexStr);
                }

                // Best-effort StorageReliabilityCounter (Windows 8+/10/11 NVMe & SATA)
                try
                {
                    using var relSearcher = new ManagementObjectSearcher(
                        @"root\Microsoft\Windows\Storage",
                        "SELECT DeviceId, Temperature FROM MSFT_StorageReliabilityCounter");
                    foreach (ManagementObject relObj in relSearcher.Get())
                    {
                        ct.ThrowIfCancellationRequested();
                        string? devId = relObj["DeviceId"]?.ToString();
                        if (relObj["Temperature"] != null &&
                            double.TryParse(relObj["Temperature"].ToString(), out double temp) &&
                            temp > 0 && temp < 150)
                        {
                            int matchIdx = !string.IsNullOrEmpty(devId) ? driveIndices.IndexOf(devId) : -1;
                            if (matchIdx >= 0 && matchIdx < drives.Count)
                            {
                                drives[matchIdx] = drives[matchIdx] with
                                {
                                    TemperatureCelsius = temp,
                                    IsSensorSupported = true,
                                    SensorStatusReason = null
                                };
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
                {
                    // StorageReliabilityCounter not supported on this controller/OS or requires elevation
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
                        var d = drives[idx];
                        if (predict)
                        {
                            drives[idx] = d with { PredictFailure = true, Status = "Warning", IsSensorSupported = true, SensorStatusReason = null };
                        }
                        else if (!d.IsSensorSupported)
                        {
                            drives[idx] = d with { IsSensorSupported = true, SensorStatusReason = null };
                        }
                        idx++;
                    }
                }
                catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
                {
                    // WMI root\WMI S.M.A.R.T namespace may require Administrator privileges or be unsupported on NVMe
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
