using System.Threading;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinCarePro.Services;

namespace WinCarePro.Presentation.Controls;

/// <summary>
/// Standardized background task progress banner with direct CancellationTokenSource binding.
/// </summary>
public sealed partial class ActionProgressBanner : UserControl
{
    public static readonly DependencyProperty StatusTextProperty =
        DependencyProperty.Register(nameof(StatusText), typeof(string), typeof(ActionProgressBanner),
            new PropertyMetadata("Executing task..."));

    public static readonly DependencyProperty TargetItemProperty =
        DependencyProperty.Register(nameof(TargetItem), typeof(string), typeof(ActionProgressBanner),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ProgressPercentageProperty =
        DependencyProperty.Register(nameof(ProgressPercentage), typeof(double), typeof(ActionProgressBanner),
            new PropertyMetadata(0.0));

    public static readonly DependencyProperty IsIndeterminateProperty =
        DependencyProperty.Register(nameof(IsIndeterminate), typeof(bool), typeof(ActionProgressBanner),
            new PropertyMetadata(false));

    public static readonly DependencyProperty CanCancelProperty =
        DependencyProperty.Register(nameof(CanCancel), typeof(bool), typeof(ActionProgressBanner),
            new PropertyMetadata(true));

    public static readonly DependencyProperty CancelTextProperty =
        DependencyProperty.Register(nameof(CancelText), typeof(string), typeof(ActionProgressBanner),
            new PropertyMetadata("Cancel"));

    public static readonly DependencyProperty CancelCommandProperty =
        DependencyProperty.Register(nameof(CancelCommand), typeof(ICommand), typeof(ActionProgressBanner),
            new PropertyMetadata(null));

    public static readonly DependencyProperty CancellationSourceProperty =
        DependencyProperty.Register(nameof(CancellationSource), typeof(CancellationTokenSource), typeof(ActionProgressBanner),
            new PropertyMetadata(null));

    public ICommand EffectiveCancelCommand { get; }

    public ActionProgressBanner()
    {
        EffectiveCancelCommand = new RelayCommand(ExecuteCancel);
        InitializeComponent();
        StatusText = "Executing task...".T();
        CancelText = "Cancel".T();
    }

    public string StatusText
    {
        get => (string)GetValue(StatusTextProperty);
        set => SetValue(StatusTextProperty, value);
    }

    public string TargetItem
    {
        get => (string)GetValue(TargetItemProperty);
        set => SetValue(TargetItemProperty, value);
    }

    public double ProgressPercentage
    {
        get => (double)GetValue(ProgressPercentageProperty);
        set => SetValue(ProgressPercentageProperty, value);
    }

    public bool IsIndeterminate
    {
        get => (bool)GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    public bool CanCancel
    {
        get => (bool)GetValue(CanCancelProperty);
        set => SetValue(CanCancelProperty, value);
    }

    public string CancelText
    {
        get => (string)GetValue(CancelTextProperty);
        set => SetValue(CancelTextProperty, value);
    }

    public ICommand? CancelCommand
    {
        get => (ICommand?)GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    public CancellationTokenSource? CancellationSource
    {
        get => (CancellationTokenSource?)GetValue(CancellationSourceProperty);
        set => SetValue(CancellationSourceProperty, value);
    }

    private void ExecuteCancel()
    {
        if (CancellationSource is { IsCancellationRequested: false } cts)
        {
            cts.Cancel();
            StatusText = "Cancelling...".T();
            CanCancel = false;
        }
        if (CancelCommand?.CanExecute(null) == true)
        {
            CancelCommand.Execute(null);
        }
    }
}
