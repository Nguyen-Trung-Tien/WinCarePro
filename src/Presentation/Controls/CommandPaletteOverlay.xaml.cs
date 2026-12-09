using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using WinCarePro.Services;

namespace WinCarePro.Presentation.Controls;

public sealed record CommandPaletteEntry(string Id, string Title, string Description, string IconGlyph, string ShortcutHint, string TargetTag);

/// <summary>
/// Quick Command Palette overlay triggered via Ctrl+K.
/// </summary>
public sealed partial class CommandPaletteOverlay : UserControl
{
    private readonly List<CommandPaletteEntry> _allCommands = new();

    public bool IsOpen => Visibility == Visibility.Visible;

    public event EventHandler<string>? CommandExecuted;

    public CommandPaletteOverlay()
    {
        InitializeComponent();
        SeedDefaultCommands();
    }

    private void SeedDefaultCommands()
    {
        _allCommands.Clear();
        _allCommands.AddRange(new[]
        {
            // Quick Actions
            new CommandPaletteEntry("act_quick_clean", "Quick Clean".T(), "Run rapid junk & temporary files scan".T(), "\uE74D", "Action", "action:quick_clean"),
            new CommandPaletteEntry("act_ram_trim", "RAM Trim".T(), "Optimize working-set memory & clear standby list".T(), "\uE950", "Action", "action:ram_trim"),
            new CommandPaletteEntry("act_network_flush", "Network Flush".T(), "Flush DNS cache & refresh network stack".T(), "\uE968", "Action", "action:network_flush"),
            new CommandPaletteEntry("act_toggle_hud", "Toggle HUD".T(), "Show or hide live CPU/RAM HUD telemetry chips".T(), "\uE7F4", "Action", "action:toggle_hud"),

            // 6 + 1 WinCare Pro Workspaces & Sub-Tabs
            new CommandPaletteEntry("nav_dashboard", "Dashboard & Health Advisor".T(), "Overall system health score, live telemetry, and Health Advisor".T(), "\uE80F", "Ctrl+1", "dashboard"),
            new CommandPaletteEntry("nav_cleaner", "Cleanup & Disk: Junk Cleaner".T(), "Temporary files, browser cache, and safe cleanup".T(), "\uE74D", "Ctrl+2", "cleanupdisk:junk"),
            new CommandPaletteEntry("nav_disk", "Cleanup & Disk: Disk Analyzer".T(), "Analyze drive space and largest top-level folders".T(), "\uEDA2", "Tab", "cleanupdisk:disk"),
            new CommandPaletteEntry("nav_smart", "Cleanup & Disk: S.M.A.R.T Health".T(), "Inspect physical drive status and S.M.A.R.T health".T(), "\uE9CA", "Tab", "cleanupdisk:smart"),
            new CommandPaletteEntry("nav_uninstall", "Apps & Updates: App Uninstaller".T(), "Uninstall applications cleanly with leftover sweep".T(), "\uE71D", "Ctrl+3", "appsupdates:uninstall"),
            new CommandPaletteEntry("nav_updater", "Apps & Updates: Software Updater (winget)".T(), "Scan and update installed packages".T(), "\uE895", "Tab", "appsupdates:updater"),
            new CommandPaletteEntry("nav_startup", "Startup & Services: Startup Impact".T(), "Manage Windows startup programs and impact".T(), "\uE7E8", "Ctrl+4", "startupservices:startup"),
            new CommandPaletteEntry("nav_services", "Startup & Services: Services".T(), "Inspect and manage non-protected Windows services".T(), "\uE912", "Tab", "startupservices:services"),
            new CommandPaletteEntry("nav_repair", "System Repair: SFC / DISM / WinSxS".T(), "Verify and repair Windows system file integrity".T(), "\uE90F", "Ctrl+5", "repair"),
            new CommandPaletteEntry("nav_network", "Network & Privacy: Network & DNS".T(), "Live monitor, Ping, and 1-Click DNS profiles".T(), "\uE968", "Ctrl+6", "networkprivacy:network"),
            new CommandPaletteEntry("nav_privacy", "Network & Privacy: Defender & Privacy".T(), "Windows Defender status and telemetry privacy toggles".T(), "\uE72E", "Tab", "networkprivacy:privacy"),
            new CommandPaletteEntry("nav_notifications", "Notifications Center".T(), "Persistent system alerts and notifications".T(), "\uEA8F", string.Empty, "notification"),
            new CommandPaletteEntry("nav_settings", "Settings & Audit Logs".T(), "General & Theme, Auto-Care Scheduler, Audit Logs, and Updates".T(), "\uE713", "Ctrl+,", "settings")
        });
        ResultsList.ItemsSource = _allCommands;
    }

    public void Open()
    {
        SeedDefaultCommands();
        CommandInput.Text = string.Empty;
        Visibility = Visibility.Visible;
        CommandInput.Focus(FocusState.Programmatic);
        if (ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = 0;
        }
    }

    public void Close()
    {
        Visibility = Visibility.Collapsed;
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    private void OnCommandTextChanged(object sender, TextChangedEventArgs e)
    {
        string q = CommandInput.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrEmpty(q)
            ? _allCommands
            : _allCommands.Where(c =>
                c.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.TargetTag.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        ResultsList.ItemsSource = filtered;
        if (filtered.Count > 0) ResultsList.SelectedIndex = 0;
    }

    private void OnCommandInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Key == Windows.System.VirtualKey.Down && ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Min(ResultsList.Items.Count - 1, ResultsList.SelectedIndex + 1);
            e.Handled = true;
        }
        else if (e.Key == Windows.System.VirtualKey.Up && ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Max(0, ResultsList.SelectedIndex - 1);
            e.Handled = true;
        }
        else if (e.Key == Windows.System.VirtualKey.Enter && ResultsList.SelectedItem is CommandPaletteEntry entry)
        {
            ExecuteEntry(entry);
            e.Handled = true;
        }
    }

    private void OnResultItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is CommandPaletteEntry entry)
        {
            ExecuteEntry(entry);
        }
    }

    private void ExecuteEntry(CommandPaletteEntry entry)
    {
        Close();
        CommandExecuted?.Invoke(this, entry.TargetTag);
    }

    private void OnBackdropClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
