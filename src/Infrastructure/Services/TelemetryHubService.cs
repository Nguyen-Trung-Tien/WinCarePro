using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using WinCarePro.Core.Interop;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Infrastructure.Services;

public sealed record TelemetrySnapshot(
    double CpuPercent,
    double RamPercent,
    double DiskPercent,
    DateTime Timestamp);

/// <summary>
/// Single unified telemetry polling source for Dashboard and Desktop HUD Widget.
/// Automatically throttles polling cadence when the main window is inactive or hidden in System Tray.
/// </summary>
public sealed class TelemetryHubService : IDisposable
{
    private const int ActiveIntervalMs = 1000;
    private const int InactiveIntervalMs = 5000;

    private readonly object _lock = new();
    private Timer? _timer;
    private bool _isWindowActive = true;
    private bool _isTrayHidden;
    private bool _isHudVisible;
    private bool _isDashboardActive = true;
    private bool _disposed;
    private int _polling;

    private ulong _prevIdleTime;
    private ulong _prevKernelTime;
    private ulong _prevUserTime;
    private bool _hasCpuBaseline;

    public TelemetrySnapshot LatestSnapshot { get; private set; } = new(0, 0, 0, DateTime.MinValue);

    public int CurrentIntervalMs
    {
        get
        {
            lock (_lock)
            {
                if ((_isTrayHidden || !_isDashboardActive) && !_isHudVisible) return Timeout.Infinite;
                return (_isWindowActive || _isHudVisible) ? ActiveIntervalMs : InactiveIntervalMs;
            }
        }
    }

    public event Action<TelemetrySnapshot>? SnapshotUpdated;

    public TelemetryHubService()
    {
        _timer = new Timer(OnTimerTick, null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        UpdateTimerCadence();
    }

    public void SetWindowActive(bool isActive)
    {
        lock (_lock)
        {
            if (_isWindowActive == isActive) return;
            _isWindowActive = isActive;
        }
        UpdateTimerCadence();
    }

    public void SetTrayHidden(bool isHidden)
    {
        lock (_lock)
        {
            if (_isTrayHidden == isHidden) return;
            _isTrayHidden = isHidden;
        }
        UpdateTimerCadence();
    }

    public void SetHudVisible(bool isVisible)
    {
        lock (_lock)
        {
            if (_isHudVisible == isVisible) return;
            _isHudVisible = isVisible;
        }
        UpdateTimerCadence();
    }

    public void SetDashboardActive(bool isActive)
    {
        lock (_lock)
        {
            if (_isDashboardActive == isActive) return;
            _isDashboardActive = isActive;
        }
        UpdateTimerCadence();
    }

    public TelemetrySnapshot PollNow()
    {
        var snapshot = SampleTelemetry();
        LatestSnapshot = snapshot;
        SnapshotUpdated?.Invoke(snapshot);
        return snapshot;
    }

    private void UpdateTimerCadence()
    {
        lock (_lock)
        {
            if (_disposed || _timer == null) return;
            int interval = ((_isTrayHidden || !_isDashboardActive) && !_isHudVisible)
                ? Timeout.Infinite
                : ((_isWindowActive || _isHudVisible) ? ActiveIntervalMs : InactiveIntervalMs);

            if (interval == Timeout.Infinite)
            {
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
            }
            else
            {
                _timer.Change(0, interval);
            }
        }
    }

    private void OnTimerTick(object? state)
    {
        if (_disposed || Interlocked.CompareExchange(ref _polling, 1, 0) != 0) return;
        try
        {
            var snapshot = SampleTelemetry();
            LatestSnapshot = snapshot;
            SnapshotUpdated?.Invoke(snapshot);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("TelemetryHubService.OnTimerTick", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _polling, 0);
        }
    }

    private TelemetrySnapshot SampleTelemetry()
    {
        double cpu = SampleCpuPercent();
        double ram = SampleRamPercent();
        double disk = SampleSystemDrivePercent();
        return new TelemetrySnapshot(Math.Round(cpu, 1), Math.Round(ram, 1), Math.Round(disk, 1), DateTime.UtcNow);
    }

    private double SampleCpuPercent()
    {
        try
        {
            if (!NativeApi.GetSystemTimes(out var idle, out var kernel, out var user)) return LatestSnapshot.CpuPercent;
            ulong idleVal = idle.ToUInt64();
            ulong kernelVal = kernel.ToUInt64();
            ulong userVal = user.ToUInt64();

            if (!_hasCpuBaseline)
            {
                _prevIdleTime = idleVal;
                _prevKernelTime = kernelVal;
                _prevUserTime = userVal;
                _hasCpuBaseline = true;
                return 0;
            }

            ulong idleDiff = idleVal - _prevIdleTime;
            ulong totalDiff = (kernelVal - _prevKernelTime) + (userVal - _prevUserTime);

            _prevIdleTime = idleVal;
            _prevKernelTime = kernelVal;
            _prevUserTime = userVal;

            if (totalDiff <= 0) return 0;
            double cpu = (1.0 - (double)idleDiff / totalDiff) * 100.0;
            return Math.Clamp(cpu, 0.0, 100.0);
        }
        catch
        {
            return 0;
        }
    }

    private static double SampleRamPercent()
    {
        try
        {
            var mem = new NativeApi.MEMORYSTATUSEX();
            mem.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeApi.MEMORYSTATUSEX>();
            if (NativeApi.GlobalMemoryStatusEx(ref mem))
            {
                return Math.Clamp(mem.dwMemoryLoad, 0, 100);
            }
        }
        catch
        {
            // Fallback below
        }
        return 0;
    }

    private static double SampleSystemDrivePercent()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            if (drive.IsReady && drive.TotalSize > 0)
            {
                double used = drive.TotalSize - drive.AvailableFreeSpace;
                return Math.Clamp((used / drive.TotalSize) * 100.0, 0.0, 100.0);
            }
        }
        catch
        {
            // Ignore drive access errors
        }
        return 0;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }
    }
}
