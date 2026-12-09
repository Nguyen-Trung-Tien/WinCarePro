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

            // 16 WinCare Pro Subsystems & Pages
            new CommandPaletteEntry("nav_dashboard", "Dashboard & Health Score".T(), "Overall system health score and live telemetry".T(), "\uE80F", "Ctrl+1", "dashboard"),
            new CommandPaletteEntry("nav_telemetry", "Hardware Telemetry Monitor".T(), "Real-time CPU, RAM, GPU, and Disk charts".T(), "\uE9D9", "Ctrl+1", "dashboard"),
            new CommandPaletteEntry("nav_sentinel", "AI Heuristic Sentinel".T(), "Smart bottleneck diagnostics and recommendations".T(), "\uE99A", "Ctrl+1", "dashboard"),
            new CommandPaletteEntry("nav_cleaner", "Deep Junk & Temp Cleaner".T(), "Temporary files, browser cache, and safe cleanup".T(), "\uE74D", "Ctrl+2", "cleaner"),
            new CommandPaletteEntry("nav_winsxs", "Windows Update & WinSxS Sweep".T(), "Component store, crash dumps, and update cache".T(), "\uE896", "Ctrl+2", "cleaner"),
            new CommandPaletteEntry("nav_network", "Network Bandwidth & Connections".T(), "Live adapter throughput and active TCP/UDP table".T(), "\uE968", "Ctrl+3", "network"),
            new CommandPaletteEntry("nav_dns", "DNS Benchmark & DoH Profiles".T(), "Compare DNS latency and apply encrypted DoH".T(), "\uE774", "Ctrl+3", "network"),
            new CommandPaletteEntry("nav_net_rescue", "Winsock & TCP/IP Quick Rescue".T(), "Reset network stack and repair connectivity".T(), "\uE839", "Ctrl+3", "network"),
            new CommandPaletteEntry("nav_uninstall", "Win32 & UWP App Uninstaller".T(), "Uninstall applications cleanly".T(), "\uE71D", "Ctrl+4", "uninstall"),
            new CommandPaletteEntry("nav_leftover", "Leftover File & Registry Sweep".T(), "Deep scan for orphaned app files and registry keys".T(), "\uE74C", "Ctrl+4", "uninstall"),
            new CommandPaletteEntry("nav_repair", "SFC / DISM System Repair".T(), "Verify and repair Windows system file integrity".T(), "\uE90F", "Ctrl+5", "repair"),
            new CommandPaletteEntry("nav_drivers", "Driver Backup & Recovery".T(), "Export installed drivers via pnputil".T(), "\uE964", "Ctrl+5", "repair"),
            new CommandPaletteEntry("nav_undo", "Registry Backup & Undo Rollback".T(), "Restore previous registry and repair snapshots".T(), "\uE7A7", "Ctrl+5", "repair"),
            new CommandPaletteEntry("nav_updater", "Software Updater (winget)".T(), "Scan and update installed packages".T(), "\uE895", "Ctrl+6", "updater"),
            new CommandPaletteEntry("nav_notifications", "Notifications & Audit Center".T(), "Persistent alerts and operation audit log".T(), "\uEA8F", string.Empty, "notification"),
            new CommandPaletteEntry("nav_settings", "Settings & Diagnostics".T(), "Theme studio, vi-VN/en-US language, safety & export".T(), "\uE713", "Ctrl+,", "settings")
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
