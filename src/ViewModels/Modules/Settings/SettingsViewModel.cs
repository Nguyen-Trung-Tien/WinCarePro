using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using WinCarePro.Core;
using WinCarePro.Core.Models;
using WinCarePro.Database;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Models;
using WinCarePro.Presentation.Controls;
using WinCarePro.Services;
using WinCarePro.Services.Contracts;

namespace WinCarePro.ViewModels;

/// <summary>
/// ViewModel representing application settings, diagnostics, and environment metadata.
/// Provides dynamic version resolution adhering to zero-hardcode directives.
/// </summary>
public class SettingsViewModel : ViewModelBase, IDirtyStateGuard
{
    private readonly IDialogService? _dialogService;
    private bool _hasUnsavedChanges;
    public bool HasUnsavedChanges
    {
        get => _hasUnsavedChanges;
        private set => SetPropertyOnUI(() => _hasUnsavedChanges, v => _hasUnsavedChanges = v, value);
    }

    public SettingsViewModel() : this(null)
    {
    }

    public SettingsViewModel(IDialogService? dialogService = null)
    {
        _dialogService = dialogService ?? App.Services?.GetService<IDialogService>();
    }

    public System.Func<System.Threading.Tasks.Task<bool>>? ConfirmLeaveHandler { get; set; }

    public void MarkDirty() => HasUnsavedChanges = true;
    public void MarkSaved() => HasUnsavedChanges = false;

    public async System.Threading.Tasks.Task<bool> ConfirmLeaveAsync()
    {
        if (!HasUnsavedChanges) return true;

        bool allowLeave = true;
        if (ConfirmLeaveHandler != null)
        {
            allowLeave = await ConfirmLeaveHandler();
        }
        else if (_dialogService != null)
        {
            allowLeave = await _dialogService.ShowConfirmModalAsync(new ConfirmModalOptions(
                Title: "Modal_DirtyGuard_Title".T(),
                Message: "Modal_DirtyGuard_Message".T(),
                ConfirmText: "Modal_DirtyGuard_Discard".T(),
                CancelText: "Cancel".T(),
                IsDanger: true));
        }

        if (allowLeave)
        {
            MarkSaved();
        }
        return allowLeave;
    }

    public async Task<bool> ConfirmResetDefaultsAsync()
    {
        if (_dialogService == null) return true;

        bool confirmed = await _dialogService.ShowConfirmModalAsync(new ConfirmModalOptions(
            Title: "Reset to Factory Defaults?".T(),
            Message: "Are you sure you want to reset all configuration settings to factory defaults? This cannot be undone.".T(),
            ConfirmText: "Reset All".T(),
            CancelText: "Cancel".T(),
            IsDanger: true));

        if (confirmed)
        {
            MarkSaved();
        }
        return confirmed;
    }

    /// <summary>
    /// Dynamically resolved application version using Assembly or Package identity.
    /// Strictly eliminates static hardcoded version strings.
    /// </summary>
    public string AppVersion
    {
        get
        {
            try
            {
                var packageVer = Windows.ApplicationModel.Package.Current.Id.Version;
                return $"v{packageVer.Major}.{packageVer.Minor}.{packageVer.Build}";
            }
            catch
            {
                var asmVer = Assembly.GetExecutingAssembly().GetName().Version;
                return asmVer != null ? $"v{asmVer.Major}.{asmVer.Minor}.{asmVer.Build}" : AppConstants.DisplayVersion;
            }
        }
    }

    /// <summary>
    /// Full badge text including application codename and architecture.
    /// </summary>
    public string SystemBadgeText => AppConstants.SystemBadgeText;

    /// <summary>
    /// Formatted version with codename.
    /// </summary>
    public string VersionWithCodename => $"{AppVersion} {AppConstants.Codename}";

    private readonly List<AuditLogRecord> _allAuditLogs = new();
    public ObservableCollection<AuditLogRecord> FilteredAuditLogs { get; } = new();

    private CancellationTokenSource? _auditCts;
    private bool _isLoadingAuditLogs;
    public bool IsLoadingAuditLogs
    {
        get => _isLoadingAuditLogs;
        private set
        {
            SetPropertyOnUI(() => _isLoadingAuditLogs, v => _isLoadingAuditLogs = v, value);
            OnPropertyChanged(nameof(AuditLogsUiState));
        }
    }

    private string _auditLogFilter = string.Empty;
    public string AuditLogFilter
    {
        get => _auditLogFilter;
        set
        {
            if (_auditLogFilter != value)
            {
                SetPropertyOnUI(() => _auditLogFilter, v => _auditLogFilter = v, value);
                ApplyAuditFilter();
            }
        }
    }

    private bool _hasAuditError;
    private string _auditErrorCode = string.Empty;
    public string AuditErrorCode
    {
        get => _auditErrorCode;
        private set => SetPropertyOnUI(() => _auditErrorCode, v => _auditErrorCode = v, value);
    }

    private string _auditErrorMessage = string.Empty;
    public string AuditErrorMessage
    {
        get => _auditErrorMessage;
        private set => SetPropertyOnUI(() => _auditErrorMessage, v => _auditErrorMessage = v, value);
    }

    private string _auditCorrelationId = string.Empty;
    public string AuditCorrelationId
    {
        get => _auditCorrelationId;
        private set => SetPropertyOnUI(() => _auditCorrelationId, v => _auditCorrelationId = v, value);
    }

    public UiViewState AuditLogsUiState
    {
        get
        {
            if (_hasAuditError) return UiViewState.Error;
            if (_isLoadingAuditLogs && FilteredAuditLogs.Count == 0) return UiViewState.Loading;
            if (_allAuditLogs.Count == 0) return UiViewState.Empty;
            if (FilteredAuditLogs.Count == 0) return UiViewState.FilteredEmpty;
            return UiViewState.Populated;
        }
    }

    private ICommand? _resetAuditFilterCommand;
    public ICommand ResetAuditFilterCommand => _resetAuditFilterCommand ??= new RelayCommand(() => AuditLogFilter = string.Empty);

    private ICommand? _retryAuditLogsCommand;
    public ICommand RetryAuditLogsCommand => _retryAuditLogsCommand ??= new RelayCommand(() => _ = LoadAuditLogsAsync());

    private ICommand? _cancelAuditLogsCommand;
    public ICommand CancelAuditLogsCommand => _cancelAuditLogsCommand ??= new RelayCommand(CancelAuditLogs);

    private ICommand? _openLogsFolderCommand;
    public ICommand OpenLogsFolderCommand => _openLogsFolderCommand ??= new RelayCommand(OpenLogsFolder);

    public async Task LoadAuditLogsAsync()
    {
        if (_isLoadingAuditLogs) return;

        _auditCts?.Cancel();
        _auditCts?.Dispose();
        _auditCts = new CancellationTokenSource();
        var ct = _auditCts.Token;

        _hasAuditError = false;
        AuditErrorCode = string.Empty;
        AuditErrorMessage = string.Empty;
        IsLoadingAuditLogs = true;

        try
        {
            var records = await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                return DbManager.GetRecentAuditLogs(150);
            }, ct);

            ct.ThrowIfCancellationRequested();
            _allAuditLogs.Clear();
            _allAuditLogs.AddRange(records);
            ApplyAuditFilter();
        }
        catch (OperationCanceledException)
        {
            // Cancelled cleanly
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("SettingsViewModel.LoadAuditLogsAsync", ex);
            _hasAuditError = true;
            AuditErrorCode = "DB_AUDIT_LOAD_FAILED";
            AuditErrorMessage = ex.Message;
            AuditCorrelationId = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        }
        finally
        {
            IsLoadingAuditLogs = false;
            RunOnUI(() => OnPropertyChanged(nameof(AuditLogsUiState)));
        }
    }

    public void CancelAuditLogs()
    {
        try { _auditCts?.Cancel(); } catch (ObjectDisposedException) { /* CTS already disposed */ }
    }

    private void ApplyAuditFilter()
    {
        RunOnUI(() =>
        {
            FilteredAuditLogs.Clear();
            string query = (_auditLogFilter ?? string.Empty).Trim();
            var items = string.IsNullOrEmpty(query)
                ? _allAuditLogs
                : _allAuditLogs.Where(x =>
                    x.Module.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    x.Action.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (x.TargetSanitized ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    x.Outcome.Contains(query, StringComparison.OrdinalIgnoreCase));

            foreach (var item in items)
            {
                FilteredAuditLogs.Add(item);
            }
            OnPropertyChanged(nameof(AuditLogsUiState));
        });
    }

    public void OpenLogsFolder()
    {
        try
        {
            string logsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinCarePro",
                "Logs");
            if (!Directory.Exists(logsDir))
            {
                Directory.CreateDirectory(logsDir);
            }
            Process.Start(new ProcessStartInfo
            {
                FileName = logsDir,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("SettingsViewModel.OpenLogsFolder", ex);
        }
    }
}

