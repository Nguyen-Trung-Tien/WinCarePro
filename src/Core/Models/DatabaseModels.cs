using System;

namespace WinCarePro.Database;

public class StateSnapshotEntry
{
    public int Id { get; set; }
    public string Category { get; set; } = "";
    public string KeyName { get; set; } = "";
    public string? OriginalValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ReportEntry
{
    public int Id { get; set; }
    public string ReportName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class LogEntry
{
    public int Id { get; set; }
    public string Action { get; set; } = "";
    public string Module { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string CreatedAtFormatted => CreatedAt.ToString("yyyy-MM-dd HH:mm:ss");

    public string DisplayAction => Services.TranslationManager.Instance.T(Action);
    public string DisplayModule => Services.TranslationManager.Instance.T(Module);
    public string DisplayStatus => Services.TranslationManager.Instance.T(Status);

    public string StatusColorHex => GetStatusColorHex(Status);
    public string StatusTintHex => GetStatusTintHex(Status);
    public string StatusGlyph => GetStatusGlyph(Status);

    public string RelativeTimeAgo
    {
        get
        {
            var diff = DateTime.Now - CreatedAt;
            if (diff.TotalMinutes < 1) return "Just Now";
            if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
            if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
            if (diff.TotalDays < 7) return $"{(int)diff.TotalDays}d ago";
            return CreatedAt.ToString("MMM dd");
        }
    }

    public static string GetStatusColorHex(string? status)
    {
        if (string.IsNullOrEmpty(status)) return "#FF8B5CF6";
        string lower = status.ToLower();
        if (lower.Contains("fail") || lower.Contains("err") || lower.Contains("crit"))
            return "#FFEF4444";
        if (lower.Contains("warn") || lower.Contains("skip"))
            return "#FFF59E0B";
        if (lower.Contains("succ") || lower.Contains("ok") || lower.Contains("done") || lower.Contains("clean"))
            return "#FF10B981";
        return "#FF8B5CF6";
    }

    public static string GetStatusTintHex(string? status)
    {
        if (string.IsNullOrEmpty(status)) return "#268B5CF6";
        string lower = status.ToLower();
        if (lower.Contains("fail") || lower.Contains("err") || lower.Contains("crit"))
            return "#26EF4444";
        if (lower.Contains("warn") || lower.Contains("skip"))
            return "#26F59E0B";
        if (lower.Contains("succ") || lower.Contains("ok") || lower.Contains("done") || lower.Contains("clean"))
            return "#2610B981";
        return "#268B5CF6";
    }

    public static string GetStatusGlyph(string? status)
    {
        if (string.IsNullOrEmpty(status)) return "\uE946";
        string lower = status.ToLower();
        if (lower.Contains("fail") || lower.Contains("err") || lower.Contains("crit"))
            return "\uEA39";
        if (lower.Contains("warn") || lower.Contains("skip"))
            return "\uE7BA";
        if (lower.Contains("succ") || lower.Contains("ok") || lower.Contains("done") || lower.Contains("clean"))
            return "\uE73E";
        return "\uE946";
    }
}

public class ResourceSnapshotEntry
{
    public int Id { get; set; }
    public double CpuPercent { get; set; }
    public double RamPercent { get; set; }
    public double DiskPercent { get; set; }
    public double GpuPercent { get; set; }
    public string? BottleneckReason { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ResourceInsightsSummary
{
    public double AverageCpu { get; set; }
    public double AverageRam { get; set; }
    public double AverageDisk { get; set; }
    public double PeakCpu { get; set; }
    public double PeakRam { get; set; }
    public string DominantBottleneck { get; set; } = "None";
    public int TotalSnapshotsRecorded { get; set; }
    public string HealthInsight { get; set; } = "Resource consumption is stable across recorded history.";
}
