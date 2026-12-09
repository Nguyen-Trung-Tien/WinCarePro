using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using WinCarePro.Services;

namespace WinCarePro.Presentation.Controls;

public enum UiViewState
{
    Loading,
    Empty,
    FilteredEmpty,
    Error,
    Populated
}

/// <summary>
/// Standardized 5-state UI container (Loading, Empty, FilteredEmpty, Error, Populated).
/// </summary>
[ContentProperty(Name = nameof(PopulatedContent))]
public sealed partial class StateViewContainer : UserControl
{
    public static readonly DependencyProperty StateProperty =
        DependencyProperty.Register(nameof(State), typeof(UiViewState), typeof(StateViewContainer),
            new PropertyMetadata(UiViewState.Populated));

    public static readonly DependencyProperty PopulatedContentProperty =
        DependencyProperty.Register(nameof(PopulatedContent), typeof(object), typeof(StateViewContainer),
            new PropertyMetadata(null));

    public static readonly DependencyProperty EmptyIconGlyphProperty =
        DependencyProperty.Register(nameof(EmptyIconGlyph), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata("\uE721"));

    public static readonly DependencyProperty EmptyTitleProperty =
        DependencyProperty.Register(nameof(EmptyTitle), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata("No Items Found"));

    public static readonly DependencyProperty EmptyDescriptionProperty =
        DependencyProperty.Register(nameof(EmptyDescription), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EmptyActionTextProperty =
        DependencyProperty.Register(nameof(EmptyActionText), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EmptyActionCommandProperty =
        DependencyProperty.Register(nameof(EmptyActionCommand), typeof(ICommand), typeof(StateViewContainer),
            new PropertyMetadata(null));

    public static readonly DependencyProperty FilteredEmptyTitleProperty =
        DependencyProperty.Register(nameof(FilteredEmptyTitle), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata("No Matching Items"));

    public static readonly DependencyProperty FilteredEmptyDescriptionProperty =
        DependencyProperty.Register(nameof(FilteredEmptyDescription), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata("Try adjusting or clearing your search filter."));

    public static readonly DependencyProperty ResetFilterTextProperty =
        DependencyProperty.Register(nameof(ResetFilterText), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata("Reset Filter"));

    public static readonly DependencyProperty ResetFilterCommandProperty =
        DependencyProperty.Register(nameof(ResetFilterCommand), typeof(ICommand), typeof(StateViewContainer),
            new PropertyMetadata(null));

    public static readonly DependencyProperty ErrorTitleProperty =
        DependencyProperty.Register(nameof(ErrorTitle), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata("Operation Failed"));

    public static readonly DependencyProperty ErrorMessageProperty =
        DependencyProperty.Register(nameof(ErrorMessage), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorCodeProperty =
        DependencyProperty.Register(nameof(ErrorCode), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty CorrelationIdProperty =
        DependencyProperty.Register(nameof(CorrelationId), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty RetryTextProperty =
        DependencyProperty.Register(nameof(RetryText), typeof(string), typeof(StateViewContainer),
            new PropertyMetadata("Retry"));

    public static readonly DependencyProperty RetryCommandProperty =
        DependencyProperty.Register(nameof(RetryCommand), typeof(ICommand), typeof(StateViewContainer),
            new PropertyMetadata(null));

    public StateViewContainer()
    {
        InitializeComponent();
        EmptyTitle = "No Items Found".T();
        FilteredEmptyTitle = "No Matching Items".T();
        FilteredEmptyDescription = "Try adjusting or clearing your search filter.".T();
        ResetFilterText = "Reset Filter".T();
        ErrorTitle = "Operation Failed".T();
        RetryText = "Retry".T();
    }

    public UiViewState State
    {
        get => (UiViewState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public object? PopulatedContent
    {
        get => GetValue(PopulatedContentProperty);
        set => SetValue(PopulatedContentProperty, value);
    }

    public string EmptyIconGlyph
    {
        get => (string)GetValue(EmptyIconGlyphProperty);
        set => SetValue(EmptyIconGlyphProperty, value);
    }

    public string EmptyTitle
    {
        get => (string)GetValue(EmptyTitleProperty);
        set => SetValue(EmptyTitleProperty, value);
    }

    public string EmptyDescription
    {
        get => (string)GetValue(EmptyDescriptionProperty);
        set => SetValue(EmptyDescriptionProperty, value);
    }

    public string EmptyActionText
    {
        get => (string)GetValue(EmptyActionTextProperty);
        set => SetValue(EmptyActionTextProperty, value);
    }

    public ICommand? EmptyActionCommand
    {
        get => (ICommand?)GetValue(EmptyActionCommandProperty);
        set => SetValue(EmptyActionCommandProperty, value);
    }

    public string FilteredEmptyTitle
    {
        get => (string)GetValue(FilteredEmptyTitleProperty);
        set => SetValue(FilteredEmptyTitleProperty, value);
    }

    public string FilteredEmptyDescription
    {
        get => (string)GetValue(FilteredEmptyDescriptionProperty);
        set => SetValue(FilteredEmptyDescriptionProperty, value);
    }

    public string ResetFilterText
    {
        get => (string)GetValue(ResetFilterTextProperty);
        set => SetValue(ResetFilterTextProperty, value);
    }

    public ICommand? ResetFilterCommand
    {
        get => (ICommand?)GetValue(ResetFilterCommandProperty);
        set => SetValue(ResetFilterCommandProperty, value);
    }

    public string ErrorTitle
    {
        get => (string)GetValue(ErrorTitleProperty);
        set => SetValue(ErrorTitleProperty, value);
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

    public Visibility IsState(UiViewState current, UiViewState target) =>
        current == target ? Visibility.Visible : Visibility.Collapsed;
}
