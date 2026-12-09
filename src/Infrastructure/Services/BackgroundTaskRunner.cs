using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Interfaces;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Infrastructure.Services;

/// <summary>
/// In-process bounded-concurrency task runner using <see cref="SemaphoreSlim"/>.
/// Guarantees clean semaphore release, <see cref="CrashLogger"/> correlation scoping,
/// and cooperative <see cref="CancellationToken"/> cancellation without handle leaks.
/// </summary>
public sealed class BackgroundTaskRunner : IBackgroundTaskRunner
{
    private readonly SemaphoreSlim _concurrencyGate;
    private int _activeCount;
    private int _disposed;

    public int MaxConcurrency { get; }
    public int ActiveCount => Volatile.Read(ref _activeCount);

    public BackgroundTaskRunner(int maxConcurrency = 4)
    {
        if (maxConcurrency < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxConcurrency), "MaxConcurrency must be at least 1.");
        }

        MaxConcurrency = maxConcurrency;
        _concurrencyGate = new SemaphoreSlim(maxConcurrency, maxConcurrency);
    }

    public async Task<OperationResult<T>> RunAsync<T>(
        Func<CancellationToken, Task<T>> work,
        string? correlationId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        string cid = string.IsNullOrWhiteSpace(correlationId)
            ? Guid.NewGuid().ToString("N")[..12]
            : correlationId.Trim();

        using var scope = CrashLogger.BeginScope(cid);
        var sw = Stopwatch.StartNew();
        bool acquired = false;

        try
        {
            ct.ThrowIfCancellationRequested();
            await _concurrencyGate.WaitAsync(ct).ConfigureAwait(false);
            acquired = true;
            Interlocked.Increment(ref _activeCount);

            ct.ThrowIfCancellationRequested();
            T value = await work(ct).ConfigureAwait(false);
            sw.Stop();
            return OperationResult<T>.Ok(value, duration: sw.Elapsed);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return OperationResult<T>.CancelledResult(duration: sw.Elapsed);
        }
        catch (Exception ex)
        {
            sw.Stop();
            CrashLogger.LogException("BackgroundTaskRunner.RunAsync", ex);
            return OperationResult<T>.FailCode(ErrorCodes.InternalUnexpected, ex.Message, ex, sw.Elapsed);
        }
        finally
        {
            if (acquired)
            {
                Interlocked.Decrement(ref _activeCount);
                _concurrencyGate.Release();
            }
        }
    }

    public async Task<OperationResult<IReadOnlyList<TResult>>> RunBatchAsync<TItem, TResult>(
        IReadOnlyList<TItem> items,
        Func<TItem, CancellationToken, Task<TResult>> worker,
        IProgress<BackgroundTaskProgress>? progress = null,
        Func<TItem, string?>? itemLabelSelector = null,
        string? correlationId = null,
        CancellationToken ct = default,
        TimeSpan? progressThrottleInterval = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(worker);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        string cid = string.IsNullOrWhiteSpace(correlationId)
            ? Guid.NewGuid().ToString("N")[..12]
            : correlationId.Trim();

        using var scope = CrashLogger.BeginScope(cid);
        var sw = Stopwatch.StartNew();

        if (items.Count == 0)
        {
            progress?.Report(new BackgroundTaskProgress(0, 0));
            return OperationResult<IReadOnlyList<TResult>>.Ok(Array.Empty<TResult>(), duration: sw.Elapsed);
        }

        var results = new TResult[items.Count];
        int completed = 0;
        TimeSpan throttle = progressThrottleInterval ?? TimeSpan.FromMilliseconds(50);
        long minIntervalTicks = throttle <= TimeSpan.Zero
            ? 0
            : (long)(throttle.TotalSeconds * Stopwatch.Frequency);
        long lastReportTicks = 0;

        try
        {
            var tasks = new Task[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                TItem item = items[index];
                tasks[index] = Task.Run(async () =>
                {
                    ct.ThrowIfCancellationRequested();
                    bool acquired = false;
                    try
                    {
                        await _concurrencyGate.WaitAsync(ct).ConfigureAwait(false);
                        acquired = true;
                        Interlocked.Increment(ref _activeCount);

                        ct.ThrowIfCancellationRequested();
                        results[index] = await worker(item, ct).ConfigureAwait(false);

                        int done = Interlocked.Increment(ref completed);
                        if (progress != null)
                        {
                            bool shouldReport = done == items.Count || minIntervalTicks == 0;
                            if (!shouldReport)
                            {
                                long nowTicks = Stopwatch.GetTimestamp();
                                long prevTicks = Volatile.Read(ref lastReportTicks);
                                if (nowTicks - prevTicks >= minIntervalTicks &&
                                    Interlocked.CompareExchange(ref lastReportTicks, nowTicks, prevTicks) == prevTicks)
                                {
                                    shouldReport = true;
                                }
                            }

                            if (shouldReport)
                            {
                                string? label = itemLabelSelector?.Invoke(item);
                                progress.Report(new BackgroundTaskProgress(done, items.Count, label));
                            }
                        }
                    }
                    finally
                    {
                        if (acquired)
                        {
                            Interlocked.Decrement(ref _activeCount);
                            _concurrencyGate.Release();
                        }
                    }
                }, ct);
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
            sw.Stop();
            return OperationResult<IReadOnlyList<TResult>>.Ok(results, duration: sw.Elapsed);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return OperationResult<IReadOnlyList<TResult>>.CancelledResult(duration: sw.Elapsed);
        }
        catch (Exception ex)
        {
            sw.Stop();
            CrashLogger.LogException("BackgroundTaskRunner.RunBatchAsync", ex);
            return OperationResult<IReadOnlyList<TResult>>.FailCode(ErrorCodes.InternalUnexpected, ex.Message, ex, sw.Elapsed);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _concurrencyGate.Dispose();
        }
    }
}
