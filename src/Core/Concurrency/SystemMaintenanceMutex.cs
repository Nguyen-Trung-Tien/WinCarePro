using System;
using System.Threading;
using System.Threading.Tasks;

namespace WinCarePro.Core.Concurrency;

/// <summary>
/// Global single-writer mutex coordinating heavy system maintenance operations
/// (JunkCleaner, AppUninstaller, SFC/DISM/WinSxS) to prevent OS/file lock conflicts.
/// </summary>
public sealed class SystemMaintenanceMutex
{
    public static SystemMaintenanceMutex Instance { get; } = new();

    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private string? _activeOperation;

    public bool IsBusy => _semaphore.CurrentCount == 0;
    public string? ActiveOperation => _activeOperation;

    public async Task<MaintenanceLease?> TryAcquireAsync(string operationName, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        bool acquired = await _semaphore.WaitAsync(0, ct).ConfigureAwait(false);
        if (!acquired)
        {
            return null;
        }

        _activeOperation = operationName;
        return new MaintenanceLease(this);
    }

    private void Release()
    {
        _activeOperation = null;
        _semaphore.Release();
    }

    public sealed class MaintenanceLease : IDisposable
    {
        private SystemMaintenanceMutex? _owner;

        internal MaintenanceLease(SystemMaintenanceMutex owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            owner?.Release();
        }
    }
}
