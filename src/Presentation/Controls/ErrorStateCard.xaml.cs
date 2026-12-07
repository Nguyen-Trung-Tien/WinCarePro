using System;
using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace WinCarePro.Presentation.Controls;

/// <summary>
/// Standardized Phase 3 Error State displaying localized ErrorCode message, copyable CorrelationId, and Retry CTA.
/// </summary>
public sealed partial class ErrorStateCard : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(ErrorStateCard), new PropertyMetadata("Operation Failed"));

    public static readonly DependencyProperty ErrorMessageProperty =
        DependencyProperty.Register(nameof(ErrorMessage), typeof(string), typeof(ErrorStateCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorCodeProperty =
        DependencyProperty.Register(nameof(ErrorCode), typeof(string), typeof(ErrorStateCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty CorrelationIdProperty =
        DependencyProperty.Register(nameof(CorrelationId), typeof(string), typeof(ErrorStateCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty RetryTextProperty =
        DependencyProperty.Register(nameof(RetryText), typeof(string), typeof(ErrorStateCard), new PropertyMetadata("Retry"));

    public static readonly DependencyProperty RetryCommandProperty =
        DependencyProperty.Register(nameof(RetryCommand), typeof(ICommand), typeof(ErrorStateCard), new PropertyMetadata(null));

    public event RoutedEventHandler? RetryClicked;

    public ErrorStateCard()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string ErrorMessage
    {
        get => (string)GetValue(ErrorMessageProperty);
        set => SetValue(ErrorMessageProperty, value);
    }

    public string ErrorCode
    {
        get => (string)GetValue(ErrorCodeProperty);
        set => SetValue(ErrorCodeProperty, value);
    }

    public string CorrelationId
    {
        get => (string)GetValue(CorrelationIdProperty);
        set => SetValue(CorrelationIdProperty, value);
    }

    public string RetryText
    {
        get => (string)GetValue(RetryTextProperty);
        set => SetValue(RetryTextProperty, value);
    }

    public ICommand? RetryCommand
    {
        get => (ICommand?)GetValue(RetryCommandProperty);
        set => SetValue(RetryCommandProperty, value);
    }

    public Visibility HasCorrelationOrCode(string? code, string? correlationId) =>
        (!string.IsNullOrWhiteSpace(code) || !string.IsNullOrWhiteSpace(correlationId))
            ? Visibility.Visible
            : Visibility.Collapsed;

    public string FormatDiagnosticTag(string? code, string? correlationId)
    {
        if (!string.IsNullOrWhiteSpace(code) && !string.IsNullOrWhiteSpace(correlationId))
            return $"{code} • {correlationId}";
        return !string.IsNullOrWhiteSpace(code) ? code : (correlationId ?? string.Empty);
    }

    private void OnCopyCorrelationClick(object sender, RoutedEventArgs e)
    {
        try
        {
            string payload = !string.IsNullOrWhiteSpace(CorrelationId) ? CorrelationId : ErrorCode;
            if (string.IsNullOrWhiteSpace(payload)) return;

            var dp = new DataPackage();
            dp.SetText(payload);
            Clipboard.SetContent(dp);
            if (CopyIcon != null)
            {
                CopyIcon.Glyph = "\uE73E";
            }
        }
        catch (Exception ex)
        {
            WinCarePro.Infrastructure.Logging.CrashLogger.LogException("ErrorStateCard.CopyCorrelation", ex);
        }
    }

    private void OnRetryClick(object sender, RoutedEventArgs e)
    {
        RetryClicked?.Invoke(this, e);
    }
}
