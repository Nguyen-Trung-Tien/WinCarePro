using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Database;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;
using WinCarePro.Services;

namespace WinCarePro.ViewModels;

/// <summary>
/// ViewModel managing system notifications and SQLite audit activity logs for NotificationPage.
/// </summary>
public class NotificationViewModel : ViewModelBase
{
    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    private int _totalNotificationsCount;
    public int TotalNotificationsCount
    {
        get => _totalNotificationsCount;
        set => SetProperty(ref _totalNotificationsCount, value);
    }

    private int _unreadCount;
    public int UnreadCount
    {
        get => _unreadCount;
        set => SetProperty(ref _unreadCount, value);
    }

    private int _todayOperationsCount;
    public int TodayOperationsCount
    {
        get => _todayOperationsCount;
        set => SetProperty(ref _todayOperationsCount, value);
    }

    private string _latestPulseText = "Just Now";
    public string LatestPulseText
    {
        get => _latestPulseText;
        set => SetProperty(ref _latestPulseText, value);
    }

    private string _latestModuleStatusText = "System Idle";
    public string LatestModuleStatusText
    {
        get => _latestModuleStatusText;
        set => SetProperty(ref _latestModuleStatusText, value);
    }

    private bool _isAlertsEmpty = true;
    public bool IsAlertsEmpty
    {
        get => _isAlertsEmpty;
        set => SetProperty(ref _isAlertsEmpty, value);
    }

    private bool _isLogsEmpty = true;
    public bool IsLogsEmpty
    {
        get => _isLogsEmpty;
        set => SetProperty(ref _isLogsEmpty, value);
    }

    public ObservableCollection<NotificationGroup> GroupedNotifications { get; } = new();
    public ObservableCollection<LogEntry> Logs { get; } = new();

    private System.Windows.Input.ICommand? _refreshCommand;
    public System.Windows.Input.ICommand RefreshCommand => _refreshCommand ??= new CommunityToolkit.Mvvm.Input.AsyncRelayCommand(() => LoadNotificationsAsync());

    private System.Windows.Input.ICommand? _resetFiltersCommand;
    public System.Windows.Input.ICommand ResetFiltersCommand => _resetFiltersCommand ??= new CommunityToolkit.Mvvm.Input.AsyncRelayCommand(() => LoadNotificationsAsync(null, "All"));

    public async Task<OperationResult<List<NotificationGroup>>> LoadNotificationsAsync(
        string? search = null,
        string? levelTag = "All",
        CancellationToken ct = default)
    {
        try
        {
            SetOperationState(OperationState.Running);
            IsBusy = true;
            IsLoading = true;
            ClearErrorState();

            var (groups, total, unread) = await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                var allNotifications = DbManager.GetRecentNotifications() ?? new List<NotificationItem>();
                int totalCount = allNotifications.Count;
                int unreadCount = allNotifications.Count(n => !n.IsRead);

                IEnumerable<NotificationItem> filtered = allNotifications;
                if (!string.IsNullOrWhiteSpace(search))
                {
                    string q = search.Trim();
                    filtered = filtered.Where(n =>
                        n.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        n.Message.Contains(q, StringComparison.OrdinalIgnoreCase));
                }

                if (!string.IsNullOrWhiteSpace(levelTag) && !levelTag.Equals("All", StringComparison.OrdinalIgnoreCase))
                {
                    filtered = filtered.Where(n => n.Level.Equals(levelTag, StringComparison.OrdinalIgnoreCase));
                }

                var grouped = filtered
                    .GroupBy(n => n.TimeAgoGroup)
                    .Select(g => new NotificationGroup(g.Key, g.ToList()))
                    .ToList();

                return (grouped, totalCount, unreadCount);
            }, ct);

            await RunOnUIActionAsync(() =>
            {
                TotalNotificationsCount = total;
                UnreadCount = unread;
                GroupedNotifications.Clear();
                foreach (var g in groups)
                {
                    GroupedNotifications.Add(g);
                }
                IsAlertsEmpty = groups.Count == 0;
                bool hasFilter = !string.IsNullOrWhiteSpace(search) ||
                                 (!string.IsNullOrWhiteSpace(levelTag) && !levelTag.Equals("All", StringComparison.OrdinalIgnoreCase));
                UpdateCollectionState(total, groups.Sum(g => g.Count), hasFilter);
            });

            SetOperationState(OperationState.Completed);
            return OperationResult<List<NotificationGroup>>.Ok(groups);
        }
        catch (OperationCanceledException)
        {
            SetOperationState(OperationState.Idle);
            return OperationResult<List<NotificationGroup>>.Fail("Notification load cancelled.");
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NotificationViewModel.LoadNotificationsAsync", ex);
            SetOperationState(OperationState.Failed);
            var failResult = OperationResult<List<NotificationGroup>>.Fail(ex.Message, ex, "DB_QUERY_FAILED");
            ApplyErrorResult(failResult);
            await RunOnUIActionAsync(() =>
            {
                GroupedNotifications.Clear();
                IsAlertsEmpty = true;
            });
            return failResult;
        }
        finally
        {
            IsBusy = false;
            IsLoading = false;
            SetOperationState(OperationState.Idle);
        }
    }

    public async Task<OperationResult<List<LogEntry>>> LoadLogsAsync(
        string? module = null,
        string? search = null,
        CancellationToken ct = default)
    {
        try
        {
            SetOperationState(OperationState.Running);
            IsBusy = true;

            var logs = await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                return DbManager.GetLogs(module, search) ?? new List<LogEntry>();
            }, ct);

            await RunOnUIActionAsync(() =>
            {
                Logs.Clear();
                foreach (var entry in logs)
                {
                    Logs.Add(entry);
                }

                if (logs.Count > 0)
                {
                    TodayOperationsCount = logs.Count(l => l.CreatedAt.Date == DateTime.Today);
                    var latest = logs.OrderByDescending(l => l.CreatedAt).FirstOrDefault();
                    if (latest != null)
                    {
                        LatestPulseText = latest.RelativeTimeAgo;
                        LatestModuleStatusText = $"{latest.Module} • {latest.Status}";
                    }
                }
                else
                {
                    TodayOperationsCount = 0;
                    LatestPulseText = "Just Now".T();
                    LatestModuleStatusText = "System Idle".T();
                }

                IsLogsEmpty = logs.Count == 0;
            });

            SetOperationState(OperationState.Completed);
            return OperationResult<List<LogEntry>>.Ok(logs);
        }
        catch (OperationCanceledException)
        {
            SetOperationState(OperationState.Idle);
            return OperationResult<List<LogEntry>>.Fail("Log load cancelled.");
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NotificationViewModel.LoadLogsAsync", ex);
            SetOperationState(OperationState.Failed);
            return OperationResult<List<LogEntry>>.Fail(ex.Message, ex);
        }
        finally
        {
            IsBusy = false;
            SetOperationState(OperationState.Idle);
        }
    }

    public async Task<OperationResult> DeleteNotificationAsync(
        int id,
        string? search = null,
        string? levelTag = "All",
        CancellationToken ct = default)
    {
        try
        {
            await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                DbManager.DeleteNotification(id);
            }, ct);

            await LoadNotificationsAsync(search, levelTag, ct);
            return OperationResult.Ok();
        }
        catch (OperationCanceledException)
        {
            return OperationResult.Fail("Cancelled");
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NotificationViewModel.DeleteNotificationAsync", ex);
            return OperationResult.Fail(ex.Message, ex);
        }
    }

    public async Task<OperationResult> MarkAllNotificationsAsReadAsync(
        string? search = null,
        string? levelTag = "All",
        CancellationToken ct = default)
    {
        try
        {
            await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                DbManager.MarkAllNotificationsAsRead();
            }, ct);

            await LoadNotificationsAsync(search, levelTag, ct);
            return OperationResult.Ok();
        }
        catch (OperationCanceledException)
        {
            return OperationResult.Fail("Cancelled");
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NotificationViewModel.MarkAllNotificationsAsReadAsync", ex);
            return OperationResult.Fail(ex.Message, ex);
        }
    }

    public async Task<OperationResult> ClearAllNotificationsAsync(CancellationToken ct = default)
    {
        try
        {
            await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                DbManager.ClearAllNotifications();
            }, ct);

            await LoadNotificationsAsync(ct: ct);
            return OperationResult.Ok();
        }
        catch (OperationCanceledException)
        {
            return OperationResult.Fail("Cancelled");
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NotificationViewModel.ClearAllNotificationsAsync", ex);
            return OperationResult.Fail(ex.Message, ex);
        }
    }

    public async Task<OperationResult<int>> CleanupOldLogsAsync(int retentionDays = 0, CancellationToken ct = default)
    {
        try
        {
            int removed = await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                return DbManager.CleanupOldLogs(retentionDays);
            }, ct);

            await LoadLogsAsync(ct: ct);
            return OperationResult<int>.Ok(removed);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<int>.Fail("Cancelled");
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("NotificationViewModel.CleanupOldLogsAsync", ex);
            return OperationResult<int>.Fail(ex.Message, ex);
        }
    }
}
