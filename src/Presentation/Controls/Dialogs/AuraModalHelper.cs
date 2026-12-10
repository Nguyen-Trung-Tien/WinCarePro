using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Presentation.Controls.Dialogs;

/// <summary>
/// Unified Aura Glass modal builder so pages never duplicate raw ContentDialog styling or ShowAsync error handling.
/// </summary>
public static class AuraModalHelper
{
    public static ContentDialog CreateThemedDialog(
        XamlRoot xamlRoot,
        object content,
        string? title = null,
        string? closeButtonText = null,
        string? primaryButtonText = null,
        string? secondaryButtonText = null)
    {
        var theme = WinCarePro.Services.ThemeManager.Instance.CurrentTheme;
        if (theme == ElementTheme.Default)
        {
            theme = Application.Current.RequestedTheme == ApplicationTheme.Dark
                ? ElementTheme.Dark
                : ElementTheme.Light;
        }

        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            CloseButtonText = closeButtonText,
            PrimaryButtonText = primaryButtonText,
            SecondaryButtonText = secondaryButtonText,
            DefaultButton = !string.IsNullOrEmpty(primaryButtonText) ? ContentDialogButton.Primary : ContentDialogButton.Close,
            XamlRoot = xamlRoot,
            RequestedTheme = theme,
            CornerRadius = Application.Current.Resources.TryGetValue("ModalCornerRadius", out var cr) && cr is CornerRadius modalCr
                ? modalCr
                : new CornerRadius(14),
            BorderThickness = new Thickness(1)
        };

        var bgBrush = WinCarePro.Services.ThemeManager.ResolveThemeResource<Brush>("AppCardBackground", theme);
        if (bgBrush != null)
            dialog.Background = bgBrush;
        var borderBrush = WinCarePro.Services.ThemeManager.ResolveThemeResource<Brush>("AppCardBorder", theme);
        if (borderBrush != null)
            dialog.BorderBrush = borderBrush;
        if (theme == ElementTheme.Light)
        {
            dialog.Resources["SmokeFillColorDefaultBrush"] = new SolidColorBrush(Windows.UI.Color.FromArgb(40, 15, 23, 42));
        }
        if (Application.Current.Resources.TryGetValue("AccentButtonStyle", out var styleObj) && styleObj is Style accentStyle)
        {
            if (!string.IsNullOrEmpty(primaryButtonText))
                dialog.PrimaryButtonStyle = accentStyle;
            else
                dialog.CloseButtonStyle = accentStyle;
        }

        Windows.Foundation.TypedEventHandler<ContentDialog, ContentDialogOpenedEventArgs>? onOpened = null;
        Windows.Foundation.TypedEventHandler<ContentDialog, ContentDialogClosedEventArgs>? onClosed = null;
        onOpened = (s, e) =>
        {
            if (dialog.Content is UIElement contentEl)
            {
                WinCarePro.Shared.Animations.FluidAnimationHelper.AnimateModalOrToastEntrance(contentEl);
            }
        };
        onClosed = (s, e) =>
        {
            dialog.Opened -= onOpened;
            dialog.Closed -= onClosed;
        };
        dialog.Opened += onOpened;
        dialog.Closed += onClosed;

        return dialog;
    }

    public static async Task<ContentDialogResult> ShowSafeAsync(ContentDialog dialog, string context)
    {
        try
        {
            return await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            CrashLogger.LogException(context, ex);
            return ContentDialogResult.None;
        }
    }
}
