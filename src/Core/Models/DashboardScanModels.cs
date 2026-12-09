using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using WinCarePro.Services;

namespace WinCarePro.Models;

public enum DashboardScanMode
{
    DiskAndCache,
    StartupAndPerformance,
    SecurityCheck,
    RegistryAndDiskHealth
}

public enum ScanFindingSeverity
{
    Healthy, // Green
    Warning, // Yellow / Orange
    Danger   // Red
}

public partial class DashboardSubCategoryItem : ObservableObject
{
    public string Id { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;
    public string DescriptionKey { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE71D";

    public string DisplayName => NameKey.T();
    public string DisplayDescription => DescriptionKey.T();

    [ObservableProperty]
    private bool _isSelected = true;

    [ObservableProperty]
    private string _badgeText = string.Empty;
}

public partial class DashboardScanFinding : ObservableObject
{
    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private ScanFindingSeverity _severity = ScanFindingSeverity.Healthy;

    [ObservableProperty]
    private string _category = string.Empty;

    public string SeverityBadgeText => Severity switch
    {
        ScanFindingSeverity.Healthy => "Safe".T(),
        ScanFindingSeverity.Warning => "Notice".T(),
        ScanFindingSeverity.Danger => "Risk".T(),
        _ => "Info".T()
    };

    public string BadgeBgHex => Severity switch
    {
        ScanFindingSeverity.Healthy => "#2310B981",
        ScanFindingSeverity.Warning => "#23F59E0B",
        ScanFindingSeverity.Danger => "#23EF4444",
        _ => "#1994A3B8"
    };

    public string BadgeFgHex => Severity switch
    {
        ScanFindingSeverity.Healthy => "#FF10B981",
        ScanFindingSeverity.Warning => "#FFF59E0B",
        ScanFindingSeverity.Danger => "#FFEF4444",
        _ => "#FF94A3B8"
    };
}
