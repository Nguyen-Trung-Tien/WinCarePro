using System;
using System.Collections;
using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinCarePro.Presentation.Controls;

/// <summary>
/// Virtualized DataTable/ListView wrapper implementing all 5 Phase 3 UI states:
/// Skeleton, Error (+CorrelationId), Empty, FilteredEmpty, and Populated.
/// </summary>
public sealed partial class AuraDataTable : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(nameof(ItemsSource), typeof(IEnumerable), typeof(AuraDataTable), new PropertyMetadata(null));

    public static readonly DependencyProperty ItemTemplateProperty =
        DependencyProperty.Register(nameof(ItemTemplate), typeof(DataTemplate), typeof(AuraDataTable), new PropertyMetadata(null));

    public static readonly DependencyProperty SelectionModeProperty =
        DependencyProperty.Register(nameof(SelectionMode), typeof(ListViewSelectionMode), typeof(AuraDataTable), new PropertyMetadata(ListViewSelectionMode.Single));

    public static readonly DependencyProperty ShowToolbarProperty =
        DependencyProperty.Register(nameof(ShowToolbar), typeof(bool), typeof(AuraDataTable), new PropertyMetadata(true));

    public static readonly DependencyProperty SearchQueryProperty =
        DependencyProperty.Register(nameof(SearchQuery), typeof(string), typeof(AuraDataTable), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SearchPlaceholderProperty =
        DependencyProperty.Register(nameof(SearchPlaceholder), typeof(string), typeof(AuraDataTable), new PropertyMetadata("Filter items..."));

    public static readonly DependencyProperty StatusSummaryProperty =
        DependencyProperty.Register(nameof(StatusSummary), typeof(string), typeof(AuraDataTable), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(nameof(IsLoading), typeof(bool), typeof(AuraDataTable), new PropertyMetadata(false));

    public static readonly DependencyProperty HasErrorProperty =
        DependencyProperty.Register(nameof(HasError), typeof(bool), typeof(AuraDataTable), new PropertyMetadata(false));

    public static readonly DependencyProperty IsEmptyProperty =
        DependencyProperty.Register(nameof(IsEmpty), typeof(bool), typeof(AuraDataTable), new PropertyMetadata(false));

    public static readonly DependencyProperty IsFilteredEmptyProperty =
        DependencyProperty.Register(nameof(IsFilteredEmpty), typeof(bool), typeof(AuraDataTable), new PropertyMetadata(false));

    public static readonly DependencyProperty ErrorTitleProperty =
        DependencyProperty.Register(nameof(ErrorTitle), typeof(string), typeof(AuraDataTable), new PropertyMetadata("Failed to Load Data"));

    public static readonly DependencyProperty ErrorMessageProperty =
        DependencyProperty.Register(nameof(ErrorMessage), typeof(string), typeof(AuraDataTable), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorCodeProperty =
        DependencyProperty.Register(nameof(ErrorCode), typeof(string), typeof(AuraDataTable), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty CorrelationIdProperty =
        DependencyProperty.Register(nameof(CorrelationId), typeof(string), typeof(AuraDataTable), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty RetryCommandProperty =
        DependencyProperty.Register(nameof(RetryCommand), typeof(ICommand), typeof(AuraDataTable), new PropertyMetadata(null));

    public static readonly DependencyProperty EmptyTitleProperty =
        DependencyProperty.Register(nameof(EmptyTitle), typeof(string), typeof(AuraDataTable), new PropertyMetadata("No Items Found"));

    public static readonly DependencyProperty EmptyDescriptionProperty =
        DependencyProperty.Register(nameof(EmptyDescription), typeof(string), typeof(AuraDataTable), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty FilteredEmptyTitleProperty =
        DependencyProperty.Register(nameof(FilteredEmptyTitle), typeof(string), typeof(AuraDataTable), new PropertyMetadata("No Matching Results"));

    public static readonly DependencyProperty FilteredEmptyDescriptionProperty =
        DependencyProperty.Register(nameof(FilteredEmptyDescription), typeof(string), typeof(AuraDataTable), new PropertyMetadata("Try clearing or adjusting your search filter."));

    public event EventHandler<string>? SearchQueryChanged;

    public AuraDataTable()
    {
        InitializeComponent();
    }

    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public DataTemplate? ItemTemplate { get => (DataTemplate?)GetValue(ItemTemplateProperty); set => SetValue(ItemTemplateProperty, value); }
    public ListViewSelectionMode SelectionMode { get => (ListViewSelectionMode)GetValue(SelectionModeProperty); set => SetValue(SelectionModeProperty, value); }
    public bool ShowToolbar { get => (bool)GetValue(ShowToolbarProperty); set => SetValue(ShowToolbarProperty, value); }
    public string SearchQuery { get => (string)GetValue(SearchQueryProperty); set => SetValue(SearchQueryProperty, value); }
    public string SearchPlaceholder { get => (string)GetValue(SearchPlaceholderProperty); set => SetValue(SearchPlaceholderProperty, value); }
    public string StatusSummary { get => (string)GetValue(StatusSummaryProperty); set => SetValue(StatusSummaryProperty, value); }
    public bool IsLoading { get => (bool)GetValue(IsLoadingProperty); set => SetValue(IsLoadingProperty, value); }
    public bool HasError { get => (bool)GetValue(HasErrorProperty); set => SetValue(HasErrorProperty, value); }
    public bool IsEmpty { get => (bool)GetValue(IsEmptyProperty); set => SetValue(IsEmptyProperty, value); }
    public bool IsFilteredEmpty { get => (bool)GetValue(IsFilteredEmptyProperty); set => SetValue(IsFilteredEmptyProperty, value); }
    public string ErrorTitle { get => (string)GetValue(ErrorTitleProperty); set => SetValue(ErrorTitleProperty, value); }
    public string ErrorMessage { get => (string)GetValue(ErrorMessageProperty); set => SetValue(ErrorMessageProperty, value); }
    public string ErrorCode { get => (string)GetValue(ErrorCodeProperty); set => SetValue(ErrorCodeProperty, value); }
    public string CorrelationId { get => (string)GetValue(CorrelationIdProperty); set => SetValue(CorrelationIdProperty, value); }
    public ICommand? RetryCommand { get => (ICommand?)GetValue(RetryCommandProperty); set => SetValue(RetryCommandProperty, value); }
    public string EmptyTitle { get => (string)GetValue(EmptyTitleProperty); set => SetValue(EmptyTitleProperty, value); }
    public string EmptyDescription { get => (string)GetValue(EmptyDescriptionProperty); set => SetValue(EmptyDescriptionProperty, value); }
    public string FilteredEmptyTitle { get => (string)GetValue(FilteredEmptyTitleProperty); set => SetValue(FilteredEmptyTitleProperty, value); }
    public string FilteredEmptyDescription { get => (string)GetValue(FilteredEmptyDescriptionProperty); set => SetValue(FilteredEmptyDescriptionProperty, value); }

    public Visibility GetErrorVisibility(bool isLoading, bool hasError) =>
        (!isLoading && hasError) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility GetEmptyVisibility(bool isLoading, bool hasError, bool isEmpty, bool isFilteredEmpty) =>
        (!isLoading && !hasError && isEmpty && !isFilteredEmpty) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility GetFilteredEmptyVisibility(bool isLoading, bool hasError, bool isFilteredEmpty) =>
        (!isLoading && !hasError && isFilteredEmpty) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility GetPopulatedVisibility(bool isLoading, bool hasError, bool isEmpty, bool isFilteredEmpty) =>
        (!isLoading && !hasError && !isEmpty && !isFilteredEmpty) ? Visibility.Visible : Visibility.Collapsed;

    private void OnFilterTextChanged(object sender, TextChangedEventArgs e)
    {
        SearchQueryChanged?.Invoke(this, FilterBox.Text ?? string.Empty);
    }
}
