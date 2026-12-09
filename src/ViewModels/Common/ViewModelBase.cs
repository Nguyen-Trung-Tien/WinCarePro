using System;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using CommunityToolkit.Mvvm.ComponentModel;
using WinCarePro.Core.Models;
using WinCarePro.Services;

namespace WinCarePro.ViewModels;

public class ViewModelBase : ObservableObject
{
    protected DispatcherQueue? DispatcherQueueInstance { get; set; } = App.MainDispatcherQueue;

    private OperationState _currentOperationState = OperationState.Idle;
    public OperationState CurrentOperationState
    {
        get => _currentOperationState;
        set
        {
            if (_currentOperationState != value)
            {
                SetPropertyOnUI(() => _currentOperationState, v => _currentOperationState = v, value);
                OnPropertyChanged(nameof(OperationStateText));
                OnPropertyChanged(nameof(IsOperationActive));
                OnPropertyChanged(nameof(CanStartOperation));
            }
        }
    }

    public string OperationStateText => CurrentOperationState switch
    {
        OperationState.Idle => "Idle".T(),
        OperationState.Preparing => "Preparing".T(),
        OperationState.Running => "Running".T(),
        OperationState.Cancelling => "Cancelling".T(),
        OperationState.Completed => "Completed".T(),
        OperationState.Failed => "Failed".T(),
        _ => "Idle".T()
    };

    public bool IsOperationActive => CurrentOperationState is OperationState.Preparing or OperationState.Running or OperationState.Cancelling;
    public bool CanStartOperation => CurrentOperationState is OperationState.Idle or OperationState.Completed or OperationState.Failed;

    public void SetOperationState(OperationState state)
    {
        CurrentOperationState = state;
    }


    private int _activeRequestVersion = 0;

    /// <summary>
    /// Thread-safe increment of active request sequence number.
    /// Used by ViewModels to invalidate lagging responses and prevent race conditions.
    /// </summary>
    public int NextRequestVersion() => System.Threading.Interlocked.Increment(ref _activeRequestVersion);

    /// <summary>
    /// Checks whether the captured version is still the latest active request.
    /// </summary>
    public bool IsCurrentRequestVersion(int version) => Volatile.Read(ref _activeRequestVersion) == version;

    public static DispatcherQueue? SafeGetDispatcherQueue()
    {
        try
        {
            return DispatcherQueue.GetForCurrentThread() ?? App.MainDispatcherQueue;
        }
        catch
        {
            return App.MainDispatcherQueue;
        }
    }

    protected void SetPropertyOnUI<T>(Func<T> getter, Action<T> setter, T value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (Equals(getter(), value)) return;

        var dispatcher = DispatcherQueueInstance ?? App.MainDispatcherQueue;
        if (dispatcher != null && !dispatcher.HasThreadAccess)
        {
            T localValue = value;
            try
            {
                dispatcher.TryEnqueue(() =>
                {
                    try
                    {
                        if (!Equals(getter(), localValue))
                        {
                            setter(localValue);
                            OnPropertyChanged(propertyName);
                        }
                    }
                    catch (Exception ex)
                    {
                        Infrastructure.Logging.CrashLogger.LogException($"ViewModelBase.SetPropertyOnUI({propertyName})", ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException($"ViewModelBase.DispatcherEnqueue({propertyName})", ex);
            }
        }
        else
        {
            try
            {
                setter(value);
                OnPropertyChanged(propertyName);
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException($"ViewModelBase.SetPropertyDirect({propertyName})", ex);
            }
        }
    }

    protected Task<T> RunOnUIAsync<T>(Func<Task<T>> action)
    {
        var dispatcher = DispatcherQueueInstance ?? App.MainDispatcherQueue;
        if (dispatcher == null || dispatcher.HasThreadAccess)
        {
            return action();
        }

        var tcs = new TaskCompletionSource<T>();
        bool queued = dispatcher.TryEnqueue(async () =>
        {
            try
            {
                var result = await action();
                tcs.SetResult(result);
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        if (!queued)
        {
            tcs.SetException(new InvalidOperationException("Failed to queue operation on UI thread."));
        }

        return tcs.Task;
    }

    protected Task RunOnUIAsync(Func<Task> action)
    {
        var dispatcher = DispatcherQueueInstance ?? App.MainDispatcherQueue;
        if (dispatcher == null || dispatcher.HasThreadAccess)
        {
            return action();
        }

        var tcs = new TaskCompletionSource();
        bool queued = dispatcher.TryEnqueue(async () =>
        {
            try
            {
                await action();
                tcs.SetResult();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        if (!queued)
        {
            tcs.SetException(new InvalidOperationException("Failed to queue operation on UI thread."));
        }

        return tcs.Task;
    }

    protected Task RunOnUIActionAsync(Action action)
    {
        var dispatcher = DispatcherQueueInstance ?? App.MainDispatcherQueue;
        if (dispatcher == null || dispatcher.HasThreadAccess)
        {
            action();
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource();
        bool queued = dispatcher.TryEnqueue(() =>
        {
            try
            {
                action();
                tcs.SetResult();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        if (!queued)
        {
            tcs.SetException(new InvalidOperationException("Failed to queue operation on UI thread."));
        }

        return tcs.Task;
    }

    public void RunOnUI(Action action)
    {
        var dispatcher = DispatcherQueueInstance ?? App.MainDispatcherQueue;
        if (dispatcher == null || dispatcher.HasThreadAccess)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("ViewModelBase.RunOnUI.Direct", ex);
            }
            return;
        }

        try
        {
            dispatcher.TryEnqueue(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Infrastructure.Logging.CrashLogger.LogException("ViewModelBase.RunOnUI.Enqueued", ex);
                }
            });
        }
        catch (Exception ex)
        {
            Infrastructure.Logging.CrashLogger.LogException("ViewModelBase.RunOnUI.TryEnqueue", ex);
        }
    }

    private EventHandler? _vmLanguageChangedHandler;

    /// <summary>
    /// Subscribes to live language changes so dynamic localized properties refresh immediately.
    /// Always pair with UnsubscribeLanguageChanged() in Cleanup/Unloaded.
    /// </summary>
    protected void SubscribeLanguageChanged()
    {
        if (_vmLanguageChangedHandler == null)
        {
            _vmLanguageChangedHandler = (_, _) => RunOnUI(() =>
            {
                OnPropertyChanged(nameof(OperationStateText));
                OnLanguageChanged();
            });
        }
        TranslationManager.Instance.LanguageChanged -= _vmLanguageChangedHandler;
        TranslationManager.Instance.LanguageChanged += _vmLanguageChangedHandler;
    }

    /// <summary>
    /// Detaches the live language change handler to prevent memory leaks.
    /// </summary>
    protected void UnsubscribeLanguageChanged()
    {
        if (_vmLanguageChangedHandler != null)
        {
            TranslationManager.Instance.LanguageChanged -= _vmLanguageChangedHandler;
        }
    }

    /// <summary>
    /// Override in derived ViewModels to raise OnPropertyChanged for dynamic .T() properties when language switches.
    /// </summary>
    protected virtual void OnLanguageChanged() { }

    // ── Standardized Phase 4 5-State UI Contract ─────────────────────────────────────────
    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (_isLoading != value)
            {
                SetPropertyOnUI(() => _isLoading, v => _isLoading = v, value);
                OnPropertyChanged(nameof(IsPopulated));
                OnPropertyChanged(nameof(CurrentUiState));
            }
        }
    }

    private bool _isEmpty;
    public bool IsEmpty
    {
        get => _isEmpty;
        set
        {
            if (_isEmpty != value)
            {
                SetPropertyOnUI(() => _isEmpty, v => _isEmpty = v, value);
                OnPropertyChanged(nameof(IsPopulated));
                OnPropertyChanged(nameof(CurrentUiState));
            }
        }
    }

    private bool _isFilteredEmpty;
    public bool IsFilteredEmpty
    {
        get => _isFilteredEmpty;
        set
        {
            if (_isFilteredEmpty != value)
            {
                SetPropertyOnUI(() => _isFilteredEmpty, v => _isFilteredEmpty = v, value);
                OnPropertyChanged(nameof(IsPopulated));
                OnPropertyChanged(nameof(CurrentUiState));
            }
        }
    }

    private bool _hasError;
    public bool HasError
    {
        get => _hasError;
        set
        {
            if (_hasError != value)
            {
                SetPropertyOnUI(() => _hasError, v => _hasError = v, value);
                OnPropertyChanged(nameof(IsPopulated));
                OnPropertyChanged(nameof(CurrentUiState));
            }
        }
    }

    private string _errorCode = string.Empty;
    public string ErrorCode
    {
        get => _errorCode;
        set => SetPropertyOnUI(() => _errorCode, v => _errorCode = v, value);
    }

    private string _errorMessage = string.Empty;
    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetPropertyOnUI(() => _errorMessage, v => _errorMessage = v, value);
    }

    private string _correlationId = string.Empty;
    public string CorrelationId
    {
        get => _correlationId;
        set => SetPropertyOnUI(() => _correlationId, v => _correlationId = v, value);
    }

    public bool IsPopulated => !IsLoading && !HasError && !IsEmpty && !IsFilteredEmpty;

    public WinCarePro.Presentation.Controls.UiViewState CurrentUiState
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

    public void ClearErrorState()
    {
        RunOnUI(() =>
        {
            HasError = false;
            ErrorCode = string.Empty;
            ErrorMessage = string.Empty;
            CorrelationId = string.Empty;
        });
    }

    public void ApplyErrorResult(OperationResult? result, string? fallbackMessage = null)
    {
        RunOnUI(() =>
        {
            var code = result?.ErrorCode ?? string.Empty;
            var translated = !string.IsNullOrWhiteSpace(code)
                ? ErrorCodes.ToI18nKey(code).T()
                : string.Empty;
            var msg = !string.IsNullOrWhiteSpace(translated) && translated != ErrorCodes.ToI18nKey(code)
                ? translated
                : (!string.IsNullOrWhiteSpace(result?.Message) ? result.Message : (fallbackMessage ?? "OperationFailed".T()));

            ErrorCode = code;
            ErrorMessage = msg;
            CorrelationId = result?.CorrelationId ?? Infrastructure.Logging.CrashLogger.CurrentCorrelationId ?? string.Empty;
            HasError = true;
            IsLoading = false;
        });
    }

    public void UpdateCollectionState(int totalCount, int filteredCount, bool hasActiveFilter)
    {
        RunOnUI(() =>
        {
            if (totalCount <= 0)
            {
                IsEmpty = true;
                IsFilteredEmpty = false;
            }
            else if (filteredCount <= 0 && hasActiveFilter)
            {
                IsEmpty = false;
                IsFilteredEmpty = true;
            }
            else
            {
                IsEmpty = false;
                IsFilteredEmpty = false;
            }
        });
    }
}
