using System;

namespace WinCarePro.Models;

public class SettingsProfile
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string Theme { get; set; } = "Dark";
    public bool AutoScan { get; set; }
    public string ReportFormat { get; set; } = "TXT";
    
    // General & Update policy
    public int LanguageIndex { get; set; } = 0; // 0=English, 1=Tiếng Việt
    public string LastVersion { get; set; } = "";
    public bool AutoCheckUpdates { get; set; } = true;
    public bool AutoInstallUpdates { get; set; } = false; // Auto download & install in background
    public bool MinimizeToTray { get; set; } = true;
    public bool BetaUpdates { get; set; } = false; // Check for beta builds

    // Appearance
    public string AccentColor { get; set; } = "Default"; // Default, Green, Purple, Pink, Amber
    public string BackdropType { get; set; } = "MicaAlt"; // MicaAlt, Mica, Acrylic, AuraGlow
    public double TransparencyLevel { get; set; } = 10.0;
    public bool EnableAnimations { get; set; } = true;
    public bool IsProMode { get; set; } = false; // false = Simple Mode (default), true = Pro Mode

    // Window Shell Bounds Persistence (validated against DisplayArea on restore)
    public int? WindowLeft { get; set; }
    public int? WindowTop { get; set; }
    public int? WindowWidth { get; set; }
    public int? WindowHeight { get; set; }
    public bool IsWindowMaximized { get; set; } = false;

    // Auto Maintenance
    public double AutoCleanupTriggerSizeGB { get; set; } = 5.0;
    public bool TriggerSmartBoost { get; set; } = true;
    public int MaintenanceFrequencyIndex { get; set; } = 1; // 0=Daily, 1=Weekly, 2=Monthly

    // Telemetry Diagnostics
    public int TelemetryIntervalIndex { get; set; } = 1; // 0=0.5s, 1=1.0s, 2=2.0s, 3=5.0s
    public int PerformanceHistoryDurationIndex { get; set; } = 0; // 0=7 Days, 1=30 Days, 2=90 Days
    public bool EnableSensorsThread { get; set; } = true;

    // Safety & Data Security
    public bool CreateRestorePoint { get; set; } = true;
    public bool BackupRegistryHive { get; set; } = true;
    public double ConfirmationAlertsLevel { get; set; } = 2.0;

    // Advanced Developer
    public bool EnableVerboseLogs { get; set; } = false;
    public bool EnableExperimentalAi { get; set; } = false;

    // Notifications Settings
    public bool ShowNotifications { get; set; } = true;
    public double NotificationThreshold { get; set; } = 10.0; // Show notification if health score drops by more than this
    public bool NotifyOnLowHealth { get; set; } = true;
    public bool NotifyOnMaintenance { get; set; } = true;
    public bool ShowUpdateNotifications { get; set; } = true;
    public bool NotificationSound { get; set; } = true;

    // Encrypted Sensitive Settings (DPAPI protected)
    public string EncryptedApiKey { get; set; } = "";
    public string EncryptedCustomToken { get; set; } = "";
    public string EncryptedBackupPassword { get; set; } = "";

    public void SetSensitiveCredential(string key, string plainValue)
    {
        if (key == "ApiKey") EncryptedApiKey = Infrastructure.Security.CryptoHelper.ProtectString(plainValue);
        else if (key == "CustomToken") EncryptedCustomToken = Infrastructure.Security.CryptoHelper.ProtectString(plainValue);
        else if (key == "BackupPassword") EncryptedBackupPassword = Infrastructure.Security.CryptoHelper.ProtectString(plainValue);
    }

    public string GetSensitiveCredential(string key)
    {
        if (key == "ApiKey") return Infrastructure.Security.CryptoHelper.UnprotectString(EncryptedApiKey);
        if (key == "CustomToken") return Infrastructure.Security.CryptoHelper.UnprotectString(EncryptedCustomToken);
        if (key == "BackupPassword") return Infrastructure.Security.CryptoHelper.UnprotectString(EncryptedBackupPassword);
        return string.Empty;
    }

    public void ValidateAndNormalize()
    {
        if (SchemaVersion < 1) SchemaVersion = CurrentSchemaVersion;
        if (string.IsNullOrWhiteSpace(Theme) ||
            (!Theme.Equals("Dark", StringComparison.OrdinalIgnoreCase) &&
             !Theme.Equals("Light", StringComparison.OrdinalIgnoreCase) &&
             !Theme.Equals("System", StringComparison.OrdinalIgnoreCase)))
        {
            Theme = "Dark";
        }
        if (string.IsNullOrWhiteSpace(ReportFormat)) ReportFormat = "TXT";
        if (LanguageIndex is < 0 or > 1) LanguageIndex = 0;
        if (string.IsNullOrWhiteSpace(AccentColor)) AccentColor = "Default";
        if (string.IsNullOrWhiteSpace(BackdropType)) BackdropType = "MicaAlt";
        TransparencyLevel = Math.Clamp(TransparencyLevel, 0.0, 100.0);
        if (MaintenanceFrequencyIndex is < 0 or > 2) MaintenanceFrequencyIndex = 1;
        if (TelemetryIntervalIndex is < 0 or > 3) TelemetryIntervalIndex = 1;
        if (PerformanceHistoryDurationIndex is < 0 or > 2) PerformanceHistoryDurationIndex = 0;
        if (AutoCleanupTriggerSizeGB < 0.1) AutoCleanupTriggerSizeGB = 5.0;
        ConfirmationAlertsLevel = Math.Clamp(ConfirmationAlertsLevel, 0.0, 3.0);
        NotificationThreshold = Math.Clamp(NotificationThreshold, 1.0, 100.0);
    }
}
