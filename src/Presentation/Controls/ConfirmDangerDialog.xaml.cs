using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinCarePro.Services;

namespace WinCarePro.Presentation.Controls;

public enum DangerActionCategory
{
    FileDelete,
    RegistryModify,
    AppUninstall,
    ServiceControl
}

/// <summary>
/// Standardized confirmation dialog for destructive OS operations with auto-backup status display.
/// </summary>
public sealed partial class ConfirmDangerDialog : ContentDialog
{
    public ConfirmDangerDialog()
    {
        InitializeComponent();
    }

    public static async Task<bool> ShowAsync(
        XamlRoot xamlRoot,
        DangerActionCategory category,
        string title,
        string message,
        string? targetSummary = null,
        bool isBackupCreated = false,
        string? backupStatusText = null,
        string? confirmText = null)
    {
        var dialog = new ConfirmDangerDialog
        {
            XamlRoot = xamlRoot,
            PrimaryButtonText = confirmText ?? "Confirm".T(),
            CloseButtonText = "Cancel".T()
        };

        dialog.DialogTitleText.Text = title;
        dialog.WarningMessageText.Text = message;
        dialog.CategoryIcon.Glyph = category switch
        {
            DangerActionCategory.FileDelete => "\uE74D",
            DangerActionCategory.RegistryModify => "\uE72E",
            DangerActionCategory.AppUninstall => "\uE71D",
            DangerActionCategory.ServiceControl => "\uE90F",
            _ => "\uE7BA"
        };
        dialog.CategorySubtitleText.Text = category switch
        {
            DangerActionCategory.FileDelete => "File & Directory Operation".T(),
            DangerActionCategory.RegistryModify => "Registry Modification".T(),
            DangerActionCategory.AppUninstall => "Application Removal".T(),
            DangerActionCategory.ServiceControl => "Windows Service Control".T(),
            _ => "System Operation".T()
        };

        if (!string.IsNullOrWhiteSpace(targetSummary))
        {
            dialog.TargetSummaryText.Text = targetSummary;
            dialog.TargetSummaryBorder.Visibility = Visibility.Visible;
        }

        if (isBackupCreated || !string.IsNullOrWhiteSpace(backupStatusText))
        {
            dialog.BackupStatusLabel.Text = string.IsNullOrWhiteSpace(backupStatusText)
                ? "Automatic backup / restore point created".T()
                : backupStatusText;
            dialog.BackupStatusBanner.Visibility = Visibility.Visible;
        }

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }
}
