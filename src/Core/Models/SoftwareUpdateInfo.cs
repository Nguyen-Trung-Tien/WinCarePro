using System;
using System.ComponentModel;
using WinCarePro.Services;

namespace WinCarePro.Models;

public class SoftwareUpdateInfo : INotifyPropertyChanged
{
    // Status constants — always use these for logic comparison, never translated strings
    public const string StatusAvailable = "Available";
    public const string StatusUpdating = "Updating";
    public const string StatusCompleted = "Completed";
    public const string StatusFailed = "Failed";

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public string Name { get; set; } = "";
    public string Id { get; set; } = "";
    public string InstalledVersion { get; set; } = "";
    public string AvailableVersion { get; set; } = "";
    public string Source { get; set; } = "winget";

    private bool _isSelected = true;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }
    }

    private double _downloadProgress = 0;
    public double DownloadProgress
    {
        get => _downloadProgress;
        set
        {
            if (Math.Abs(_downloadProgress - value) > 0.01)
            {
                _downloadProgress = value;
                OnPropertyChanged(nameof(DownloadProgress));
            }
        }
    }

    private bool _isIndeterminate = true;
    public bool IsIndeterminate
    {
        get => _isIndeterminate;
        set
        {
            if (_isIndeterminate != value)
            {
                _isIndeterminate = value;
                OnPropertyChanged(nameof(IsIndeterminate));
            }
        }
    }

    private string _progressText = "Updating...";
    public string ProgressText
    {
        get => _progressText;
        set
        {
            if (_progressText != value)
            {
                _progressText = value;
                OnPropertyChanged(nameof(ProgressText));
            }
        }
    }

    private string _downloadUrl = "";
    public string DownloadUrl
    {
        get => _downloadUrl;
        set
        {
            if (_downloadUrl != value)
            {
                _downloadUrl = value;
                OnPropertyChanged(nameof(DownloadUrl));
                OnPropertyChanged(nameof(HasDownloadUrl));
            }
        }
    }

    public bool HasDownloadUrl => !string.IsNullOrWhiteSpace(_downloadUrl);

    private string _bytesProgress = "";
    public string BytesProgress
    {
        get => _bytesProgress;
        set
        {
            if (_bytesProgress != value)
            {
                _bytesProgress = value;
                OnPropertyChanged(nameof(BytesProgress));
                OnPropertyChanged(nameof(HasBytesProgress));
            }
        }
    }

    public bool HasBytesProgress => !string.IsNullOrWhiteSpace(_bytesProgress);

    private string _speedText = "";
    public string SpeedText
    {
        get => _speedText;
        set
        {
            if (_speedText != value)
            {
                _speedText = value;
                OnPropertyChanged(nameof(SpeedText));
            }
        }
    }

    private string _currentPhase = "Preparing";
    public string CurrentPhase
    {
        get => _currentPhase;
        set
        {
            if (_currentPhase != value)
            {
                _currentPhase = value;
                OnPropertyChanged(nameof(CurrentPhase));
            }
        }
    }

    private string _updateStatus = StatusAvailable;
    public string UpdateStatus // Always store English constants: Available, Updating, Completed, Failed
    {
        get => _updateStatus;
        set
        {
            if (_updateStatus != value)
            {
                _updateStatus = value;
                OnPropertyChanged(nameof(UpdateStatus));
                OnPropertyChanged(nameof(UpdateStatusDisplay));
                OnPropertyChanged(nameof(IsUpdating));
                OnPropertyChanged(nameof(IsNotUpdating));
                OnPropertyChanged(nameof(IsCompleted));
                OnPropertyChanged(nameof(IsFailed));
                OnPropertyChanged(nameof(IsAvailable));
                OnPropertyChanged(nameof(CanUpdate));
                OnPropertyChanged(nameof(CanRetry));
                OnPropertyChanged(nameof(StatusBgColorHex));
                OnPropertyChanged(nameof(StatusBorderColorHex));
                OnPropertyChanged(nameof(StatusForegroundColorHex));
                OnPropertyChanged(nameof(CardBackgroundHex));
                OnPropertyChanged(nameof(CardBorderHex));
                OnPropertyChanged(nameof(StatusIconGlyph));
                OnPropertyChanged(nameof(CurrentInstalledVersionDisplay));
                OnPropertyChanged(nameof(ActionBtnText));
                OnPropertyChanged(nameof(IsActionBtnEnabled));
            }
        }
    }

    /// <summary>Translated display string for UI binding</summary>
    public string UpdateStatusDisplay => UpdateStatus.T();

    public bool IsUpdating => UpdateStatus == StatusUpdating;
    public bool IsNotUpdating => UpdateStatus != StatusUpdating;
    public bool IsCompleted => UpdateStatus == StatusCompleted;
    public bool IsFailed => UpdateStatus == StatusFailed;
    public bool IsAvailable => UpdateStatus == StatusAvailable;
    public bool CanUpdate => UpdateStatus != StatusCompleted && UpdateStatus != StatusUpdating;
    public bool CanRetry => UpdateStatus == StatusFailed;
    public bool IsActionBtnEnabled => UpdateStatus == StatusAvailable || UpdateStatus == StatusFailed;



    public string CurrentInstalledVersionDisplay => IsCompleted ? AvailableVersion : InstalledVersion;

    public bool IsSecurityPatch
    {
        get
        {
            var lowerName = (Name + " " + Id).ToLowerInvariant();
            return lowerName.Contains("chrome") || 
                   lowerName.Contains("edge") || 
                   lowerName.Contains("firefox") || 
                   lowerName.Contains("browser") ||
                   lowerName.Contains("defender") || 
                   lowerName.Contains("security") || 
                   lowerName.Contains("antivirus") ||
                   lowerName.Contains("pass") || 
                   lowerName.Contains("bitwarden") || 
                   lowerName.Contains("1password") ||
                   lowerName.Contains("keepass") || 
                   lowerName.Contains("wireguard") || 
                   lowerName.Contains("vpn") ||
                   lowerName.Contains("openssl") || 
                   lowerName.Contains("ssh");
        }
    }

    public bool IsMajorVersionBump
    {
        get
        {
            try
            {
                var curParts = InstalledVersion.Split(new[] { '.', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
                var newParts = AvailableVersion.Split(new[] { '.', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
                if (curParts.Length > 0 && newParts.Length > 0)
                {
                    if (int.TryParse(curParts[0], out var c) && int.TryParse(newParts[0], out var n))
                    {
                        return n > c;
                    }
                }
            }
            catch (Exception ex)
            {
                Infrastructure.Logging.CrashLogger.LogException("SoftwareUpdateInfo.IsMajorVersionBump", ex);
            }
            return false;
        }
    }

    public string UpdateCategory
    {
        get
        {
            if (IsSecurityPatch) return "CVE Patch".T();
            if (IsMajorVersionBump) return "Major Bump".T();
            return "Optimization".T();
        }
    }

    public string SmartSummary
    {
        get
        {
            if (IsSecurityPatch)
                return "Addresses security advisories, memory safety & integrity patches.".T();
            if (IsMajorVersionBump)
                return $"Major core generation jump from v{InstalledVersion} to v{AvailableVersion}.".T();
            return "Performance optimizations, bug fixes & stability enhancements.".T();
        }
    }

    public string CategoryIconGlyph => IsSecurityPatch ? "\uE727" : (IsMajorVersionBump ? "\uE898" : "\uE946");

    public string ActionBtnText => UpdateStatus switch
    {
        StatusCompleted => "Up to Date".T(),
        StatusUpdating => "Updating...".T(),
        StatusFailed => "Retry".T(),
        _ => "Update".T()
    };

    public string StatusIconGlyph => UpdateStatus switch
    {
        StatusCompleted => "\uE73E", // Checkmark
        StatusUpdating => "\uE896",  // Progress Sync
        StatusFailed => "\uEA39",    // Error / Warning
        _ => "\uE895"                // Download
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public string CardBackgroundHex => UpdateStatus switch
    {
        StatusCompleted => "#1210B981",
        StatusUpdating => "#16F59E0B",
        StatusFailed => "#16EF4444",
        _ => "#00000000"
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public string CardBorderHex => UpdateStatus switch
    {
        StatusCompleted => "#4610B981",
        StatusUpdating => "#78F59E0B",
        StatusFailed => "#64EF4444",
        _ => "#20808080"
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public string StatusBgColorHex => UpdateStatus switch
    {
        StatusCompleted => "#1E10B981",
        StatusFailed => "#1EEF4444",
        StatusUpdating => "#1EF59E0B",
        _ => "#143B82F6"
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public string StatusBorderColorHex => UpdateStatus switch
    {
        StatusCompleted => "#3010B981",
        StatusFailed => "#30EF4444",
        StatusUpdating => "#30F59E0B",
        _ => "#203B82F6"
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public string StatusForegroundColorHex => UpdateStatus switch
    {
        StatusCompleted => "#FF10B981",
        StatusFailed => "#FFEF4444",
        StatusUpdating => "#FFF59E0B",
        _ => "#FF3B82F6"
    };

    // App Branding & Icon Properties
    public string IconGlyph
    {
        get
        {
            var id = Id.ToLowerInvariant();
            var name = Name.ToLowerInvariant();

            if (id.Contains("edge") || name.Contains("edge")) return "\uE774"; // Globe / Web
            if (id.Contains("chrome") || name.Contains("chrome")) return "\uE774";
            if (id.Contains("firefox") || name.Contains("firefox")) return "\uE774";
            if (id.Contains("browser") || name.Contains("browser")) return "\uE774";
            if (id.Contains("download") || name.Contains("download") || id.Contains("idm")) return "\uE896"; // Download
            if (id.Contains("code") || id.Contains("visualstudio") || name.Contains("visual studio") || id.Contains("vscode")) return "\uE943"; // Code
            if (id.Contains("discord") || id.Contains("slack") || id.Contains("telegram") || id.Contains("zalo") || id.Contains("skype")) return "\uE8BD"; // Chat
            if (id.Contains("spotify") || id.Contains("music") || id.Contains("vlc") || name.Contains("media")) return "\uE8D6"; // Media
            if (id.Contains("git") || id.Contains("node") || id.Contains("python") || id.Contains("rust") || id.Contains("java")) return "\uE756"; // Developer Tool
            if (id.Contains("7zip") || id.Contains("winrar") || id.Contains("zip")) return "\uF012"; // Archive
            if (id.Contains("steam") || id.Contains("epic") || id.Contains("game")) return "\uE7FC"; // Game
            if (id.Contains("driver") || name.Contains("driver")) return "\uE772"; // Hardware driver
            if (id.Contains("security") || id.Contains("antivirus") || id.Contains("defender")) return "\uE727"; // Security shield

            return "\uE71D"; // Default Generic Tool
        }
    }

    public string BrandColorHex
    {
        get
        {
            var id = Id.ToLowerInvariant();
            var name = Name.ToLowerInvariant();

            if (id.Contains("edge") || name.Contains("edge")) return "#0EA5E9"; // Sky Blue
            if (id.Contains("chrome") || name.Contains("chrome")) return "#FF5722"; // Vibrant Coral Red
            if (id.Contains("firefox") || name.Contains("firefox")) return "#FF7849"; // Orange
            if (id.Contains("code") || id.Contains("vscode")) return "#38BDF8"; // VS Code Light Blue
            if (id.Contains("visualstudio")) return "#C084FC"; // Light Purple
            if (id.Contains("spotify")) return "#22C55E"; // Vivid Green
            if (id.Contains("discord") || id.Contains("slack")) return "#818CF8"; // Indigo
            if (id.Contains("download") || name.Contains("download") || id.Contains("idm")) return "#06B6D4"; // Electric Cyan
            if (id.Contains("git") || id.Contains("github")) return "#F97316"; // Orange
            if (id.Contains("python")) return "#FACC15"; // Yellow
            if (id.Contains("node")) return "#4ADE80"; // Mint Green
            if (id.Contains("steam")) return "#60A5FA"; // Blue
            if (id.Contains("7zip") || id.Contains("winrar")) return "#34D399"; // Emerald

            return "#38BDF8"; // Vibrant Sky Blue (high contrast against dark backgrounds)
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public string BrandBgHex => $"#37{BrandColorHex.TrimStart('#')}";

    [System.Text.Json.Serialization.JsonIgnore]
    public string BrandBorderHex => $"#78{BrandColorHex.TrimStart('#')}";

    public string AppInitials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Name)) return "APP";
            var parts = Name.Split(new[] { ' ', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
            {
                return parts[0].Length >= 2 ? parts[0].Substring(0, 2).ToUpperInvariant() : parts[0].ToUpperInvariant();
            }
            return (parts[0][0].ToString() + parts[1][0].ToString()).ToUpperInvariant();
        }
    }
}

