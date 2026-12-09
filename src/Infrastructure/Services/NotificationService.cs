using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using WinCarePro.Services.Contracts;

namespace WinCarePro.Services.Implementations;

public partial class NotificationService : INotificationService
{
    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool MessageBeep(uint uType);

    private class QueuedNotification
    {
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        public NotificationSeverity Severity { get; set; }
        public List<NotificationAction>? Actions { get; set; }
        public int RepeatCount { get; set; } = 1;
    }

    private readonly Queue<QueuedNotification> _queue = new();
    private readonly List<Components.ToastNotification> _activeToasts = new();
    private readonly Stack<Components.ToastNotification> _toastPool = new();
    private readonly object _queueLock = new();
    
    private DateTime _lastToastShownTime = DateTime.MinValue;
    private bool _isProcessingQueue = false;

    // For backwards compatibility and INotificationService compliance
    public void ShowToast(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, List<NotificationAction>? actions = null)
    {
        EnqueueNotification(title, message, severity, actions, saveToDb: true);
    }

    // Older signature implementation
    public void ShowToast(string title, string message, NotificationSeverity severity = NotificationSeverity.Info)
    {
        ShowToast(title, message, severity, null);
    }

    public void ShowInAppAlert(string title, string message, NotificationSeverity severity = NotificationSeverity.Info)
    {
        ShowToast(title, message, severity);
    }

    // Severity Helpers
    public void ShowInfo(string message, List<NotificationAction>? actions = null) => ShowInfo("Info", message, actions);
    public void ShowInfo(string title, string message, List<NotificationAction>? actions = null) => EnqueueNotification(title, message, NotificationSeverity.Info, actions, saveToDb: true);

    public void ShowSuccess(string message, List<NotificationAction>? actions = null) => ShowSuccess("Success", message, actions);
    public void ShowSuccess(string title, string message, List<NotificationAction>? actions = null) => EnqueueNotification(title, message, NotificationSeverity.Success, actions, saveToDb: true);

    public void ShowWarning(string message, List<NotificationAction>? actions = null) => ShowWarning("Warning", message, actions);
    public void ShowWarning(string title, string message, List<NotificationAction>? actions = null) => EnqueueNotification(title, message, NotificationSeverity.Warning, actions, saveToDb: true);

    public void ShowError(string message, List<NotificationAction>? actions = null) => ShowError("Error", message, actions);
    public void ShowError(string title, string message, List<NotificationAction>? actions = null) => EnqueueNotification(title, message, NotificationSeverity.Error, actions, saveToDb: true);

    public void ShowCritical(string message, List<NotificationAction>? actions = null) => ShowCritical("Critical Alert", message, actions);
    public void ShowCritical(string title, string message, List<NotificationAction>? actions = null) => EnqueueNotification(title, message, NotificationSeverity.Critical, actions, saveToDb: true);

    // Queue and Lifecyle manager
    public void EnqueueNotification(string title, string message, NotificationSeverity severity, List<NotificationAction>? actions = null, bool saveToDb = true)
    {
        string dbSeverity = severity switch
        {
            NotificationSeverity.Warning => "Warning",
            NotificationSeverity.Error => "Error",
            NotificationSeverity.Success => "Success",
            NotificationSeverity.Critical => "Critical",
            _ => "Info"
        };

        if (saveToDb)
        {
            try
            {
                Database.DbManager.AddNotification(title, message, dbSeverity, showToast: false);
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("NotificationService.EnqueueNotification.Db", ex);
            }
        }

        // Check user settings for notifications filtering
        if (!ShouldShowNotification(title, message, dbSeverity))
        {
            return;
        }

        var dispatcher = App.MainDispatcherQueue;
        if (dispatcher == null) return;

        dispatcher.TryEnqueue(() =>
        {
            lock (_queueLock)
            {
                // Check if duplicate grouping is possible in active toasts
                var activeDup = _activeToasts.FirstOrDefault(t => 
                    t.TitleText.Equals(title, StringComparison.OrdinalIgnoreCase) && 
                    t.SeverityText.Equals(dbSeverity, StringComparison.OrdinalIgnoreCase));
                
                if (activeDup != null)
                {
                    int currentCount = activeDup.CurrentRepeatCount + 1;
                    activeDup.Update(title, message, dbSeverity, actions, currentCount);
                    
                    ResetDismissTimer(activeDup);
                    return;
                }

                // Check if duplicate grouping is possible in queue
                var queuedDup = _queue.FirstOrDefault(q => 
                    q.Title.Equals(title, StringComparison.OrdinalIgnoreCase) && 
                    q.Severity == severity);

                if (queuedDup != null)
                {
                    queuedDup.RepeatCount++;
                    queuedDup.Message = message; 
                    queuedDup.Actions = actions;
                    return;
                }

                // Add to FIFO Queue
                var notification = new QueuedNotification
                {
                    Title = title,
                    Message = message,
                    Severity = severity,
                    Actions = actions
                };

                _queue.Enqueue(notification);
            }

            ProcessQueue();
        });
    }

    public void ClearAllNotifications()
    {
        var dispatcher = App.MainDispatcherQueue;
        if (dispatcher == null) return;

        dispatcher.TryEnqueue(() =>
        {
            lock (_queueLock)
            {
                _queue.Clear();
                
                var activeList = _activeToasts.ToList();
                foreach (var toast in activeList)
                {
                    DismissToastImmediate(toast);
                }
            }
        });
    }

    private bool ShouldShowNotification(string title, string message, string dbSeverity)
    {
        try
        {
            var settings = WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings;
            if (!settings.ShowNotifications)
            {
                return false;
            }
            
            // Specific filter conditions
            if (dbSeverity.Equals("Warning", StringComparison.OrdinalIgnoreCase))
            {
                if (title.Contains("Update") && !settings.ShowUpdateNotifications)
                    return false;
                else if (!settings.NotifyOnLowHealth)
                    return false;
            }
            else if (dbSeverity.Equals("Info", StringComparison.OrdinalIgnoreCase))
            {
                if (!settings.NotifyOnMaintenance)
                    return false;
            }
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("NotificationService.ShouldShowNotification", ex);
        }
        return true;
    }

    private void ProcessQueue()
    {
        var dispatcher = App.MainDispatcherQueue;
        if (dispatcher == null || _isProcessingQueue) return;

        lock (_queueLock)
        {
            if (_queue.Count == 0) return;

            // Limit maximum visible toasts to 3
            if (_activeToasts.Count >= 3)
            {
                // Critical alert bypass: Dismiss oldest non-critical active toast
                var firstInQueue = _queue.Peek();
                if (firstInQueue.Severity == NotificationSeverity.Critical)
                {
                    var oldestNonCritical = _activeToasts.FirstOrDefault(t => !t.SeverityText.Equals("Critical", StringComparison.OrdinalIgnoreCase));
                    if (oldestNonCritical != null)
                    {
                        DismissToastImmediate(oldestNonCritical);
                    }
                    else
                    {
                        return; // All 3 visible are critical, must wait.
                    }
                }
                else
                {
                    return; // Max capacity, wait.
                }
            }

            // Rate Limit check (min 800ms between appearances, except critical)
            var nextNotification = _queue.Peek();
            double elapsed = (DateTime.Now - _lastToastShownTime).TotalMilliseconds;
            
            if (nextNotification.Severity == NotificationSeverity.Critical || elapsed >= 800)
            {
                _queue.Dequeue();
                _lastToastShownTime = DateTime.Now;
                ShowToastUI(nextNotification);
            }
            else
            {
                // Wait remaining time and retry processing
                _isProcessingQueue = true;
                int delayMs = 800 - (int)elapsed;
                Task.Delay(delayMs).ContinueWith(_ => 
                {
                    _isProcessingQueue = false;
                    dispatcher.TryEnqueue(() => ProcessQueue());
                });
            }
        }
    }

    private void ShowToastUI(QueuedNotification item)
    {
        var win = App.MainWindowInstance;
        if (win == null) return;

        // Redirect to system tray if app is minimized/running in background
        if (win.AppWindow == null || !win.AppWindow.IsVisible)
        {
            int flags = item.Severity switch
            {
                NotificationSeverity.Warning => 2, // NIIF_WARNING
                NotificationSeverity.Error => 3,   // NIIF_ERROR
                NotificationSeverity.Critical => 3,// NIIF_ERROR
                NotificationSeverity.Success => 1, // NIIF_INFO
                _ => 1                             // NIIF_INFO
            };
            win.ShowTrayNotification(item.Title, item.Message, flags);
            return;
        }

        if (win.ToastStackContainer == null) return;

        // Check if sound settings are enabled
        bool playSound = WinCarePro.Services.Implementations.SettingsService.Instance.CurrentSettings.NotificationSound;

        if (playSound)
        {
            try 
            {
                MessageBeep(0);
            } 
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or DllNotFoundException or EntryPointNotFoundException)
            {
                // System notification sound unavailable in headless or muted environments
            }
        }

        string severityStr = item.Severity switch
        {
            NotificationSeverity.Warning => "Warning",
            NotificationSeverity.Error => "Error",
            NotificationSeverity.Success => "Success",
            NotificationSeverity.Critical => "Critical",
            _ => "Info"
        };

        // Object Pooling: Get from pool or create new
        Components.ToastNotification toast;
        lock (_toastPool)
        {
            if (_toastPool.Count > 0)
            {
                toast = _toastPool.Pop();
            }
            else
            {
                toast = new Components.ToastNotification();
            }
        }

        toast.Update(item.Title, item.Message, severityStr, item.Actions, item.RepeatCount);
        
        toast.DismissRequested = (t) => DismissToast(t);

        win.ToastStackContainer.Children.Add(toast);
        _activeToasts.Add(toast);

        toast.AnimateIn();

        // Setup auto-dismiss timeout (6 seconds)
        var tokenSource = new System.Threading.CancellationTokenSource();
        toast.Tag = tokenSource;

        Task.Delay(6000, tokenSource.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled)
            {
                App.MainDispatcherQueue?.TryEnqueue(() => DismissToast(toast));
            }
        });
    }

    private void ResetDismissTimer(Components.ToastNotification toast)
    {
        if (toast.Tag is System.Threading.CancellationTokenSource cts)
        {
            try { cts.Cancel(); cts.Dispose(); }
            catch (ObjectDisposedException) { /* Timer CTS already disposed */ }
        }

        var newCts = new System.Threading.CancellationTokenSource();
        toast.Tag = newCts;

        Task.Delay(6000, newCts.Token).ContinueWith(t =>
        {
            if (!t.IsCanceled)
            {
                App.MainDispatcherQueue?.TryEnqueue(() => DismissToast(toast));
            }
        });
    }

    public void DismissToast(Components.ToastNotification toast)
    {
        if (toast == null) return;
        
        lock (_queueLock)
        {
            if (!_activeToasts.Contains(toast)) return;
            _activeToasts.Remove(toast);
        }

        if (toast.Tag is System.Threading.CancellationTokenSource cts)
        {
            try { cts.Cancel(); cts.Dispose(); }
            catch (ObjectDisposedException) { /* Timer CTS already disposed */ }
            toast.Tag = null;
        }

        toast.AnimateOut(() =>
        {
            var win = App.MainWindowInstance;
            if (win != null && win.ToastStackContainer != null)
            {
                win.ToastStackContainer.Children.Remove(toast);
            }

            toast.Reset();
            lock (_toastPool)
            {
                _toastPool.Push(toast);
            }

            ProcessQueue();
        });
    }

    private void DismissToastImmediate(Components.ToastNotification toast)
    {
        if (toast == null) return;

        lock (_queueLock)
        {
            _activeToasts.Remove(toast);
        }

        if (toast.Tag is System.Threading.CancellationTokenSource cts)
        {
            try { cts.Cancel(); cts.Dispose(); }
            catch (ObjectDisposedException) { /* Timer CTS already disposed */ }
            toast.Tag = null;
        }

        var win = App.MainWindowInstance;
        if (win != null && win.ToastStackContainer != null)
        {
            win.ToastStackContainer.Children.Remove(toast);
        }

        toast.Reset();
        lock (_toastPool)
        {
            _toastPool.Push(toast);
        }
    }

    public static void AddNotificationRecord(string title, string message, string level = "Info", bool showToast = true)
        => Database.DbManager.AddNotification(title, message, level, showToast);

    public static void MarkAllNotificationsAsRead()
        => Database.DbManager.MarkAllNotificationsAsRead();

    public static int GetUnreadNotificationsCount()
        => Database.DbManager.GetUnreadNotificationsCount();

    public static void SubscribeNotifications(Action<Models.NotificationItem> onAdded, Action onChanged)
    {
        Database.DbManager.OnNotificationAdded += onAdded;
        Database.DbManager.OnNotificationsChanged += onChanged;
    }

    public static void UnsubscribeNotifications(Action<Models.NotificationItem> onAdded, Action onChanged)
    {
        Database.DbManager.OnNotificationAdded -= onAdded;
        Database.DbManager.OnNotificationsChanged -= onChanged;
    }
}

