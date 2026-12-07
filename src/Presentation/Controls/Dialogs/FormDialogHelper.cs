using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinCarePro.Services;

namespace WinCarePro.Presentation.Controls.Dialogs;

/// <summary>
/// Standardized Phase 3 Form Dialog helper with internal ScrollViewer,
/// realtime validation state, submit lock while pending, and dirty-state close guard.
/// </summary>
public static class FormDialogHelper
{
    public static async Task<bool> ShowFormAsync(
        XamlRoot xamlRoot,
        string title,
        UIElement formBody,
        Func<bool> isValid,
        Func<bool> isDirty,
        Func<Task<bool>> onSubmitAsync,
        string submitText = "Save",
        string cancelText = "Cancel")
    {
        var scrollViewer = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 460,
            Content = formBody
        };

        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = title,
            Content = scrollViewer,
            PrimaryButtonText = submitText.T(),
            CloseButtonText = cancelText.T(),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = isValid()
        };

        bool isSubmitting = false;
        bool submittedSuccessfully = false;

        dialog.PrimaryButtonClick += async (s, args) =>
        {
            if (isSubmitting || !isValid())
            {
                args.Cancel = true;
                return;
            }

            var deferral = args.GetDeferral();
            isSubmitting = true;
            dialog.IsPrimaryButtonEnabled = false;
            dialog.IsSecondaryButtonEnabled = false;

            try
            {
                submittedSuccessfully = await onSubmitAsync();
                if (!submittedSuccessfully)
                {
                    args.Cancel = true;
                }
            }
            catch (Exception ex)
            {
                WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FormDialogHelper.PrimaryButtonClick", ex);
                args.Cancel = true;
            }
            finally
            {
                isSubmitting = false;
                dialog.IsPrimaryButtonEnabled = isValid();
                dialog.IsSecondaryButtonEnabled = true;
                deferral.Complete();
            }
        };

        dialog.Closing += async (s, args) =>
        {
            if (isSubmitting)
            {
                args.Cancel = true;
                return;
            }

            if (args.Result != ContentDialogResult.Primary && !submittedSuccessfully && isDirty())
            {
                var deferral = args.GetDeferral();
                try
                {
                    // Guard against accidental data loss when closing a dirty form
                    var confirm = new ContentDialog
                    {
                        XamlRoot = xamlRoot,
                        Title = "Discard Unsaved Changes?".T(),
                        Content = "You have unsaved changes. Are you sure you want to close without saving?".T(),
                        PrimaryButtonText = "Discard".T(),
                        CloseButtonText = "Keep Editing".T()
                    };
                    var res = await confirm.ShowAsync();
                    if (res != ContentDialogResult.Primary)
                    {
                        args.Cancel = true;
                    }
                }
                catch (Exception ex)
                {
                    WinCarePro.Infrastructure.Logging.CrashLogger.LogException("FormDialogHelper.DirtyGuard", ex);
                }
                finally
                {
                    deferral.Complete();
                }
            }
        };

        await dialog.ShowAsync();
        return submittedSuccessfully;
    }
}
