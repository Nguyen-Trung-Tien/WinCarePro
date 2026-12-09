using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Services.Implementations;

namespace WinCarePro.Engines;

public sealed record ServiceEntryInfo(
    string ServiceName,
    string DisplayName,
    string Status,
    bool IsProtected);

public sealed class ServicesEngine
{
    private readonly ServiceSafetyService _safetyService;

    public ServicesEngine(ServiceSafetyService safetyService)
    {
        _safetyService = safetyService;
    }

    public async Task<OperationResult<IReadOnlyList<ServiceEntryInfo>>> GetServicesAsync(CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            return await Task.Run(() =>
            {
                var list = new List<ServiceEntryInfo>();
                foreach (var sc in ServiceController.GetServices())
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        bool isProtected = _safetyService.IsProtectedService(sc.ServiceName);
                        list.Add(new ServiceEntryInfo(sc.ServiceName, sc.DisplayName, sc.Status.ToString(), isProtected));
                    }
                    finally
                    {
                        sc.Dispose();
                    }
                }

                return OperationResult<IReadOnlyList<ServiceEntryInfo>>.Ok(
                    list.OrderBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase).ToList());
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<IReadOnlyList<ServiceEntryInfo>>.Fail("Service enumeration cancelled.", ErrorCodes.OpCancelled);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("ServicesEngine.GetServicesAsync", ex);
            return OperationResult<IReadOnlyList<ServiceEntryInfo>>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }

    public async Task<OperationResult<bool>> SetServiceRunningAsync(string serviceName, bool start, CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(serviceName))
            {
                return OperationResult<bool>.Fail("Service name is required.", ErrorCodes.ValidationInvalidInput);
            }

            if (!start && _safetyService.IsProtectedService(serviceName))
            {
                return OperationResult<bool>.Fail(
                    $"Service '{serviceName}' is a protected Windows core service and cannot be stopped.",
                    ErrorCodes.SvcProtected,
                    ErrorCodes.ToI18nKey(ErrorCodes.SvcProtected));
            }

            return await Task.Run(() =>
            {
                using var sc = new ServiceController(serviceName);
                if (start && sc.Status != ServiceControllerStatus.Running)
                {
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15));
                }
                else if (!start && sc.Status == ServiceControllerStatus.Running && sc.CanStop)
                {
                    sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                }

                return OperationResult<bool>.Ok(true);
            }, ct).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            CrashLogger.LogException("ServicesEngine.SetServiceRunningAsync", ex);
            return OperationResult<bool>.Fail(ex.Message, ErrorCodes.OsPermElevationRequired);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<bool>.Fail("Service operation cancelled.", ErrorCodes.OpCancelled);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("ServicesEngine.SetServiceRunningAsync", ex);
            return OperationResult<bool>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }
}
