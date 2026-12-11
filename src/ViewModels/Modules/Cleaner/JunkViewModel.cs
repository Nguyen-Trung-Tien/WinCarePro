using System;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using WinCarePro.Core.Helpers;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Services.Contracts;
using WinCarePro.Services.Implementations;
using WinCarePro.Models;
using WinCarePro.Services;

namespace WinCarePro.ViewModels;

public class JunkViewModel : ViewModelBase, IDisposable
{
    private readonly DispatcherQueue? _dispatcherQueue;
    private readonly ProgressThrottle _progressThrottle = new(120);
    private readonly IJunkCleanerService _junkEngine;
    private readonly ILockingAppService _lockingAppService;
    private readonly IDialogService _dialogService;
    private readonly AuditLogService _audit;
    private readonly INotificationService? _notificationService;
    private readonly EventHandler _languageChangedHandler;
    private System.Threading.CancellationTokenSource? _scanCts;
    private bool _isDisposed;

    // Sorting & Filtering properties
    public enum JunkSortOption
    {
        SizeDesc,
        SizeAsc,
        NameAsc,
        NameDesc,
        SafetyTier
    }

    private readonly List<JunkCategory> _allCategories = new();

    private string _searchQuery = "";
    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                ApplyFilters();
            }
        }
    }

    private JunkSortOption _currentSort = JunkSortOption.SizeDesc;
    public JunkSortOption CurrentSort
    {
        get => _currentSort;
        set
        {
            if (SetProperty(ref _currentSort, value))
            {
                ApplyFilters();
            }
        }
    }

    private bool _isScanning;
    public bool IsScanning
    {
        get => _isScanning;
        set => SetPropertyOnUI(() => _isScanning, v => _isScanning = v, value);
    }

    private bool _isCleaning;
    public bool IsCleaning
    {
        get => _isCleaning;
        set => SetPropertyOnUI(() => _isCleaning, v => _isCleaning = v, value);
    }

    private string _progressMessage = "Ready to scan junk files".T();
    public string ProgressMessage
    {
        get => _progressMessage;
        set => SetPropertyOnUI(() => _progressMessage, v => _progressMessage = v, value);
    }

    private int _progressPercent;
    public int ProgressPercent
    {
        get => _progressPercent;
        set
        {
            SetPropertyOnUI(() => _progressPercent, v => _progressPercent = v, value);
            OnPropertyChanged(nameof(ProgressPercentFormatted));
        }
    }
    public string ProgressPercentFormatted => $"{ProgressPercent}%";

    private string _totalJunkSize = "0.0 B";
    public string TotalJunkSize
    {
        get => _totalJunkSize;
        set => SetPropertyOnUI(() => _totalJunkSize, v => _totalJunkSize = v, value);
    }

    private long _totalCleanableBytes;
    public long TotalCleanableBytes
    {
        get => _totalCleanableBytes;
        set
        {
            SetPropertyOnUI(() => _totalCleanableBytes, v => _totalCleanableBytes = v, value);
            OnPropertyChanged(nameof(HasCleanableJunk));
            OnPropertyChanged(nameof(TotalCleanableFormatted));
        }
    }

    public bool HasCleanableJunk => TotalCleanableBytes > 0 && Categories.Count > 0;
    public string TotalCleanableFormatted => FormatHelper.FormatBytes(TotalCleanableBytes);

    private string _totalLockedSize = "0.0 B";
    public string TotalLockedSize
    {
        get => _totalLockedSize;
        set => SetPropertyOnUI(() => _totalLockedSize, v => _totalLockedSize = v, value);
    }

    private string _safeJunkSizeFormatted = "0.0 B";
    public string SafeJunkSizeFormatted
    {
        get => _safeJunkSizeFormatted;
        set => SetPropertyOnUI(() => _safeJunkSizeFormatted, v => _safeJunkSizeFormatted = v, value);
    }

    private string _reviewJunkSizeFormatted = "0.0 B";
    public string ReviewJunkSizeFormatted
    {
        get => _reviewJunkSizeFormatted;
        set => SetPropertyOnUI(() => _reviewJunkSizeFormatted, v => _reviewJunkSizeFormatted = v, value);
    }

    private string _devJunkSizeFormatted = "0.0 B";
    public string DevJunkSizeFormatted
    {
        get => _devJunkSizeFormatted;
        set => SetPropertyOnUI(() => _devJunkSizeFormatted, v => _devJunkSizeFormatted = v, value);
    }

    private int _safeFileCount;
    public int SafeFileCount
    {
        get => _safeFileCount;
        set => SetPropertyOnUI(() => _safeFileCount, v => _safeFileCount = v, value);
    }

    private int _reviewFileCount;
    public int ReviewFileCount
    {
        get => _reviewFileCount;
        set => SetPropertyOnUI(() => _reviewFileCount, v => _reviewFileCount = v, value);
    }

    private int _devFileCount;
    public int DevFileCount
    {
        get => _devFileCount;
        set => SetPropertyOnUI(() => _devFileCount, v => _devFileCount = v, value);
    }

    private string _selectedPreset = "Safe";
    public string SelectedPreset
    {
        get => _selectedPreset;
        set => SetPropertyOnUI(() => _selectedPreset, v => _selectedPreset = v, value);
    }

    private bool _isLockingAlertDismissed;
    public bool IsLockingAlertDismissed
    {
        get => _isLockingAlertDismissed;
        set => SetPropertyOnUI(() => _isLockingAlertDismissed, v => _isLockingAlertDismissed = v, value);
    }

    public bool ShowLockingAppsBanner => HasLockingApps && !IsLockingAlertDismissed;

    private bool _isCelebrationActive;
    public bool IsCelebrationActive
    {
        get => _isCelebrationActive;
        set => SetPropertyOnUI(() => _isCelebrationActive, v => _isCelebrationActive = v, value);
    }

    private string _cleanedReclaimedSummary = "";
    public string CleanedReclaimedSummary
    {
        get => _cleanedReclaimedSummary;
        set => SetPropertyOnUI(() => _cleanedReclaimedSummary, v => _cleanedReclaimedSummary = v, value);
    }

    private bool _hasLockingApps;
    public bool HasLockingApps
    {
        get => _hasLockingApps;
        set => SetPropertyOnUI(() => _hasLockingApps, v => _hasLockingApps = v, value);
    }

    private string _lockingAppsText = "";
    public string LockingAppsText
    {
        get => _lockingAppsText;
        set => SetPropertyOnUI(() => _lockingAppsText, v => _lockingAppsText = v, value);
    }

    private string _liveLogs = "";
    public string LiveLogs
    {
        get => _liveLogs;
        set => SetPropertyOnUI(() => _liveLogs, v => _liveLogs = v, value);
    }

    private JunkCategory? _selectedCategory;
    public JunkCategory? SelectedCategory
    {
        get => _selectedCategory;
        set => SetPropertyOnUI(() => _selectedCategory, v => _selectedCategory = v, value);
    }

    public ObservableCollection<JunkCategory> Categories { get; } = new();
    public ObservableCollection<LockingAppInfo> ActiveLockingApps { get; } = new();

    public JunkViewModel(
        IJunkCleanerService junkEngine,
        ILockingAppService lockingAppService,
        IDialogService dialogService,
        AuditLogService? audit = null,
        INotificationService? notificationService = null)
    {
        _junkEngine = junkEngine;
        _lockingAppService = lockingAppService;
        _dialogService = dialogService;
        _audit = audit ?? App.Services?.GetService<AuditLogService>() ?? new AuditLogService();
        _notificationService = notificationService ?? App.Services?.GetService<INotificationService>();
        _dispatcherQueue = SafeGetDispatcherQueue();
        DispatcherQueueInstance = _dispatcherQueue;

        _languageChangedHandler = (s, e) =>
        {
            _dispatcherQueue?.TryEnqueue(() =>
            {
                if (_isDisposed) return;
                ProgressMessage = "Ready to scan junk files".T();
            });
        };
        TranslationManager.Instance.LanguageChanged += _languageChangedHandler;
    }

    public JunkViewModel() : this(
        App.Services?.GetService<IJunkCleanerService>() ?? new JunkCleanerService(),
        App.Services?.GetService<ILockingAppService>() ?? new LockingAppService(),
        App.Services?.GetService<IDialogService>() ?? new DialogService(),
        App.Services?.GetService<AuditLogService>(),
        App.Services?.GetService<INotificationService>())
    {
    }

    public void Initialize()
    {
        _isDisposed = false;
        // Unsubscribe first to prevent double-registration on re-navigation
        _junkEngine.ProgressMessage -= OnProgressMessage;
        _junkEngine.ProgressChanged -= OnProgressChanged;
        _junkEngine.ProgressMessage += OnProgressMessage;
        _junkEngine.ProgressChanged += OnProgressChanged;
        TranslationManager.Instance.LanguageChanged -= _languageChangedHandler;
        TranslationManager.Instance.LanguageChanged += _languageChangedHandler;
    }

    public void Cleanup()
    {
        _junkEngine.ProgressMessage -= OnProgressMessage;
        _junkEngine.ProgressChanged -= OnProgressChanged;
        TranslationManager.Instance.LanguageChanged -= _languageChangedHandler;

        try
        {
            _scanCts?.Cancel();
            _scanCts?.Dispose();
            _scanCts = null;
        }
        catch (ObjectDisposedException)
        {
            // CancellationTokenSource already disposed during cleanup
        }
        IsScanning = false;
        IsCleaning = false;
        SetOperationState(OperationState.Idle);
    }

    public void Dispose()
    {
        _isDisposed = true;
        Cleanup();
        TranslationManager.Instance.LanguageChanged -= _languageChangedHandler;
    }

    private readonly System.Text.StringBuilder _logBuffer = new();
    private DateTime _lastLogUpdate = DateTime.MinValue;

    private void OnProgressMessage(string msg)
    {
        string translated = msg.T();
        string timestamp = DateTime.Now.ToString("HH:mm:ss");
        string logLine = $"[{timestamp}] {translated}";

        lock (_logBuffer)
        {
            if (_logBuffer.Length > 20000)
            {
                // Truncate older logs to maintain bounded memory
                _logBuffer.Remove(0, 5000);
            }
            if (_logBuffer.Length > 0) _logBuffer.AppendLine();
            _logBuffer.Append(logLine);
        }

        var now = DateTime.UtcNow;
        if ((now - _lastLogUpdate).TotalMilliseconds > 100)
        {
            _lastLogUpdate = now;
            _dispatcherQueue?.TryEnqueue(() =>
            {
                ProgressMessage = translated;
                lock (_logBuffer)
                {
                    LiveLogs = _logBuffer.ToString();
                }
            });
        }
        else
        {
            _dispatcherQueue?.TryEnqueue(() =>
            {
                ProgressMessage = translated;
            });
        }
    }

    private void OnProgressChanged(int pct)
    {
        if (_progressThrottle.ShouldDispatch(pct))
        {
            _dispatcherQueue?.TryEnqueue(() => ProgressPercent = pct);
        }
    }

    public async Task ScanAsync()
    {
        if (IsScanning || IsCleaning) return;
        int reqVersion = NextRequestVersion();

        try
        {
            _scanCts?.Cancel();
            _scanCts?.Dispose();
        }
        catch (ObjectDisposedException)
        {
            // Previous scan token already disposed
        }

        _scanCts = new System.Threading.CancellationTokenSource();
        var token = _scanCts.Token;

        IsScanning = true;
        IsLoading = true;
        ClearErrorState();
        SetOperationState(OperationState.Running);
        IsCelebrationActive = false;
        IsLockingAlertDismissed = false;
        ProgressPercent = 0;
        lock (_logBuffer) { _logBuffer.Clear(); }
        LiveLogs = "";

        try
        {
            var results = await TaskSchedulerService.Instance.RunTaskAsync("junk", t => _junkEngine.ScanJunkAsync(t), token);
            var lockingApps = await _lockingAppService.GetLockingAppsAsync();
            
            token.ThrowIfCancellationRequested();
            
            if (ProgressPercent < 100)
            {
                int current = ProgressPercent;
                for (int p = current + 20; p <= 100; p += 20)
                {
                    int targetPct = Math.Min(100, p);
                    await RunOnUIActionAsync(() => ProgressPercent = targetPct);
                    await Task.Delay(35);
                }
            }

            await RunOnUIActionAsync(() =>
            {
                if (token.IsCancellationRequested || _isDisposed || !IsCurrentRequestVersion(reqVersion)) return;
                Categories.Clear();
                SelectedCategory = null;
                ActiveLockingApps.Clear();
                _allCategories.Clear();
                foreach (var cat in results)
                {
                    _allCategories.Add(cat);
                }
                ApplyPreset("Safe");
                ApplyFilters();
                SelectedCategory = Categories.FirstOrDefault();
                
                ActiveLockingApps.Clear();
                foreach (var app in lockingApps)
                {
                    ActiveLockingApps.Add(app);
                }
                
                if (lockingApps.Count > 0)
                {
                    HasLockingApps = true;
                    var names = lockingApps.Select(a => a.Name);
                    LockingAppsText = string.Format("Applications in use: {0}. These apps lock cache files and prevent them from being cleaned.".T(), string.Join(", ", names));
                }
                else
                {
                    HasLockingApps = false;
                    LockingAppsText = "";
                }
                SetOperationState(OperationState.Completed);
                _audit.LogAction("Junk", "Scan", $"{_allCategories.Count} categories", "Success", $"Cleanable: {TotalJunkSize}, Locked: {TotalLockedSize}");
            });
        }
        catch (OperationCanceledException)
        {
            await RunOnUIActionAsync(() =>
            {
                ProgressMessage = "Scan cancelled.".T();
                SetOperationState(OperationState.Idle);
            });
        }
        catch (Exception ex)
        {
            await RunOnUIActionAsync(() =>
            {
                ProgressMessage = "Scan failed:".T() + " " + ex.Message;
                SetOperationState(OperationState.Failed);
                ApplyErrorResult(Core.Models.OperationResult.Fail(ex.Message, ex, "SYS_UNKNOWN_FAULT"));
            });
        }
        finally
        {
            await RunOnUIActionAsync(() =>
            {
                IsScanning = false;
                IsLoading = false;
                if (CurrentOperationState == OperationState.Running)
                {
                    SetOperationState(OperationState.Completed);
                }
            });
        }
    }

    public void FinalizeScan()
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (Categories.Count > 0 && IsScanning)
            {
                ProgressMessage = "Scan completed. Select items to clean.".T();
            }
            IsScanning = false;
        });
    }

    public async Task CleanAsync()
    {
        if (IsScanning || IsCleaning || Categories.Count == 0) return;

        var selected = Categories.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0) return;

        bool isDanger = selected.Any(c =>
            c.Type == JunkType.RecycleBin ||
            c.Name.Contains("Recycle", StringComparison.OrdinalIgnoreCase) ||
            c.Name.Contains("Update", StringComparison.OrdinalIgnoreCase));

        bool confirmed = await _dialogService.ShowConfirmModalAsync(new ConfirmModalOptions(
            Title: "Modal_JunkClean_Title".T(),
            Message: isDanger ? "Modal_JunkClean_DangerMessage".T() : "Modal_JunkClean_Message".T(),
            ConfirmText: "Clean".T(),
            CancelText: "Cancel".T(),
            IsDanger: isDanger));
        if (!confirmed) return;

        IsCleaning = true;
        ProgressPercent = 0;
        lock (_logBuffer) { _logBuffer.Clear(); }
        LiveLogs = "";
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            long cleanedBytes = 0;
            bool completed = await _dialogService.ShowProgressModalAsync(
                new ProgressModalOptions(
                    "Modal_JunkClean_Title".T(),
                    "Cleaning junk files...".T(),
                    IsIndeterminate: false,
                    AllowCancel: true,
                    BlockLightDismiss: true),
                async (progress, modalCt) =>
                {
                    Action<int> pctHandler = pct => progress.Report(new DialogProgressUpdate(pct, ProgressMessage));
                    _junkEngine.ProgressChanged += pctHandler;
                    try
                    {
                        modalCt.ThrowIfCancellationRequested();
                        cleanedBytes = await _junkEngine.CleanJunkAsync(Categories.ToList());
                    }
                    finally
                    {
                        _junkEngine.ProgressChanged -= pctHandler;
                    }
                });

            if (!completed)
            {
                await RunOnUIActionAsync(() => ProgressMessage = "Cleanup cancelled.".T());
                return;
            }

            long lockedBytes = Categories.Where(x => x.IsSelected).Sum(x => x.LockedBytes);
            int cleanedItems = selected.Sum(x => x.FileCount > 0 ? x.FileCount : 1);

            // Capture values before dispatching to avoid async void lambda in TryEnqueue
            string cleanedFormatted = FormatHelper.FormatBytes(cleanedBytes);
            string lockedFormatted = FormatHelper.FormatBytes(lockedBytes);
            bool hasLockedFiles = lockedBytes > 0;

            await RunOnUIActionAsync(() =>
            {
                ProgressPercent = 100;
                ProgressMessage = string.Format("Cleanup complete! Reclaimed {0}.".T(), cleanedFormatted);
            });

            await RunOnUIActionAsync(() =>
            {
                Categories.Clear();
                _allCategories.Clear();
                SelectedCategory = null;
                UpdateTotalSize();
                HasLockingApps = false;
                LockingAppsText = "";
                ActiveLockingApps.Clear();
                IsCleaning = false;
                IsCelebrationActive = true;
                CleanedReclaimedSummary = cleanedFormatted;
                _audit.LogAction("Junk", "Clean", cleanedFormatted, "Success", $"Locked remaining: {lockedFormatted}");
            });

            sw.Stop();
            await _dialogService.ShowSuccessModalAsync(new SuccessModalOptions(
                Title: "Modal_JunkClean_SuccessTitle".T(),
                Message: hasLockedFiles
                    ? string.Format("Cleaning completed.\n\nCleaned: {0}\nCould not clean: {1} (files in use)".T(), cleanedFormatted, lockedFormatted)
                    : string.Format("Cleanup complete! Reclaimed {0}.".T(), cleanedFormatted),
                ItemsCount: cleanedItems,
                ReclaimedBytes: cleanedBytes,
                Duration: sw.Elapsed));
        }
        catch (OperationCanceledException)
        {
            await RunOnUIActionAsync(() => ProgressMessage = "Cleanup cancelled.".T());
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("JunkViewModel.CleanAsync", ex);
            await RunOnUIActionAsync(() =>
            {
                ProgressMessage = "Cleanup failed:".T() + " " + ex.Message;
            });
            await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                Title: "Modal_OperationFailed_Title".T(),
                Message: ex.Message,
                ErrorCode: Core.Models.ErrorCodes.IoFileLocked,
                CorrelationId: CrashLogger.CurrentCorrelationId));
        }
        finally
        {
            sw.Stop();
            IsCleaning = false;
        }
    }

    public void FinalizeClean()
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            IsCleaning = false;
        });
    }

    // FormatBytes centralized to FormatHelper.FormatBytes

    public void UpdateTotalSize()
    {
        long cleanable = Categories.Where(x => x.IsSelected).Sum(x => x.CleanableBytes);
        long locked = Categories.Where(x => x.IsSelected).Sum(x => x.LockedBytes);
        TotalCleanableBytes = cleanable;
        TotalJunkSize = FormatHelper.FormatBytes(cleanable);
        TotalLockedSize = FormatHelper.FormatBytes(locked);

        // Compute Tier summaries
        long safeBytes = Categories.Where(x => x.SafetyTier == JunkSafetyTier.Safe).Sum(x => x.CleanableBytes);
        long reviewBytes = Categories.Where(x => x.SafetyTier == JunkSafetyTier.Review).Sum(x => x.CleanableBytes);
        long devBytes = Categories.Where(x => x.SafetyTier == JunkSafetyTier.Developer).Sum(x => x.CleanableBytes);

        SafeJunkSizeFormatted = FormatHelper.FormatBytes(safeBytes);
        ReviewJunkSizeFormatted = FormatHelper.FormatBytes(reviewBytes);
        DevJunkSizeFormatted = FormatHelper.FormatBytes(devBytes);

        SafeFileCount = Categories.Where(x => x.SafetyTier == JunkSafetyTier.Safe).Sum(x => x.FileCount);
        ReviewFileCount = Categories.Where(x => x.SafetyTier == JunkSafetyTier.Review).Sum(x => x.FileCount);
        DevFileCount = Categories.Where(x => x.SafetyTier == JunkSafetyTier.Developer).Sum(x => x.FileCount);

        OnPropertyChanged(nameof(ShowLockingAppsBanner));
    }

    public void ApplyPreset(string preset)
    {
        SelectedPreset = preset;
        var sourceList = _allCategories.Count > 0 ? _allCategories : Categories.ToList();
        if (preset == "Safe")
        {
            foreach (var cat in sourceList)
            {
                cat.IsSelected = (cat.SafetyTier == JunkSafetyTier.Safe);
            }
        }
        else if (preset == "All")
        {
            foreach (var cat in sourceList)
            {
                cat.IsSelected = true;
            }
        }
        UpdateTotalSize();
    }

    public void ApplyFilters()
    {
        if (_allCategories.Count == 0 && Categories.Count > 0)
        {
            _allCategories.AddRange(Categories);
        }

        RunOnUI(() =>
        {
            var filtered = _allCategories.Where(cat =>
            {
                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    bool matchName = cat.Name.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase);
                    bool matchDesc = cat.Description.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase);
                    bool matchFolder = cat.FolderPath.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase);
                    bool matchFile = cat.TopFiles.Any(f => f.FileName.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase));
                    return matchName || matchDesc || matchFolder || matchFile;
                }
                return true;
            });

            var sorted = CurrentSort switch
            {
                JunkSortOption.SizeAsc => filtered.OrderBy(x => x.CleanableBytes).ThenBy(x => x.Name),
                JunkSortOption.NameAsc => filtered.OrderBy(x => x.Name),
                JunkSortOption.NameDesc => filtered.OrderByDescending(x => x.Name),
                JunkSortOption.SafetyTier => filtered.OrderBy(x => (int)x.SafetyTier).ThenByDescending(x => x.CleanableBytes),
                _ => filtered.OrderByDescending(x => x.CleanableBytes).ThenBy(x => x.Name)
            };

            Categories.Clear();
            foreach (var item in sorted)
            {
                Categories.Add(item);
            }

            if (SelectedCategory == null || !Categories.Contains(SelectedCategory))
            {
                SelectedCategory = Categories.FirstOrDefault();
            }

            UpdateCollectionState(_allCategories.Count, Categories.Count, !string.IsNullOrWhiteSpace(SearchQuery));
        });
    }

    public WinCarePro.Presentation.Controls.UiViewState CategoriesUiState
    {
        get
        {
            if (HasError) return WinCarePro.Presentation.Controls.UiViewState.Error;
            if (IsLoading) return WinCarePro.Presentation.Controls.UiViewState.Loading;
            if (IsEmpty) return WinCarePro.Presentation.Controls.UiViewState.Empty;
            if (IsFilteredEmpty) return WinCarePro.Presentation.Controls.UiViewState.FilteredEmpty;
            return WinCarePro.Presentation.Controls.UiViewState.Populated;
        }
    }

    public void RefreshCategoriesUiState()
    {
        RunOnUI(() => OnPropertyChanged(nameof(CategoriesUiState)));
    }

    public void ResetFilters()
    {
        SearchQuery = string.Empty;
        CurrentSort = JunkSortOption.SizeDesc;
        ApplyFilters();
    }

    public void CancelScan()
    {
        try { _scanCts?.Cancel(); }
        catch (ObjectDisposedException) { /* CTS already disposed */ }
    }

    private System.Windows.Input.ICommand? _scanCommand;
    public System.Windows.Input.ICommand ScanCommand => _scanCommand ??= new CommunityToolkit.Mvvm.Input.AsyncRelayCommand(ScanAsync);

    private System.Windows.Input.ICommand? _cancelScanCommand;
    public System.Windows.Input.ICommand CancelScanCommand => _cancelScanCommand ??= new CommunityToolkit.Mvvm.Input.RelayCommand(CancelScan);

    private System.Windows.Input.ICommand? _resetFiltersCommand;
    public System.Windows.Input.ICommand ResetFiltersCommand => _resetFiltersCommand ??= new CommunityToolkit.Mvvm.Input.RelayCommand(ResetFilters);

    private System.Windows.Input.ICommand? _openSelectedFolderCommand;
    public System.Windows.Input.ICommand OpenSelectedFolderCommand => _openSelectedFolderCommand ??= new CommunityToolkit.Mvvm.Input.RelayCommand(OpenSelectedFolder);

    public void DismissLockingAlert()
    {
        IsLockingAlertDismissed = true;
        OnPropertyChanged(nameof(ShowLockingAppsBanner));
    }

    public void SelectAllCategories()
    {
        ApplyPreset("All");
    }

    public void DeselectAllCategories()
    {
        var sourceList = _allCategories.Count > 0 ? _allCategories : Categories.ToList();
        foreach (var cat in sourceList)
        {
            cat.IsSelected = false;
        }
        SelectedPreset = "Custom";
        UpdateTotalSize();
    }

    public void CheckLockingApps()
    {
        var running = new List<string>();
        try
        {
            if (System.Diagnostics.Process.GetProcessesByName("chrome").Length > 0) running.Add("Google Chrome");
            if (System.Diagnostics.Process.GetProcessesByName("msedge").Length > 0) running.Add("Microsoft Edge");
            if (System.Diagnostics.Process.GetProcessesByName("brave").Length > 0) running.Add("Brave Browser");
            if (System.Diagnostics.Process.GetProcessesByName("firefox").Length > 0) running.Add("Mozilla Firefox");
            if (System.Diagnostics.Process.GetProcessesByName("opera").Length > 0) running.Add("Opera Browser");
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("JunkViewModel.CheckLockingApps", ex);
        }

        if (running.Count > 0)
        {
            HasLockingApps = true;
            LockingAppsText = string.Format("Applications in use: {0}. These apps lock cache files and prevent them from being cleaned.".T(), string.Join(", ", running));
        }
        else
        {
            HasLockingApps = false;
            LockingAppsText = "";
        }
    }

    public async Task CloseAppsOnlyAsync()
    {
        IsCleaning = true;
        ProgressPercent = 0;
        LiveLogs = $"[{DateTime.Now:HH:mm:ss}] " + "Stopping locking applications...".T();

        var apps = await _lockingAppService.GetLockingAppsAsync();
        if (apps.Count > 0)
        {
            var userDecisions = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            await _lockingAppService.CloseAppsAsync(apps, async (appName) =>
            {
                if (userDecisions.TryGetValue(appName, out bool force))
                {
                    return force;
                }

                try
                {
                    bool decision = await RunOnUIAsync(async () => 
                        await _dialogService.ShowForceClosePromptAsync(appName));
                    userDecisions[appName] = decision;
                    return decision;
                }
                catch
                {
                    return false;
                }
            });
        }
        IsCleaning = false;
    }

    public async Task CloseLockingAppsAsync()
    {
        if (IsScanning || IsCleaning) return;
        await CloseAppsOnlyAsync();
        await ScanAsync();
    }

    public async Task ScheduleCleanupAfterRestartAsync()
    {
        try
        {
            await Task.Run(() =>
            {
                string exePath = Environment.ProcessPath ?? System.Reflection.Assembly.GetExecutingAssembly().Location;
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\RunOnce", true);
                if (exePath.EndsWith(".dll"))
                {
                    string dotnet = "dotnet.exe";
                    string args = $"\"{exePath}\" /background";
                    key?.SetValue("WinCareProCleanup", $"\"{dotnet}\" {args}");
                }
                else
                {
                    key?.SetValue("WinCareProCleanup", $"\"{exePath}\" /background");
                }
            });

            _dialogService.ShowToast(
                "Clean After Restart".T(),
                "Cleanup scheduled successfully for next startup.".T(),
                Core.Models.ToastSeverity.Success);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("JunkViewModel.ScheduleRestartCleanAsync", ex);
            await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                Title: "Modal_OperationFailed_Title".T(),
                Message: ex.Message,
                ErrorCode: Core.Models.ErrorCodes.OsPermElevationRequired,
                CorrelationId: CrashLogger.CurrentCorrelationId,
                ShowRunAsAdminButton: true));
        }
    }

    public void OpenSelectedFolder()
    {
        if (SelectedCategory == null) return;
        string path = SelectedCategory.FolderPath;
        if (string.IsNullOrEmpty(path))
        {
            if (SelectedCategory.Type == JunkType.RecycleBin)
            {
                path = "shell:RecycleBinFolder";
            }
            else
            {
                return;
            }
        }

        try
        {
            bool isFile = File.Exists(path);
            WinCarePro.Core.Helpers.ProcessRunner.OpenInExplorer(path, selectFile: isFile);
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("JunkViewModel.OpenSelectedFolder", ex);
        }
    }

    // Export Junk & Temporary Files Audit Report (CSV)
    public async Task<string?> ExportReportAsync()
    {
        try
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string filePath = System.IO.Path.Combine(desktop, $"WinCarePro_JunkReport_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Category,SafetyTier,CleanableBytes,CleanableSize,LockedBytes,LockedSize,FilesCount,DirectoryPath");

            var sourceList = _allCategories.Count > 0 ? _allCategories : Categories.ToList();
            foreach (var cat in sourceList)
            {
                string safeName = $"\"{cat.Name.Replace("\"", "\"\"")}\"";
                string safeTier = $"\"{cat.SafetyTierText.Replace("\"", "\"\"")}\"";
                string safeCleanSize = $"\"{cat.CleanableSizeFormatted.Replace("\"", "\"\"")}\"";
                string safeLockedSize = $"\"{cat.LockedSizeFormatted.Replace("\"", "\"\"")}\"";
                string safePath = $"\"{cat.FolderPath.Replace("\"", "\"\"")}\"";

                sb.AppendLine($"{safeName},{safeTier},{cat.CleanableBytes},{safeCleanSize},{cat.LockedBytes},{safeLockedSize},{cat.FileCount},{safePath}");
            }

            await System.IO.File.WriteAllTextAsync(filePath, sb.ToString(), System.Text.Encoding.UTF8);

            var notifier = _notificationService ?? App.Services?.GetService<INotificationService>();
            notifier?.ShowToast(
                "Report Exported".T(),
                string.Format("Junk cleaner report saved to Desktop:\n{0}".T(), System.IO.Path.GetFileName(filePath)),
                NotificationSeverity.Success
            );

            _audit.LogAction("Junk", "ExportReport", filePath, "Success");
            return filePath;
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("JunkViewModel.ExportReportAsync", ex);
            ProgressMessage = string.Format("Export failed: {0}".T(), ex.Message);
            return null;
        }
    }
}
