using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;

namespace WinCarePro.Core.Interfaces;

/// <summary>
/// Progress snapshot emitted by <see cref="IBackgroundTaskRunner"/>.
/// </summary>
public sealed record BackgroundTaskProgress(int Completed, int Total, string? CurrentItem = null)
{
    public double Percentage => Total <= 0 ? 0.0 : Math.Clamp((double)Completed / Total * 100.0, 0.0, 100.0);
}

/// <summary>
/// Bounded-concurrency background worker runner supporting cooperative cancellation,
/// progress reporting, and CorrelationId logging scopes without blocking the UI thread.
/// </summary>
public interface IBackgroundTaskRunner : IDisposable
{
    int MaxConcurrency { get; }
    int ActiveCount { get; }

    Task<OperationResult<T>> RunAsync<T>(
        Func<CancellationToken, Task<T>> work,
        string? correlationId = null,
        CancellationToken ct = default);

    Task<OperationResult<IReadOnlyList<TResult>>> RunBatchAsync<TItem, TResult>(
        IReadOnlyList<TItem> items,
        Func<TItem, CancellationToken, Task<TResult>> worker,
        IProgress<BackgroundTaskProgress>? progress = null,
        Func<TItem, string?>? itemLabelSelector = null,
        string? correlationId = null,
        CancellationToken ct = default,
        TimeSpan? progressThrottleInterval = null);
}
