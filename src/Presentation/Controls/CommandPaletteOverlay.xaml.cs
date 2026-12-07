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
            new CommandPaletteEntry("nav_dashboard", "Dashboard".T(), "System health, hardware telemetry, and quick boost".T(), "\uE80F", "Ctrl+1", "dashboard"),
            new CommandPaletteEntry("nav_cleaner", "System Cleaner".T(), "Temporary junk, browser cache, and system cleanup".T(), "\uE74D", "Ctrl+2", "cleaner"),
            new CommandPaletteEntry("nav_network", "Network Diagnostics".T(), "DNS benchmark, active connections, and speed test".T(), "\uE968", "Ctrl+3", "network"),
            new CommandPaletteEntry("nav_uninstall", "App Manager".T(), "Uninstall apps with deep leftover scan".T(), "\uE71D", "Ctrl+4", "uninstall"),
            new CommandPaletteEntry("nav_repair", "System Repair".T(), "DISM, SFC, hardware drivers, and Smart Fix".T(), "\uE90F", "Ctrl+5", "repair"),
            new CommandPaletteEntry("nav_updater", "Software Updater".T(), "Scan and update installed applications".T(), "\uE895", "Ctrl+6", "updater"),
            new CommandPaletteEntry("nav_settings", "Settings".T(), "Theme, language, safety, and preferences".T(), "\uE713", "Ctrl+,", "settings"),
            new CommandPaletteEntry("nav_notifications", "Notifications".T(), "View system alerts and audit history".T(), "\uEA8F", string.Empty, "notifications")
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
