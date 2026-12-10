using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.Engines;
using WinCarePro.Models;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Services;

namespace WinCarePro.ViewModels;

public class UpdaterViewModel : ViewModelBase, IDisposable
{
    private readonly DispatcherQueue? _dispatcherQueue;
    private readonly SoftwareUpdaterEngine _updaterEngine;
    private readonly HardwareDriverEngine _driverEngine;
    private readonly Services.Contracts.IDialogService? _dialogService;
    private readonly List<SoftwareUpdateInfo> _allUpdates = new();
    private readonly DispatcherQueueTimer? _searchDebounceTimer;
    private CancellationTokenSource? _operationCts;
    private bool _isDisposed;

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            SetPropertyOnUI(() => _isBusy, v =>
            {
                _isBusy = v;
                OnPropertyChanged(nameof(CanCancel));
                OnPropertyChanged(nameof(IsNotBusy));
            }, value);
        }
    }

    public bool IsNotBusy => !_isBusy;
    public bool CanCancel => _isBusy && _operationCts != null && !_operationCts.IsCancellationRequested;

    private string _progressMessage = "Ready".T();
    public string ProgressMessage
    {
        get => _progressMessage;
        set => SetPropertyOnUI(() => _progressMessage, v => _progressMessage = v, value);
    }

    private int _progressPercent;
    public int ProgressPercent
    {
        get => _progressPercent;
        set => SetPropertyOnUI(() => _progressPercent, v => _progressPercent = v, value);
    }

    private bool _isSafetyNoticeVisible = true;
    public bool IsSafetyNoticeVisible
    {
        get => _isSafetyNoticeVisible;
        set => SetPropertyOnUI(() => _isSafetyNoticeVisible, v => _isSafetyNoticeVisible = v, value);
    }

    private bool _isSummaryCardVisible;
    public bool IsSummaryCardVisible
    {
        get => _isSummaryCardVisible;
        set => SetPropertyOnUI(() => _isSummaryCardVisible, v => _isSummaryCardVisible = v, value);
    }

    private string _summaryUpdaterText = string.Empty;
    public string SummaryUpdaterText
    {
        get => _summaryUpdaterText;
        set => SetPropertyOnUI(() => _summaryUpdaterText, v => _summaryUpdaterText = v, value);
    }

    // Live Download & Telemetry HUD Properties
    private string _activeUpdatingAppName = "Software Package".T();
    public string ActiveUpdatingAppName
    {
        get => _activeUpdatingAppName;
        set => SetPropertyOnUI(() => _activeUpdatingAppName, v => _activeUpdatingAppName = v, value);
    }

    private string _currentDownloadUrl = "";
    public string CurrentDownloadUrl
    {
        get => _currentDownloadUrl;
        set => SetPropertyOnUI(() => _currentDownloadUrl, v =>
        {
            _currentDownloadUrl = v;
            OnPropertyChanged(nameof(HasDownloadUrl));
        }, value);
    }

    public bool HasDownloadUrl => !string.IsNullOrWhiteSpace(_currentDownloadUrl);

    private string _currentBytesProgress = "";
    public string CurrentBytesProgress
    {
        get => _currentBytesProgress;
        set => SetPropertyOnUI(() => _currentBytesProgress, v =>
        {
            _currentBytesProgress = v;
            OnPropertyChanged(nameof(HasBytesProgress));
        }, value);
    }

    public bool HasBytesProgress => !string.IsNullOrWhiteSpace(_currentBytesProgress);

    private string _currentSpeedText = "";
    public string CurrentSpeedText
    {
        get => _currentSpeedText;
        set => SetPropertyOnUI(() => _currentSpeedText, v => _currentSpeedText = v, value);
    }

    private string _currentPhase = "Updating".T();
    public string CurrentPhase
    {
        get => _currentPhase;
        set => SetPropertyOnUI(() => _currentPhase, v => _currentPhase = v, value);
    }

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set
        {
            SetPropertyOnUI(() => _searchText, v =>
            {
                _searchText = v;
                _searchDebounceTimer?.Stop();
                _searchDebounceTimer?.Start();
            }, value);
        }
    }

    private string _updateEngine = "winget";
    public string UpdateEngine
    {
        get => _updateEngine;
        set
        {
            SetPropertyOnUI(() => _updateEngine, v =>
            {
                _updateEngine = v;
                ActiveEngineName = v == "winget" ? "Windows Package Manager" : "WinCare Direct Downloader";
                _ = ScanUpdatesAsync();
            }, value);
        }
    }

    // Filter Tab Properties
    private string _selectedStatusFilter = "All";
    public string SelectedStatusFilter
    {
        get => _selectedStatusFilter;
        set
        {
            SetPropertyOnUI(() => _selectedStatusFilter, v =>
            {
                _selectedStatusFilter = v;
                ApplyFilters();
            }, value);
        }
    }

    private int _pendingUpdatesCount;
    public int PendingUpdatesCount
    {
        get => _pendingUpdatesCount;
        set => SetPropertyOnUI(() => _pendingUpdatesCount, v => _pendingUpdatesCount = v, value);
    }

    private int _updatingCount;
    public int UpdatingCount
    {
        get => _updatingCount;
        set => SetPropertyOnUI(() => _updatingCount, v => _updatingCount = v, value);
    }

    private int _completedCount;
    public int CompletedCount
    {
        get => _completedCount;
        set => SetPropertyOnUI(() => _completedCount, v => _completedCount = v, value);
    }

    private int _totalFoundCount;
    public int TotalFoundCount
    {
        get => _totalFoundCount;
        set => SetPropertyOnUI(() => _totalFoundCount, v => _totalFoundCount = v, value);
    }

    private int _updatesCount;
    public int UpdatesCount
    {
        get => _updatesCount;
        set => SetPropertyOnUI(() => _updatesCount, v => _updatesCount = v, value);
    }

    private string _lastScanTime = "Never".T();
    public string LastScanTime
    {
        get => _lastScanTime;
        set => SetPropertyOnUI(() => _lastScanTime, v => _lastScanTime = v, value);
    }

    private string _activeEngineName = "Windows Package Manager";
    public string ActiveEngineName
    {
        get => _activeEngineName;
        set => SetPropertyOnUI(() => _activeEngineName, v => _activeEngineName = v, value);
    }

    private double _systemHealthScore = 100;
    public double SystemHealthScore
    {
        get => _systemHealthScore;
        set => SetPropertyOnUI(() => _systemHealthScore, v => _systemHealthScore = v, value);
    }

    private string _systemHealthStatus = "System Up-to-Date".T();
    public string SystemHealthStatus
    {
        get => _systemHealthStatus;
        set => SetPropertyOnUI(() => _systemHealthStatus, v => _systemHealthStatus = v, value);
    }

    private string _systemHealthColor = "#FF10B981"; // Emerald Green
    public string SystemHealthColor
    {
        get => _systemHealthColor;
        set => SetPropertyOnUI(() => _systemHealthColor, v => _systemHealthColor = v, value);
    }

    private int _securityUpdatesCount;
    public int SecurityUpdatesCount
    {
        get => _securityUpdatesCount;
        set => SetPropertyOnUI(() => _securityUpdatesCount, v => _securityUpdatesCount = v, value);
    }

    private int _featureUpdatesCount;
    public int FeatureUpdatesCount
    {
        get => _featureUpdatesCount;
        set => SetPropertyOnUI(() => _featureUpdatesCount, v => _featureUpdatesCount = v, value);
    }

    public string HealthScoreText => $"{(int)SystemHealthScore}%";

    public bool HasSelectedUpdates => _allUpdates.Any(x => x.IsSelected && x.UpdateStatus != SoftwareUpdateInfo.StatusCompleted);
    public int SelectedCount => _allUpdates.Count(x => x.IsSelected && x.UpdateStatus != SoftwareUpdateInfo.StatusCompleted);

    public ObservableCollection<SoftwareUpdateInfo> Updates { get; } = new();

    public UpdaterViewModel() : this(null, null, null, null)
    {
    }

    public UpdaterViewModel(SoftwareUpdaterEngine? updaterEngine = null, HardwareDriverEngine? driverEngine = null, DispatcherQueue? dispatcherQueue = null, Services.Contracts.IDialogService? dialogService = null)
    {
        _updaterEngine = updaterEngine ?? App.Services?.GetService<SoftwareUpdaterEngine>() ?? new();
        _driverEngine = driverEngine ?? App.Services?.GetService<HardwareDriverEngine>() ?? new();
        _dispatcherQueue = dispatcherQueue ?? SafeGetDispatcherQueue();
        _dialogService = dialogService ?? App.Services?.GetService<Services.Contracts.IDialogService>();
        DispatcherQueueInstance = _dispatcherQueue;
        if (_dispatcherQueue != null)
        {
            _searchDebounceTimer = _dispatcherQueue.CreateTimer();
            _searchDebounceTimer.Interval = TimeSpan.FromMilliseconds(150);
            _searchDebounceTimer.Tick += (s, e) =>
            {
                _searchDebounceTimer.Stop();
                ApplyFilters();
            };
        }
    }

    private void OnOutputReceived(string msg)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            ProgressMessage = msg;
        });
    }

    private void OnItemProgressChanged(string appId, int percent, string statusText)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            var app = Updates.FirstOrDefault(x => x.Id.Equals(appId, StringComparison.OrdinalIgnoreCase)) ??
                      _allUpdates.FirstOrDefault(x => x.Id.Equals(appId, StringComparison.OrdinalIgnoreCase));
            if (app != null)
            {
                app.DownloadProgress = percent;
                app.IsIndeterminate = (percent <= 0);
                app.ProgressText = statusText;
            }
            ProgressPercent = percent;
            ProgressMessage = statusText;
        });
    }

    private void OnUpdateProgressReported(SoftwareUpdateProgressReport report)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            var app = Updates.FirstOrDefault(x => x.Id.Equals(report.AppId, StringComparison.OrdinalIgnoreCase)) ??
                      _allUpdates.FirstOrDefault(x => x.Id.Equals(report.AppId, StringComparison.OrdinalIgnoreCase));

            if (app != null)
            {
                app.DownloadProgress = report.Percent;
                app.IsIndeterminate = (report.Percent <= 0);
                app.ProgressText = report.StatusText;
                if (!string.IsNullOrEmpty(report.DownloadUrl)) app.DownloadUrl = report.DownloadUrl;
                if (!string.IsNullOrEmpty(report.BytesProgress)) app.BytesProgress = report.BytesProgress;
                if (!string.IsNullOrEmpty(report.SpeedText)) app.SpeedText = report.SpeedText;
                if (!string.IsNullOrEmpty(report.Phase)) app.CurrentPhase = report.Phase;
                ActiveUpdatingAppName = app.Name;
            }
            else
            {
                ActiveUpdatingAppName = report.AppId;
            }

            if (!string.IsNullOrEmpty(report.DownloadUrl)) CurrentDownloadUrl = report.DownloadUrl;
            if (!string.IsNullOrEmpty(report.BytesProgress)) CurrentBytesProgress = report.BytesProgress;
            if (!string.IsNullOrEmpty(report.SpeedText)) CurrentSpeedText = report.SpeedText;
            if (!string.IsNullOrEmpty(report.Phase)) CurrentPhase = report.Phase.T();

            ProgressPercent = report.Percent;
            ProgressMessage = report.StatusText;
        });
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (_isDisposed) return;
            UpdateStatistics();
            ApplyFilters();
        });
    }

    public void Initialize()
    {
        _isDisposed = false;
        _updaterEngine.OutputReceived -= OnOutputReceived;
        _updaterEngine.OutputReceived += OnOutputReceived;
        _updaterEngine.ItemProgressChanged -= OnItemProgressChanged;
        _updaterEngine.ItemProgressChanged += OnItemProgressChanged;
        _updaterEngine.UpdateProgressReported -= OnUpdateProgressReported;
        _updaterEngine.UpdateProgressReported += OnUpdateProgressReported;
        TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
        TranslationManager.Instance.LanguageChanged += OnLanguageChanged;

        // Auto-scan when entering the Software Updater tab if no scan results are cached yet
        if (_allUpdates.Count == 0 && !IsBusy)
        {
            _ = ScanUpdatesAsync();
        }
    }

    public void Cleanup()
    {
        SetOperationState(OperationState.Cancelling);
        CancelOperations();
        try { _operationCts?.Dispose(); }
        catch (Exception ex) { CrashLogger.LogException("UpdaterViewModel.Cleanup.Dispose", ex); }
        _operationCts = null;
        _searchDebounceTimer?.Stop();
        _updaterEngine.OutputReceived -= OnOutputReceived;
        _updaterEngine.ItemProgressChanged -= OnItemProgressChanged;
        _updaterEngine.UpdateProgressReported -= OnUpdateProgressReported;
        IsBusy = false;
        SetOperationState(OperationState.Idle);
    }

    public void Dispose()
    {
        _isDisposed = true;
        Cleanup();
        TranslationManager.Instance.LanguageChanged -= OnLanguageChanged;
    }

    private System.Windows.Input.ICommand? _scanUpdatesCommand;
    public System.Windows.Input.ICommand ScanUpdatesCommand => _scanUpdatesCommand ??= new CommunityToolkit.Mvvm.Input.AsyncRelayCommand(ScanUpdatesAsync);

    private System.Windows.Input.ICommand? _cancelOperationsCommand;
    public System.Windows.Input.ICommand CancelOperationsCommand => _cancelOperationsCommand ??= new CommunityToolkit.Mvvm.Input.RelayCommand(CancelOperations);

    private System.Windows.Input.ICommand? _resetFiltersCommand;
    public System.Windows.Input.ICommand ResetFiltersCommand => _resetFiltersCommand ??= new CommunityToolkit.Mvvm.Input.RelayCommand(() =>
    {
        SearchText = string.Empty;
        SelectedStatusFilter = "All";
        ApplyFilters();
    });

    public void CancelOperations()
    {
        if (_operationCts != null && !_operationCts.IsCancellationRequested)
        {
            SetOperationState(OperationState.Cancelling);
            try { _operationCts.Cancel(); }
            catch (Exception ex) { CrashLogger.LogException("UpdaterViewModel.CancelOperations", ex); }
            ProgressMessage = "Operation cancelled by user.".T();
            SetOperationState(OperationState.Idle);
        }
    }

    public async Task ScanUpdatesAsync()
    {
        if (IsBusy) return;
        int reqVersion = NextRequestVersion();

        IsBusy = true;
        SetOperationState(OperationState.Running);
        try { _operationCts?.Dispose(); }
        catch (Exception ex) { CrashLogger.LogException("UpdaterViewModel.ScanUpdatesAsync.Dispose", ex); }
        _operationCts = new CancellationTokenSource();
        var ct = _operationCts.Token;

        ProgressMessage = "Auditing software packages and repositories...".T();
        ProgressPercent = 0;

        try
        {
            var list = await Task.Run(async () => await _updaterEngine.ScanUpdatesAsync(UpdateEngine, ct), ct);

            RunOnUI(() =>
            {
                if (ct.IsCancellationRequested || _isDisposed || !IsCurrentRequestVersion(reqVersion)) return;
                _allUpdates.Clear();
                Updates.Clear();
                foreach (var item in list)
                {
                    _allUpdates.Add(item);
                }
                LastScanTime = DateTime.Now.ToString("HH:mm:ss");
                ApplyFilters();
                ProgressMessage = string.Format("Updates scan completed. {0} packages found.".T(), list.Count);
                ProgressPercent = 100;
                SetOperationState(OperationState.Completed);
            });
        }
        catch (OperationCanceledException)
        {
            ProgressMessage = "Scan cancelled.".T();
            SetOperationState(OperationState.Idle);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("UpdaterViewModel.ScanUpdates", ex);
            ProgressMessage = string.Format("Scan failed: {0}".T(), ex.Message);
            SetOperationState(OperationState.Failed);
        }
        finally
        {
            IsBusy = false;
            RunOnUI(UpdateStatistics);
        }
    }

    public void ApplyFilters()
    {
        Updates.Clear();
        var query = SearchText.Trim();
        var list = _allUpdates.AsEnumerable();

        if (!string.IsNullOrEmpty(query))
        {
            list = list.Where(x => x.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                   x.Id.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedStatusFilter == "Pending")
        {
            list = list.Where(x => x.UpdateStatus == SoftwareUpdateInfo.StatusAvailable || x.UpdateStatus == SoftwareUpdateInfo.StatusFailed);
        }
        else if (SelectedStatusFilter == "Updating")
        {
            list = list.Where(x => x.UpdateStatus == SoftwareUpdateInfo.StatusUpdating);
        }
        else if (SelectedStatusFilter == "Completed")
        {
            list = list.Where(x => x.UpdateStatus == SoftwareUpdateInfo.StatusCompleted);
        }

        foreach (var item in list)
        {
            item.PropertyChanged -= OnAppPropertyChanged;
            item.PropertyChanged += OnAppPropertyChanged;
            Updates.Add(item);
        }

        UpdateStatistics();
        UpdateCollectionState(_allUpdates.Count, Updates.Count,
            !string.IsNullOrWhiteSpace(SearchText) ||
            !SelectedStatusFilter.Equals("All", StringComparison.OrdinalIgnoreCase));
    }

    private void OnAppPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SoftwareUpdateInfo.IsSelected) ||
            e.PropertyName == nameof(SoftwareUpdateInfo.UpdateStatus))
        {
            _dispatcherQueue?.TryEnqueue(UpdateStatistics);
        }
    }

    private void UpdateStatistics()
    {
        var pendingList = _allUpdates.Where(x => x.UpdateStatus == SoftwareUpdateInfo.StatusAvailable || x.UpdateStatus == SoftwareUpdateInfo.StatusFailed).ToList();
        PendingUpdatesCount = pendingList.Count;
        SecurityUpdatesCount = pendingList.Count(x => x.IsSecurityPatch);
        FeatureUpdatesCount = PendingUpdatesCount - SecurityUpdatesCount;
        UpdatingCount = _allUpdates.Count(x => x.UpdateStatus == SoftwareUpdateInfo.StatusUpdating);
        CompletedCount = _allUpdates.Count(x => x.UpdateStatus == SoftwareUpdateInfo.StatusCompleted);
        TotalFoundCount = _allUpdates.Count;
        UpdatesCount = PendingUpdatesCount;

        if (PendingUpdatesCount == 0)
        {
            SystemHealthStatus = "All Packages Up-to-Date".T();
            SystemHealthScore = 100.0;
            SystemHealthColor = "#FF10B981"; // Emerald Green
        }
        else
        {
            SystemHealthStatus = string.Format("Action Required ({0} Updates)".T(), PendingUpdatesCount);
            SystemHealthScore = Math.Max(100.0 - (PendingUpdatesCount * 12.0) - (SecurityUpdatesCount * 6.0), 20.0);
            SystemHealthColor = (SecurityUpdatesCount > 0 || PendingUpdatesCount > 3) ? "#FFEF4444" : "#FFF59E0B"; // Red or Amber
        }

        ActiveEngineName = UpdateEngine == "winget" ? "Windows Package Manager" : "WinCare Direct Downloader";
        OnPropertyChanged(nameof(HealthScoreText));
        OnPropertyChanged(nameof(HasSelectedUpdates));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(SelectedStatusFilter));
    }

    public void SetAllSelection(bool isSelected)
    {
        foreach (var app in Updates)
        {
            if (app.CanUpdate)
            {
                app.IsSelected = isSelected;
            }
        }
        OnPropertyChanged(nameof(HasSelectedUpdates));
        OnPropertyChanged(nameof(SelectedCount));
    }

    public async Task UpdateSelectedAppsAsync()
    {
        var selected = _allUpdates.Where(x => x.IsSelected && x.UpdateStatus != SoftwareUpdateInfo.StatusCompleted).ToList();
        if (selected.Count == 0 || IsBusy) return;

        await ExecuteBatchUpdateWithModalsAsync(selected);
    }

    private async Task ExecuteBatchUpdateWithModalsAsync(List<SoftwareUpdateInfo> targets)
    {
        if (targets.Count == 0 || IsBusy) return;

        if (_dialogService != null)
        {
            bool confirmed = await _dialogService.ShowConfirmModalAsync(new Core.Models.ConfirmModalOptions(
                Title: "Modal_BatchUpdate_Title".T(),
                Message: string.Format("Modal_BatchUpdate_Message".T(), targets.Count),
                ConfirmText: "Confirm".T(),
                CancelText: "Cancel".T(),
                IsDanger: false));
            if (!confirmed) return;
        }

        IsBusy = true;
        SetOperationState(OperationState.Running);
        try { _operationCts?.Dispose(); }
        catch (Exception ex) { CrashLogger.LogException("UpdaterViewModel.UpdateSelectedApps.Dispose", ex); }
        _operationCts = new CancellationTokenSource();
        var ct = _operationCts.Token;
        ProgressPercent = 0;
        int succeeded = 0;
        int failed = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            Func<IProgress<Core.Models.DialogProgressUpdate>?, CancellationToken, Task> runLoop = async (progress, runCt) =>
            {
                double step = 100.0 / targets.Count;
                double current = 0;

                for (int i = 0; i < targets.Count; i++)
                {
                    runCt.ThrowIfCancellationRequested();

                    var app = targets[i];
                    RunOnUI(() =>
                    {
                        app.UpdateStatus = SoftwareUpdateInfo.StatusUpdating;
                        app.DownloadProgress = 0;
                        app.IsIndeterminate = true;
                        app.ProgressText = "Preparing...".T();
                    });

                    string statusMsg = string.Format("Silent updating {0} ({1}/{2})...".T(), app.Name, i + 1, targets.Count);
                    ProgressMessage = statusMsg;
                    progress?.Report(new Core.Models.DialogProgressUpdate(current, statusMsg, app.Name));

                    string engineToUse = app.Source.Equals("direct", StringComparison.OrdinalIgnoreCase) ? "direct" : UpdateEngine;
                    bool ok = await _updaterEngine.UpdateApplicationAsync(app.Id, app.AvailableVersion, engineToUse, runCt);
                    if (ok) succeeded++; else failed++;

                    RunOnUI(() =>
                    {
                        app.UpdateStatus = ok ? SoftwareUpdateInfo.StatusCompleted : SoftwareUpdateInfo.StatusFailed;
                    });

                    current += step;
                    ProgressPercent = (int)current;
                }
            };

            if (_dialogService != null)
            {
                await _dialogService.ShowProgressModalAsync(
                    new Core.Models.ProgressModalOptions(
                        "Modal_BatchUpdate_Title".T(),
                        "Preparing...".T(),
                        IsIndeterminate: false,
                        AllowCancel: true,
                        BlockLightDismiss: true),
                    (progress, modalCt) =>
                    {
                        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, modalCt);
                        return runLoop(progress, linked.Token);
                    });
            }
            else
            {
                await runLoop(null, ct);
            }

            if (succeeded > 0)
            {
                ProgressPercent = 100;
                ProgressMessage = "Selected package installations complete.".T();
                SummaryUpdaterText = "Selected software package installations complete. System applications are up to date.".T();
                IsSummaryCardVisible = true;
                SetOperationState(OperationState.Completed);
            }
            else if (failed > 0)
            {
                ProgressPercent = 0;
                ProgressMessage = Core.Models.ErrorCodes.ToI18nKey(Core.Models.ErrorCodes.WingetExitNonZero).T();
                SetOperationState(OperationState.Failed);
            }
            sw.Stop();

            if (_dialogService != null)
            {
                if (succeeded > 0)
                {
                    await _dialogService.ShowSuccessModalAsync(new Core.Models.SuccessModalOptions(
                        Title: "Modal_BatchUpdate_SuccessTitle".T(),
                        Message: string.Format("Modal_BatchUpdate_Summary".T(), succeeded, failed),
                        ItemsCount: succeeded,
                        Duration: sw.Elapsed));
                }
                else if (failed > 0)
                {
                    await _dialogService.ShowAlertModalAsync(new Core.Models.AlertModalOptions(
                        Title: "Modal_OperationFailed_Title".T(),
                        Message: Core.Models.ErrorCodes.ToI18nKey(Core.Models.ErrorCodes.WingetExitNonZero).T(),
                        ErrorCode: Core.Models.ErrorCodes.WingetExitNonZero,
                        CorrelationId: CrashLogger.CurrentCorrelationId));
                }
            }
        }
        catch (OperationCanceledException)
        {
            RunOnUI(() =>
            {
                foreach (var t in targets.Where(x => x.UpdateStatus == SoftwareUpdateInfo.StatusUpdating))
                {
                    t.UpdateStatus = SoftwareUpdateInfo.StatusAvailable;
                    t.DownloadProgress = 0;
                    t.IsIndeterminate = false;
                    t.ProgressText = "Cancelled".T();
                }
            });
            ProgressMessage = "Batch update cancelled.".T();
            SetOperationState(OperationState.Idle);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("UpdaterViewModel.UpdateSelectedApps", ex);
            ProgressMessage = string.Format("Updates failed: {0}".T(), ex.Message);
            SetOperationState(OperationState.Failed);
            if (_dialogService != null)
            {
                await _dialogService.ShowAlertModalAsync(new Core.Models.AlertModalOptions(
                    Title: "Modal_OperationFailed_Title".T(),
                    Message: ex.Message,
                    ErrorCode: Core.Models.ErrorCodes.WingetExitNonZero,
                    CorrelationId: CrashLogger.CurrentCorrelationId));
            }
        }
        finally
        {
            sw.Stop();
            IsBusy = false;
            _dispatcherQueue?.TryEnqueue(UpdateStatistics);
        }
    }

    public async Task UpdateSingleAppAsync(SoftwareUpdateInfo app)
    {
        if (IsBusy || app == null || app.UpdateStatus == SoftwareUpdateInfo.StatusCompleted || app.UpdateStatus == SoftwareUpdateInfo.StatusUpdating) return;

        IsBusy = true;
        SetOperationState(OperationState.Running);
        try { _operationCts?.Dispose(); }
        catch (Exception ex) { CrashLogger.LogException("UpdaterViewModel.UpdateSingleApp.Dispose", ex); }
        _operationCts = new CancellationTokenSource();
        var ct = _operationCts.Token;

        app.UpdateStatus = SoftwareUpdateInfo.StatusUpdating;
        app.DownloadProgress = 0;
        app.IsIndeterminate = true;
        app.ProgressText = "Preparing...".T();

        ProgressMessage = string.Format("Silent updating {0}...".T(), app.Name);

        try
        {
            string engineToUse = app.Source.Equals("direct", StringComparison.OrdinalIgnoreCase) ? "direct" : UpdateEngine;
            bool ok = await _updaterEngine.UpdateApplicationAsync(app.Id, app.AvailableVersion, engineToUse, ct);
            RunOnUI(() =>
            {
                app.UpdateStatus = ok ? SoftwareUpdateInfo.StatusCompleted : SoftwareUpdateInfo.StatusFailed;
            });

            ProgressMessage = ok ? string.Format("Successfully updated {0}".T(), app.Name) : string.Format("Failed to update {0}".T(), app.Name);
            if (ok)
            {
                SummaryUpdaterText = string.Format("Successfully updated {0} to latest version.".T(), app.Name);
                IsSummaryCardVisible = true;
            }
            SetOperationState(ok ? OperationState.Completed : OperationState.Failed);
        }
        catch (OperationCanceledException)
        {
            RunOnUI(() =>
            {
                if (app.UpdateStatus == SoftwareUpdateInfo.StatusUpdating)
                {
                    app.UpdateStatus = SoftwareUpdateInfo.StatusAvailable;
                    app.DownloadProgress = 0;
                    app.IsIndeterminate = false;
                    app.ProgressText = "Cancelled".T();
                }
            });
            ProgressMessage = "Update cancelled.".T();
            SetOperationState(OperationState.Idle);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("UpdaterViewModel.UpdateSingleApp", ex);
            ProgressMessage = string.Format("Update failed: {0}".T(), ex.Message);
            SetOperationState(OperationState.Failed);
        }
        finally
        {
            IsBusy = false;
            _dispatcherQueue?.TryEnqueue(UpdateStatistics);
        }
    }

    public async Task UpdateAllAppsAsync()
    {
        if (_allUpdates.Count == 0 || IsBusy) return;
        var pending = _allUpdates.Where(x => x.UpdateStatus != SoftwareUpdateInfo.StatusCompleted).ToList();
        if (pending.Count == 0) return;

        await ExecuteBatchUpdateWithModalsAsync(pending);
    }

    public async Task<DriverBackupResult> BackupDriversAsync(string? customPath = null)
    {
        if (IsBusy) return new DriverBackupResult { Success = false, Message = "Engine is currently busy." };
        IsBusy = true;
        ProgressMessage = "Initializing OEM hardware driver backup (pnputil)...".T();
        ProgressPercent = 5;

        try
        {
            var progress = new Progress<int>(p => ProgressPercent = p);
            var result = await _driverEngine.BackupThirdPartyDriversAsync(customPath, progress);

            ProgressPercent = 100;
            ProgressMessage = result.Message;
            return result;
        }
        catch (Exception ex)
        {
            ProgressMessage = "Driver backup error: " + ex.Message;
            return new DriverBackupResult { Success = false, Message = ex.Message };
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<DriverBackupResult> RestoreDriversAsync(string sourcePath)
    {
        if (IsBusy) return new DriverBackupResult { Success = false, Message = "Engine is currently busy." };
        IsBusy = true;
        ProgressMessage = "Restoring hardware drivers from backup folder...".T();
        ProgressPercent = 5;

        try
        {
            var progress = new Progress<int>(p => ProgressPercent = p);
            var result = await _driverEngine.RestoreDriversFromBackupAsync(sourcePath, progress);

            ProgressPercent = 100;
            ProgressMessage = result.Message;
            return result;
        }
        catch (Exception ex)
        {
            ProgressMessage = "Driver restore error: " + ex.Message;
            return new DriverBackupResult { Success = false, Message = ex.Message };
        }
        finally
        {
            IsBusy = false;
        }
    }
}
