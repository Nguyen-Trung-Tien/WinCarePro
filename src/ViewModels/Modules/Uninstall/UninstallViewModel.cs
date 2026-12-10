using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using WinCarePro.Core.Helpers;
using WinCarePro.Engines;
using WinCarePro.Models;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace WinCarePro.ViewModels;

public class UninstallViewModel : ViewModelBase, IDisposable
{
    private readonly DispatcherQueue? _dispatcherQueue;
    private readonly UninstallEngine _uninstallEngine = new();
    private readonly IDialogService _dialogService;
    private readonly EventHandler _languageChangedHandler;
    private readonly Action<string> _outputHandler;
    private readonly Action<int> _progressHandler;
    private CancellationTokenSource? _scanCts;
    private bool _isDisposed;

    private bool _updatingAllAppsFlag;
    private bool _updatingAllLeftoversFlag;

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            SetPropertyOnUI(() => _isBusy, v => _isBusy = v, value);
            OnPropertyChanged(nameof(IsEmptyState));
        }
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

    private string _summaryUninstallText = string.Empty;
    public string SummaryUninstallText
    {
        get => _summaryUninstallText;
        set => SetPropertyOnUI(() => _summaryUninstallText, v => _summaryUninstallText = v, value);
    }

    public bool IsEmptyState => FilteredApps.Count == 0 && !IsBusy;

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
        set
        {
            SetPropertyOnUI(() => _progressPercent, v => _progressPercent = v, value);
            OnPropertyChanged(nameof(ProgressPercentFormatted));
        }
    }
    public string ProgressPercentFormatted => $"{ProgressPercent}%";

    private List<InstalledAppInfo> _allApps = new();
    public ObservableCollection<InstalledAppInfo> FilteredApps { get; } = new();
    public ObservableCollection<LeftoverItem> Leftovers { get; } = new();

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set
        {
            SetPropertyOnUI(() => _searchText, v => 
            {
                _searchText = v;
                ApplyAppFilter();
            }, value);
        }
    }

    private bool _isAllAppsSelected;
    public bool IsAllAppsSelected
    {
        get => _isAllAppsSelected;
        set
        {
            SetPropertyOnUI(() => _isAllAppsSelected, v => 
            {
                _isAllAppsSelected = v;
                if (!_updatingAllAppsFlag)
                {
                    _updatingAllAppsFlag = true;
                    try
                    {
                        foreach (var app in FilteredApps)
                        {
                            app.IsSelected = v;
                        }
                    }
                    finally
                    {
                        _updatingAllAppsFlag = false;
                    }
                }
            }, value);
        }
    }

    private bool _isAllLeftoversSelected = true;
    public bool IsAllLeftoversSelected
    {
        get => _isAllLeftoversSelected;
        set
        {
            SetPropertyOnUI(() => _isAllLeftoversSelected, v => 
            {
                _isAllLeftoversSelected = v;
                if (!_updatingAllLeftoversFlag)
                {
                    _updatingAllLeftoversFlag = true;
                    try
                    {
                        foreach (var item in Leftovers)
                        {
                            item.IsSelected = v;
                        }
                    }
                    finally
                    {
                        _updatingAllLeftoversFlag = false;
                    }
                }
            }, value);
        }
    }

    private void UpdateIsAllAppsSelectedState()
    {
        if (_updatingAllAppsFlag) return;
        _updatingAllAppsFlag = true;
        try
        {
            IsAllAppsSelected = FilteredApps.Count > 0 && FilteredApps.All(x => x.IsSelected);
        }
        finally
        {
            _updatingAllAppsFlag = false;
        }
    }

    private void UpdateIsAllLeftoversSelectedState()
    {
        if (_updatingAllLeftoversFlag) return;
        _updatingAllLeftoversFlag = true;
        try
        {
            IsAllLeftoversSelected = Leftovers.Count > 0 && Leftovers.All(x => x.IsSelected);
        }
        finally
        {
            _updatingAllLeftoversFlag = false;
        }
    }

    private int _uninstallStep = 0;
    public int UninstallStep
    {
        get => _uninstallStep;
        set => SetPropertyOnUI(() => _uninstallStep, v => _uninstallStep = v, value);
    }

    private string _leftoversSizeFormatted = "0 B";
    public string LeftoversSizeFormatted
    {
        get => _leftoversSizeFormatted;
        set => SetPropertyOnUI(() => _leftoversSizeFormatted, v => _leftoversSizeFormatted = v, value);
    }

    // New Sorting, Filtering, Selection and Statistics properties
    private int _selectedSortIndex = 0;
    public int SelectedSortIndex
    {
        get => _selectedSortIndex;
        set
        {
            SetPropertyOnUI(() => _selectedSortIndex, v => 
            {
                _selectedSortIndex = v;
                ApplyAppFilter();
            }, value);
        }
    }

    private int _selectedFilterIndex = 0;
    public int SelectedFilterIndex
    {
        get => _selectedFilterIndex;
        set
        {
            SetPropertyOnUI(() => _selectedFilterIndex, v => 
            {
                _selectedFilterIndex = v;
                ApplyAppFilter();
            }, value);
        }
    }

    private InstalledAppInfo? _selectedApp;
    public InstalledAppInfo? SelectedApp
    {
        get => _selectedApp;
        set
        {
            SetPropertyOnUI(() => _selectedApp, v => 
            {
                _selectedApp = v;
                IsSelectedAppNotNull = v != null;
            }, value);
        }
    }

    private bool _isSelectedAppNotNull;
    public bool IsSelectedAppNotNull
    {
        get => _isSelectedAppNotNull;
        set => SetPropertyOnUI(() => _isSelectedAppNotNull, v => _isSelectedAppNotNull = v, value);
    }

    private int _totalAppsCount;
    public int TotalAppsCount
    {
        get => _totalAppsCount;
        set => SetPropertyOnUI(() => _totalAppsCount, v => _totalAppsCount = v, value);
    }

    private string _totalAppsSizeFormatted = "0 B";
    public string TotalAppsSizeFormatted
    {
        get => _totalAppsSizeFormatted;
        set => SetPropertyOnUI(() => _totalAppsSizeFormatted, v => _totalAppsSizeFormatted = v, value);
    }

    private int _desktopAppsCount;
    public int DesktopAppsCount
    {
        get => _desktopAppsCount;
        set => SetPropertyOnUI(() => _desktopAppsCount, v => _desktopAppsCount = v, value);
    }

    private int _storeAppsCount;
    public int StoreAppsCount
    {
        get => _storeAppsCount;
        set => SetPropertyOnUI(() => _storeAppsCount, v => _storeAppsCount = v, value);
    }

    private int _largeAppsCount;
    public int LargeAppsCount
    {
        get => _largeAppsCount;
        set => SetPropertyOnUI(() => _largeAppsCount, v => _largeAppsCount = v, value);
    }

    private int _bloatwareAppsCount;
    public int BloatwareAppsCount
    {
        get => _bloatwareAppsCount;
        set
        {
            SetPropertyOnUI(() => _bloatwareAppsCount, v => _bloatwareAppsCount = v, value);
            OnPropertyChanged(nameof(IsBloatwareDetected));
        }
    }

    public bool IsBloatwareDetected => BloatwareAppsCount > 0;

    private bool _hasSelectedApps;
    public bool HasSelectedApps
    {
        get => _hasSelectedApps;
        set => SetPropertyOnUI(() => _hasSelectedApps, v => _hasSelectedApps = v, value);
    }

    private int _selectedAppsCount;
    public int SelectedAppsCount
    {
        get => _selectedAppsCount;
        set => SetPropertyOnUI(() => _selectedAppsCount, v => _selectedAppsCount = v, value);
    }

    private string _selectedAppsSizeFormatted = "0 B";
    public string SelectedAppsSizeFormatted
    {
        get => _selectedAppsSizeFormatted;
        set => SetPropertyOnUI(() => _selectedAppsSizeFormatted, v => _selectedAppsSizeFormatted = v, value);
    }

    public int LeftoversCount => Leftovers.Count;

    public UninstallViewModel()
    {
        _dispatcherQueue = SafeGetDispatcherQueue();
        DispatcherQueueInstance = _dispatcherQueue;
        _dialogService = App.Services?.GetService<IDialogService>() ?? new WinCarePro.Services.Implementations.DialogService();

        _outputHandler = msg => _dispatcherQueue?.TryEnqueue(() => ProgressMessage = msg.T());
        var progressThrottle = new WinCarePro.Core.Helpers.ProgressThrottle(120);
        _progressHandler = pct =>
        {
            if (progressThrottle.ShouldDispatch(pct))
            {
                _dispatcherQueue?.TryEnqueue(() => ProgressPercent = pct);
            }
        };

        _uninstallEngine.OutputReceived += _outputHandler;
        _uninstallEngine.ProgressChanged += _progressHandler;

        _languageChangedHandler = (s, e) =>
        {
            _dispatcherQueue?.TryEnqueue(() =>
            {
                if (_isDisposed) return;
                ProgressMessage = "Ready".T();
                ApplyAppFilter();
            });
        };
        TranslationManager.Instance.LanguageChanged += _languageChangedHandler;

        // Lazy initialization: apps are loaded once or on manual click, preventing repeated registry thrashing
        if (_allApps.Count == 0 && !IsBusy)
        {
            _ = ScanAppsAsync();
        }
    }

    public void CancelScan()
    {
        try
        {
            _scanCts?.Cancel();
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallViewModel.CancelScan", ex);
        }
        IsBusy = false;
        SetOperationState(OperationState.Idle);
    }

    public async Task ScanAppsAsync()
    {
        if (IsBusy) return;
        int reqVersion = NextRequestVersion();

        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();
        var token = _scanCts.Token;

        IsBusy = true;
        SetOperationState(OperationState.Running);
        ProgressPercent = 10;
        ProgressMessage = "Scanning registry for installed applications...".T();

        try
        {
            var apps = await Task.Run(() => _uninstallEngine.ScanInstalledApps(token), token);
            if (token.IsCancellationRequested || _isDisposed || !IsCurrentRequestVersion(reqVersion)) return;
            ProgressPercent = 80;

            RunOnUI(() =>
            {
                if (token.IsCancellationRequested || _isDisposed || !IsCurrentRequestVersion(reqVersion))
                {
                    IsBusy = false;
                    SetOperationState(OperationState.Idle);
                    return;
                }
                FilteredApps.Clear();
                _allApps.Clear();
                _allApps = apps;
                UpdateStatistics();
                ApplyAppFilter();
                ProgressPercent = 100;
                ProgressMessage = string.Format("Loaded {0} applications.".T(), _allApps.Count);
                IsBusy = false;
                SetOperationState(OperationState.Completed);
            });
        }
        catch (OperationCanceledException)
        {
            RunOnUI(() =>
            {
                ProgressMessage = "Scan cancelled.".T();
                IsBusy = false;
                SetOperationState(OperationState.Idle);
            });
        }
        catch (Exception ex)
        {
            RunOnUI(() =>
            {
                ProgressMessage = "Scan failed:".T() + " " + ex.Message;
                IsBusy = false;
                SetOperationState(OperationState.Failed);
            });
        }
        finally
        {
            RunOnUI(() =>
            {
                IsBusy = false;
                if (token.IsCancellationRequested || _isDisposed)
                {
                    SetOperationState(OperationState.Idle);
                }
                OnPropertyChanged(nameof(IsEmptyState));
            });
        }
    }

    private void UpdateStatistics()
    {
        TotalAppsCount = _allApps.Count;
        DesktopAppsCount = _allApps.Count(x => !x.IsStoreApp);
        StoreAppsCount = _allApps.Count(x => x.IsStoreApp);
        LargeAppsCount = _allApps.Count(x => x.IsLargeApp);
        BloatwareAppsCount = _allApps.Count(x => x.IsBloatware);
        
        long totalBytes = _allApps.Sum(x => x.SizeBytes);
        TotalAppsSizeFormatted = FormatHelper.FormatBytes(totalBytes);
    }

    public void SelectAllBloatware()
    {
        SelectedFilterIndex = 4;
        foreach (var app in _allApps)
        {
            app.IsSelected = app.IsBloatware;
        }
        UpdateIsAllAppsSelectedState();
        UpdateSelectionMetrics();
        UpdateCollectionState(_allApps.Count, FilteredApps.Count,
            !string.IsNullOrWhiteSpace(SearchText) || SelectedFilterIndex != 0);
    }

    private void UpdateSelectionMetrics()
    {
        SelectedAppsCount = _allApps.Count(x => x.IsSelected);
        HasSelectedApps = SelectedAppsCount > 0;
        long selectedBytes = _allApps.Where(x => x.IsSelected).Sum(x => x.SizeBytes);
        SelectedAppsSizeFormatted = FormatHelper.FormatBytes(selectedBytes);
    }

    private void ApplyAppFilter()
    {
        FilteredApps.Clear();
        var query = SearchText.Trim();
        var list = _allApps.AsEnumerable();

        // 1. Search filter
        if (!string.IsNullOrEmpty(query))
        {
            list = list.Where(x => x.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) || 
                                   x.Publisher.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                   x.Version.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                   (!string.IsNullOrEmpty(x.InstallLocation) && x.InstallLocation.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
                                   (!string.IsNullOrEmpty(x.RegistryKeyName) && x.RegistryKeyName.Contains(query, StringComparison.OrdinalIgnoreCase)));
        }

        // 2. Type filter
        // 0 = All, 1 = Desktop, 2 = Store, 3 = Large Apps (>500 MB), 4 = Bloatware / Junk, 5 = Rarely / Least Used
        if (SelectedFilterIndex == 1)
        {
            list = list.Where(x => !x.IsStoreApp);
        }
        else if (SelectedFilterIndex == 2)
        {
            list = list.Where(x => x.IsStoreApp);
        }
        else if (SelectedFilterIndex == 3)
        {
            list = list.Where(x => x.IsLargeApp);
        }
        else if (SelectedFilterIndex == 4)
        {
            list = list.Where(x => x.IsBloatware);
        }
        else if (SelectedFilterIndex == 5)
        {
            list = list.Where(x => x.IsRarelyUsed);
        }

        // 3. Sorting
        // 0 = Name A-Z, 1 = Name Z-A, 2 = Size Max-Min, 3 = Size Min-Max, 4 = Install Date Newest, 5 = Install Date Oldest
        list = SelectedSortIndex switch
        {
            1 => list.OrderByDescending(x => x.DisplayName),
            2 => list.OrderByDescending(x => x.SizeBytes),
            3 => list.OrderBy(x => x.SizeBytes),
            4 => list.OrderByDescending(x => string.IsNullOrEmpty(x.InstallDate) ? "0000-00-00" : x.InstallDate),
            5 => list.OrderBy(x => string.IsNullOrEmpty(x.InstallDate) ? "9999-99-99" : x.InstallDate),
            _ => list.OrderBy(x => x.DisplayName)
        };

        foreach (var app in list)
        {
            app.PropertyChanged -= OnAppPropertyChanged;
            app.PropertyChanged += OnAppPropertyChanged;
            FilteredApps.Add(app);
        }

        UpdateSelectionMetrics();
        UpdateCollectionState(_allApps.Count, FilteredApps.Count,
            !string.IsNullOrWhiteSpace(SearchText) || SelectedFilterIndex != 0);

        if (FilteredApps.Count > 0)
        {
            if (SelectedApp == null || !FilteredApps.Contains(SelectedApp))
            {
                SelectedApp = FilteredApps[0];
            }
        }
        else
        {
            SelectedApp = null;
        }

        UpdateIsAllAppsSelectedState();
        OnPropertyChanged(nameof(IsEmptyState));
    }

    private void OnAppPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InstalledAppInfo.IsSelected))
        {
            UpdateSelectionMetrics();
        UpdateCollectionState(_allApps.Count, FilteredApps.Count,
            !string.IsNullOrWhiteSpace(SearchText) || SelectedFilterIndex != 0);
            UpdateIsAllAppsSelectedState();
        }
    }

    public async Task UninstallAppAsync(InstalledAppInfo app)
    {
        UninstallStep = 1;
        IsBusy = true;
        SetOperationState(OperationState.Running);
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();
        var token = _scanCts.Token;

        try
        {
            ProgressPercent = 10;
            ProgressMessage = string.Format("Uninstalling {0}...".T(), app.DisplayName);

            bool uninstalled = await _uninstallEngine.RunStandardUninstallerAsync(app);
            if (token.IsCancellationRequested || _isDisposed) return;

            if (!uninstalled)
            {
                IsBusy = false;
                UninstallStep = 0;
                bool force = await _dialogService.ShowForceUninstallPromptAsync(app.DisplayName);
                if (token.IsCancellationRequested || _isDisposed) return;
                if (force)
                {
                    foreach (var a in _allApps)
                    {
                        a.IsSelected = false;
                    }
                    app.IsSelected = true;
                    await UninstallSelectedAppsAsync(forceUninstall: true);
                }
                else
                {
                    _ = ScanAppsAsync();
                }
                return;
            }

            ProgressPercent = 60;
            ProgressMessage = string.Format("Scanning leftovers for {0}...".T(), app.DisplayName);

            var leftoverList = await Task.Run(() => _uninstallEngine.ScanLeftovers(app, token), token);
            if (token.IsCancellationRequested || _isDisposed) return;

            IsBusy = false;

            RunOnUI(() =>
            {
                if (token.IsCancellationRequested || _isDisposed)
                {
                    IsBusy = false;
                    SetOperationState(OperationState.Idle);
                    return;
                }
                Leftovers.Clear();
                foreach (var item in leftoverList)
                {
                    item.PropertyChanged += (s, e) =>
                    {
                        if (e.PropertyName == nameof(LeftoverItem.IsSelected))
                        {
                            UpdateLeftoversSize();
                            UpdateIsAllLeftoversSelectedState();
                        }
                    };
                    Leftovers.Add(item);
                }

                UpdateLeftoversSize();
                UpdateIsAllLeftoversSelectedState();
                ProgressPercent = 100;

                if (Leftovers.Count > 0)
                {
                    UninstallStep = 2;
                    ProgressMessage = string.Format("Scanned {0} leftover items.".T(), Leftovers.Count);
                }
                else
                {
                    UninstallStep = 0;
                    ProgressMessage = "Successfully uninstalled. No leftovers found.".T();
                    _ = ScanAppsAsync();
                }
            });
        }
        catch (OperationCanceledException)
        {
            RunOnUI(() =>
            {
                ProgressMessage = "Uninstallation cancelled.".T();
                IsBusy = false;
                UninstallStep = 0;
                SetOperationState(OperationState.Idle);
            });
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallViewModel.UninstallAppAsync", ex);
            RunOnUI(() =>
            {
                ProgressMessage = "Uninstallation failed:".T() + " " + ex.Message;
                IsBusy = false;
                UninstallStep = 0;
                SetOperationState(OperationState.Failed);
            });
        }
        finally
        {
            RunOnUI(() =>
            {
                if (token.IsCancellationRequested || _isDisposed || UninstallStep != 2)
                {
                    IsBusy = false;
                    if (UninstallStep != 2) UninstallStep = 0;
                    SetOperationState(OperationState.Idle);
                }
                OnPropertyChanged(nameof(IsEmptyState));
            });
        }
    }

    // New Queue/Batch Uninstall (supporting both Standard and Force Mode)
    public async Task UninstallSelectedAppsAsync(bool forceUninstall = false)
    {
        var selected = _allApps.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) return;

        UninstallStep = 1;
        IsBusy = true;
        SetOperationState(OperationState.Running);
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();
        var token = _scanCts.Token;
        
        var allLeftovers = new List<LeftoverItem>();
        int count = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            await _dialogService.ShowProgressModalAsync(
                new ProgressModalOptions(
                    forceUninstall ? "Modal_ForceUninstall_Title".T() : "Modal_Uninstall_Title".T(),
                    "Preparing...".T(),
                    IsIndeterminate: false,
                    AllowCancel: true,
                    BlockLightDismiss: true),
                async (progress, modalCt) =>
                {
                    using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, modalCt);
                    var runToken = linked.Token;

                    foreach (var app in selected)
                    {
                        runToken.ThrowIfCancellationRequested();
                        if (_isDisposed) return;
                        count++;
                        double pct = (double)(count - 1) / selected.Count * 100.0;

                        if (forceUninstall)
                        {
                            string msg = string.Format("Force uninstalling {0} ({1}/{2})...".T(), app.DisplayName, count, selected.Count);
                            ProgressMessage = msg;
                            progress.Report(new DialogProgressUpdate(pct, msg, app.DisplayName));
                            if (app.IsStoreApp)
                            {
                                await _uninstallEngine.UninstallStoreAppAsync(app.UninstallString, runToken);
                            }
                            else
                            {
                                await Task.Delay(500, runToken);
                            }
                        }
                        else
                        {
                            string msg = string.Format("Uninstalling {0} ({1}/{2})...".T(), app.DisplayName, count, selected.Count);
                            ProgressMessage = msg;
                            progress.Report(new DialogProgressUpdate(pct, msg, app.DisplayName));
                            await _uninstallEngine.RunStandardUninstallerAsync(app, runToken);
                        }

                        runToken.ThrowIfCancellationRequested();
                        if (_isDisposed) return;
                        string scanMsg = string.Format("Scanning leftovers for {0}...".T(), app.DisplayName);
                        ProgressMessage = scanMsg;
                        progress.Report(new DialogProgressUpdate(pct + (50.0 / selected.Count), scanMsg, app.DisplayName));
                        var leftoverList = await Task.Run(() => _uninstallEngine.ScanLeftovers(app, runToken), runToken);
                        allLeftovers.AddRange(leftoverList);
                    }
                });

            if (token.IsCancellationRequested || _isDisposed) return;
            IsBusy = false;

            RunOnUI(() =>
            {
                if (token.IsCancellationRequested || _isDisposed)
                {
                    IsBusy = false;
                    SetOperationState(OperationState.Idle);
                    return;
                }
                Leftovers.Clear();
                // Filter unique path leftovers to prevent duplicate deletions
                var uniqueLeftovers = allLeftovers.GroupBy(x => x.Path.ToLower()).Select(g => g.First()).ToList();

                foreach (var item in uniqueLeftovers)
                {
                    item.PropertyChanged += (s, e) =>
                    {
                        if (e.PropertyName == nameof(LeftoverItem.IsSelected))
                        {
                            UpdateLeftoversSize();
                            UpdateIsAllLeftoversSelectedState();
                        }
                    };
                    Leftovers.Add(item);
                }

                UpdateLeftoversSize();
                UpdateIsAllLeftoversSelectedState();
                ProgressPercent = 100;

                if (Leftovers.Count > 0)
                {
                    UninstallStep = 2;
                    ProgressMessage = string.Format("Scanned {0} leftover items.".T(), Leftovers.Count);
                }
                else
                {
                    UninstallStep = 0;
                    ProgressMessage = "Batch uninstall completed successfully. No leftovers found.".T();
                    _ = ScanAppsAsync();
                    _ = _dialogService.ShowSuccessModalAsync(new SuccessModalOptions(
                        Title: "Modal_UninstallSuccess_Title".T(),
                        Message: "Batch uninstall completed successfully. No leftovers found.".T(),
                        ItemsCount: selected.Count,
                        Duration: sw.Elapsed));
                }
            });
        }
        catch (OperationCanceledException)
        {
            RunOnUI(() =>
            {
                ProgressMessage = "Operation cancelled.".T();
                IsBusy = false;
                UninstallStep = 0;
                SetOperationState(OperationState.Idle);
            });
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallViewModel.UninstallSelectedAppsAsync", ex);
            RunOnUI(() =>
            {
                ProgressMessage = "Batch uninstallation encountered an error:".T() + " " + ex.Message;
                IsBusy = false;
                UninstallStep = 0;
                SetOperationState(OperationState.Failed);
            });
            await _dialogService.ShowAlertModalAsync(new AlertModalOptions(
                Title: "Modal_OperationFailed_Title".T(),
                Message: ex.Message,
                ErrorCode: Core.Models.ErrorCodes.InternalUnexpected,
                CorrelationId: WinCarePro.Infrastructure.Logging.CrashLogger.CurrentCorrelationId));
        }
        finally
        {
            RunOnUI(() =>
            {
                if (token.IsCancellationRequested || _isDisposed || UninstallStep != 2)
                {
                    IsBusy = false;
                    if (UninstallStep != 2) UninstallStep = 0;
                    SetOperationState(OperationState.Idle);
                }
                OnPropertyChanged(nameof(IsEmptyState));
            });
        }
    }

    public async Task DeleteLeftoversAsync()
    {
        if (Leftovers.Count == 0) return;
        IsBusy = true;
        SetOperationState(OperationState.Running);
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();
        var token = _scanCts.Token;
        ProgressMessage = "Deleting leftover components...".T();

        try
        {
            var selectedItems = Leftovers.Where(x => x.IsSelected).ToList();
            int deleted = await _uninstallEngine.DeleteLeftoversAsync(selectedItems, token);
            if (token.IsCancellationRequested || _isDisposed) return;
            
            RunOnUI(() =>
            {
                if (token.IsCancellationRequested || _isDisposed)
                {
                    IsBusy = false;
                    SetOperationState(OperationState.Idle);
                    return;
                }
                ProgressPercent = 100;
                ProgressMessage = string.Format("Cleaned {0} leftover files and registry entries.".T(), deleted);
                SummaryUninstallText = string.Format("Leftovers Purged: Cleaned {0} remnant files and registry keys safely.".T(), deleted);
                IsSummaryCardVisible = true;
                IsBusy = false;
                UninstallStep = 0;
                _ = ScanAppsAsync();
            });
        }
        catch (OperationCanceledException)
        {
            RunOnUI(() =>
            {
                ProgressMessage = "Leftover deletion cancelled.".T();
                IsBusy = false;
                SetOperationState(OperationState.Idle);
            });
        }
        catch (Exception ex)
        {
            RunOnUI(() =>
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallViewModel.DeleteLeftoversAsync", ex);
                ProgressMessage = "Error deleting leftovers:".T() + " " + ex.Message;
                IsBusy = false;
                SetOperationState(OperationState.Failed);
            });
        }
        finally
        {
            RunOnUI(() =>
            {
                IsBusy = false;
                UninstallStep = 0;
                SetOperationState(OperationState.Idle);
                OnPropertyChanged(nameof(IsEmptyState));
            });
        }
    }

    public void CancelLeftovers()
    {
        UninstallStep = 0;
        ProgressMessage = "Leftover deletion cancelled.".T();
        _ = ScanAppsAsync();
    }

    private void UpdateLeftoversSize()
    {
        long bytes = Leftovers.Where(x => x.IsSelected && x.Type != LeftoverType.RegistryKey && x.Type != LeftoverType.RegistryValue).Sum(x => x.SizeBytes);
        LeftoversSizeFormatted = FormatHelper.FormatBytes(bytes);
    }

    // UI Action Link Helpers
    public void OpenSelectedAppFolder()
    {
        if (SelectedApp == null) return;
        string path = SelectedApp.InstallLocation;
        if (string.IsNullOrEmpty(path) || !WinCarePro.Infrastructure.Security.InputSanitizer.IsValidLocalPath(path)) return;
        
        try
        {
            bool isFile = File.Exists(path);
            bool success = WinCarePro.Core.Helpers.ProcessRunner.OpenInExplorer(path, selectFile: isFile);
            if (!success)
            {
                ProgressMessage = "Error opening folder:".T() + " " + path;
            }
        }
        catch (Exception ex)
        {
            ProgressMessage = "Error opening folder:".T() + " " + ex.Message;
        }
    }

    public void OpenSelectedAppRegistry()
    {
        if (SelectedApp == null) return;
        string hive = SelectedApp.Hive;
        string path = SelectedApp.RegistryPath;
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            string fullPath = System.IO.Path.Combine(hive, path);
            fullPath = fullPath.Replace("HKLM", "HKEY_LOCAL_MACHINE")
                               .Replace("HKCU", "HKEY_CURRENT_USER");
                               
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit", true);
            if (key != null)
            {
                key.SetValue("LastKey", fullPath);
            }
            
            WinCarePro.Core.Helpers.ShellLauncher.OpenRegedit("UninstallViewModel.OpenInRegistry");
        }
        catch (Exception ex)
        {
            ProgressMessage = "Error opening registry:".T() + " " + ex.Message;
        }
    }

    public void SearchSelectedAppOnline()
    {
        if (SelectedApp == null) return;
        try
        {
            string query = Uri.EscapeDataString($"{SelectedApp.DisplayName} {SelectedApp.Publisher}");
            string url = $"https://www.google.com/search?q={query}";
            WinCarePro.Core.Helpers.ShellLauncher.OpenUrl(url, "UninstallViewModel.SearchSelectedAppOnline");
        }
        catch (Exception ex)
        {
            ProgressMessage = "Error searching online:".T() + " " + ex.Message;
        }
    }

    private System.Windows.Input.ICommand? _scanAppsCommand;
    public System.Windows.Input.ICommand ScanAppsCommand => _scanAppsCommand ??= new CommunityToolkit.Mvvm.Input.AsyncRelayCommand(ScanAppsAsync);

    private System.Windows.Input.ICommand? _cancelScanCommand;
    public System.Windows.Input.ICommand CancelScanCommand => _cancelScanCommand ??= new CommunityToolkit.Mvvm.Input.RelayCommand(CancelScan);

    private System.Windows.Input.ICommand? _resetFiltersCommand;
    public System.Windows.Input.ICommand ResetFiltersCommand => _resetFiltersCommand ??= new CommunityToolkit.Mvvm.Input.RelayCommand(ResetFilters);

    public void ResetFilters()
    {
        SearchText = string.Empty;
        SelectedFilterIndex = 0;
        SelectedSortIndex = 0;
        ApplyAppFilter();
    }

    public void InvertSelection()
    {
        foreach (var app in FilteredApps)
        {
            app.IsSelected = !app.IsSelected;
        }
        UpdateSelectionMetrics();
        UpdateCollectionState(_allApps.Count, FilteredApps.Count,
            !string.IsNullOrWhiteSpace(SearchText) || SelectedFilterIndex != 0);
        UpdateIsAllAppsSelectedState();
    }

    public void DeselectAllApps()
    {
        foreach (var app in _allApps)
        {
            app.IsSelected = false;
        }
        UpdateSelectionMetrics();
        UpdateCollectionState(_allApps.Count, FilteredApps.Count,
            !string.IsNullOrWhiteSpace(SearchText) || SelectedFilterIndex != 0);
        UpdateIsAllAppsSelectedState();
    }

    public string GetSelectedAppDetailsText()
    {
        if (SelectedApp == null) return string.Empty;
        return $"Application: {SelectedApp.DisplayName}\n" +
               $"Publisher: {SelectedApp.Publisher}\n" +
               $"Version: {SelectedApp.Version}\n" +
               $"Install Date: {SelectedApp.InstallDate}\n" +
               $"Size: {SelectedApp.SizeFormatted}\n" +
               $"Install Location: {SelectedApp.InstallLocation}\n" +
               $"Registry Path: {SelectedApp.Hive}\\{SelectedApp.RegistryPath}\n" +
               $"Type: {(SelectedApp.IsStoreApp ? "Store App" : "Desktop App")}";
    }

    public string ExportAppsListToCsv()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("DisplayName,Publisher,Version,InstallDate,SizeFormatted,InstallLocation,Type");
        foreach (var app in _allApps)
        {
            string type = app.IsStoreApp ? "Store" : "Desktop";
            sb.AppendLine($"\"{EscapeCsv(app.DisplayName)}\",\"{EscapeCsv(app.Publisher)}\",\"{EscapeCsv(app.Version)}\",\"{app.InstallDate}\",\"{app.SizeFormatted}\",\"{EscapeCsv(app.InstallLocation)}\",\"{type}\"");
        }
        return sb.ToString();
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value.Replace("\"", "\"\"");
    }

    public void Initialize()
    {
        _isDisposed = false;
        _uninstallEngine.OutputReceived -= _outputHandler;
        _uninstallEngine.OutputReceived += _outputHandler;
        _uninstallEngine.ProgressChanged -= _progressHandler;
        _uninstallEngine.ProgressChanged += _progressHandler;
        TranslationManager.Instance.LanguageChanged -= _languageChangedHandler;
        TranslationManager.Instance.LanguageChanged += _languageChangedHandler;
    }

    public void Cleanup()
    {
        _uninstallEngine.OutputReceived -= _outputHandler;
        _uninstallEngine.ProgressChanged -= _progressHandler;
        TranslationManager.Instance.LanguageChanged -= _languageChangedHandler;

        try
        {
            _scanCts?.Cancel();
            _scanCts?.Dispose();
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("UninstallViewModel.Cleanup", ex);
        }
        _scanCts = null;
        IsBusy = false;
        SetOperationState(OperationState.Idle);
    }

    public void Dispose()
    {
        _isDisposed = true;
        Cleanup();
    }
}
