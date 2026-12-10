using System;

namespace WinCarePro.Core.Helpers;

/// <summary>
/// Throttles high-frequency progress updates (default 120ms, ~8 Hz) to prevent
/// DispatcherQueue flooding and keep the UI thread free for 60/120 FPS rendering.
/// Terminal values (&lt;= 0 or &gt;= 100) always pass through immediately.
/// </summary>
public sealed class ProgressThrottle
{
    private readonly long _minIntervalMs;
    private long _lastTickMs = long.MinValue;
    private int _lastPercent = -1;

    public ProgressThrottle(int minIntervalMs = 120)
    {
        _minIntervalMs = Math.Max(16, minIntervalMs);
    }

    public bool ShouldDispatch(int percent, long? nowMs = null)
    {
        long tick = nowMs ?? Environment.TickCount64;
        if (percent <= 0 || percent >= 100)
        {
            if (percent == _lastPercent && tick - _lastTickMs < _minIntervalMs)
            {
                return false;
            }
            _lastTickMs = tick;
            _lastPercent = percent;
            return true;
        }

        if (percent == _lastPercent)
        {
            return false;
        }

        if (_lastTickMs == long.MinValue || tick - _lastTickMs >= _minIntervalMs)
        {
            _lastTickMs = tick;
            _lastPercent = percent;
            return true;
        }

        return false;
    }

    public void Reset()
    {
        _lastTickMs = long.MinValue;
        _lastPercent = -1;
    }
}
