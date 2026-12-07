using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinCarePro.Presentation.Controls;

/// <summary>
/// Primary CTA button with built-in IsLoading state and anti-double-click guard.
/// </summary>
public sealed partial class AuraLoadingButton : UserControl
{
    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(nameof(IsLoading), typeof(bool), typeof(AuraLoadingButton), new PropertyMetadata(false));

    public static readonly DependencyProperty IsButtonEnabledProperty =
        DependencyProperty.Register(nameof(IsButtonEnabled), typeof(bool), typeof(AuraLoadingButton), new PropertyMetadata(true));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(AuraLoadingButton), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty LoadingTextProperty =
        DependencyProperty.Register(nameof(LoadingText), typeof(string), typeof(AuraLoadingButton), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IconGlyphProperty =
        DependencyProperty.Register(nameof(IconGlyph), typeof(string), typeof(AuraLoadingButton), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(AuraLoadingButton), new PropertyMetadata(null));

    public static readonly DependencyProperty CommandParameterProperty =
        DependencyProperty.Register(nameof(CommandParameter), typeof(object), typeof(AuraLoadingButton), new PropertyMetadata(null));

    public event RoutedEventHandler? Click;

    public AuraLoadingButton()
    {
        InitializeComponent();
    }

    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    public bool IsButtonEnabled
    {
        get => (bool)GetValue(IsButtonEnabledProperty);
        set => SetValue(IsButtonEnabledProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string LoadingText
    {
        get => (string)GetValue(LoadingTextProperty);
        set => SetValue(LoadingTextProperty, value);
    }

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public bool GetEffectiveEnabled(bool isLoading, bool isEnabled) => !isLoading && isEnabled;

    public Visibility GetIconVisibility(bool isLoading, string glyph) =>
        (!isLoading && !string.IsNullOrEmpty(glyph)) ? Visibility.Visible : Visibility.Collapsed;

    public string GetDisplayText(bool isLoading, string text, string loadingText) =>
        isLoading && !string.IsNullOrEmpty(loadingText) ? loadingText : text;

    private void OnInnerButtonClick(object sender, RoutedEventArgs e)
    {
        if (IsLoading) return;
        Click?.Invoke(this, e);
    }
}
