using System;
using System.IO;
using System.Text.RegularExpressions;
using WinCarePro.Core;
using WinCarePro.Infrastructure.Security;
using Xunit;

namespace WinCarePro.Tests;

public class AppVersionManagementTests
{
    private static string GetSolutionRoot()
    {
        var current = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(Path.Combine(current, "WinCarePro.sln")) ||
                File.Exists(Path.Combine(current, "src", "WinCarePro.csproj")) ||
                File.Exists(Path.Combine(current, "src", "WinCarePro", "WinCarePro.csproj")) ||
                File.Exists(Path.Combine(current, "WinCarePro.csproj")))
            {
                return current;
            }
            var parent = Directory.GetParent(current);
            if (parent == null) break;
            current = parent.FullName;
        }

        return AppDomain.CurrentDomain.BaseDirectory;
    }

    [Fact]
    public void AppConstants_VersionProperties_AreStandardizedTo600()
    {
        Assert.Equal(7, AppConstants.CurrentVersion.Major);
        Assert.Equal(0, AppConstants.CurrentVersion.Minor);
        Assert.Equal(0, AppConstants.CurrentVersion.Build);
        Assert.Equal("7.0.0", AppConstants.VersionString);
        Assert.Equal("v7.0.0", AppConstants.DisplayVersion);
        Assert.Equal("v7.0.0", AppConstants.DisplayVersionFull);
        Assert.Equal("WinCare Pro", AppConstants.AppName);
        Assert.Equal("Sirius", AppConstants.Codename);
        Assert.Contains("WinCare Pro v7.0.0", AppConstants.TitleWithVersion);
        Assert.Contains("Version 7.0.0 (Codename: Sirius)", AppConstants.SystemBadgeText);
    }

    [Fact]
    public void ConfigurationFiles_And_Manifests_AreSynchronizedWithAppConstants()
    {
        // Locate workspace root dynamically
        string projectDir = GetSolutionRoot();
        
        // 1. Check WinCarePro.csproj
        string csprojPath = File.Exists(Path.Combine(projectDir, "src", "WinCarePro.csproj"))
            ? Path.Combine(projectDir, "src", "WinCarePro.csproj")
            : (File.Exists(Path.Combine(projectDir, "src", "WinCarePro", "WinCarePro.csproj"))
                ? Path.Combine(projectDir, "src", "WinCarePro", "WinCarePro.csproj")
                : Path.Combine(projectDir, "WinCarePro.csproj"));
        if (File.Exists(csprojPath))
        {
            string csprojText = File.ReadAllText(csprojPath);
            Assert.Contains($"<Version>{AppConstants.VersionString}</Version>", csprojText);
            Assert.Contains($"<AssemblyVersion>{AppConstants.DefaultAssemblyVersionString}</AssemblyVersion>", csprojText);
            Assert.Contains($"<FileVersion>{AppConstants.DefaultAssemblyVersionString}</FileVersion>", csprojText);
        }

        // 2. Check setup.iss
        string setupIssPath = File.Exists(Path.Combine(projectDir, "build", "setup.iss"))
            ? Path.Combine(projectDir, "build", "setup.iss")
            : Path.Combine(projectDir, "setup.iss");
        if (File.Exists(setupIssPath))
        {
            string setupIssText = File.ReadAllText(setupIssPath);
            Assert.Contains($"#define MyAppVersion \"{AppConstants.VersionString}\"", setupIssText);
        }

        // 3. Check update.json
        string updateJsonPath = File.Exists(Path.Combine(projectDir, "build", "update.json"))
            ? Path.Combine(projectDir, "build", "update.json")
            : Path.Combine(projectDir, "update.json");
        if (File.Exists(updateJsonPath))
        {
            string updateJsonText = File.ReadAllText(updateJsonPath);
            Assert.Matches($"\"version\"\\s*:\\s*\"{Regex.Escape(AppConstants.VersionString)}\"", updateJsonText);
            var match = Regex.Match(updateJsonText, "\"sha256\":\\s*\"([a-fA-F0-9]{64})\"");
            Assert.True(match.Success, "update.json must contain a valid 64-character SHA-256 hash");

            // If a compiled installer exists in PublishOutput, verify hash matches exactly
            string setupPath = Path.Combine(projectDir, "PublishOutput", "WinCareProSetup.exe");
            if (File.Exists(setupPath))
            {
                string actualSetupHash = CryptoHelper.ComputeFileHash(setupPath);
                Assert.Equal(actualSetupHash.ToLowerInvariant(), match.Groups[1].Value.ToLowerInvariant());
            }
        }

        // 4. Check app.manifest
        string appManifestPath = File.Exists(Path.Combine(projectDir, "src", "app.manifest"))
            ? Path.Combine(projectDir, "src", "app.manifest")
            : (File.Exists(Path.Combine(projectDir, "src", "WinCarePro", "app.manifest"))
                ? Path.Combine(projectDir, "src", "WinCarePro", "app.manifest")
                : Path.Combine(projectDir, "app.manifest"));
        if (File.Exists(appManifestPath))
        {
            string manifestText = File.ReadAllText(appManifestPath);
            Assert.Contains($"<assemblyIdentity version=\"{AppConstants.DefaultAssemblyVersionString}\"", manifestText);
        }

        // 5. Check Package.appxmanifest
        string appxManifestPath = File.Exists(Path.Combine(projectDir, "src", "Package.appxmanifest"))
            ? Path.Combine(projectDir, "src", "Package.appxmanifest")
            : (File.Exists(Path.Combine(projectDir, "src", "WinCarePro", "Package.appxmanifest"))
                ? Path.Combine(projectDir, "src", "WinCarePro", "Package.appxmanifest")
                : Path.Combine(projectDir, "Package.appxmanifest"));
        if (File.Exists(appxManifestPath))
        {
            string appxText = File.ReadAllText(appxManifestPath);
            Assert.Contains($"Version=\"{AppConstants.DefaultAssemblyVersionString}\"", appxText);
        }

        // 6. Check MainWindow.xaml
        string mainWindowPath = Path.Combine(projectDir, "MainWindow.xaml");
        if (File.Exists(mainWindowPath))
        {
            string mainWindowText = File.ReadAllText(mainWindowPath);
            Assert.Contains($"x:Name=\"AppTitleVersionBadge\" Text=\"{AppConstants.DisplayVersion}\"", mainWindowText);
        }

        // 7. Check SettingsPage.xaml
        string settingsPagePath = Path.Combine(projectDir, "Modules", "Settings", "SettingsPage.xaml");
        if (File.Exists(settingsPagePath))
        {
            string settingsPageText = File.ReadAllText(settingsPagePath);
            Assert.Contains($"Text=\"{AppConstants.DisplayVersion}\"", settingsPageText);
            Assert.Contains($"Text=\"{AppConstants.DisplayVersion} {AppConstants.Codename}\"", settingsPageText);
        }
    }

    [Fact]
    public void SettingsViewModel_AppVersion_IsDynamicAndMatchesCurrentVersion()
    {
        var vm = new WinCarePro.ViewModels.SettingsViewModel();
        Assert.Equal(AppConstants.DisplayVersion, vm.AppVersion);
        Assert.Equal("v7.0.0", vm.AppVersion);
        Assert.Equal("v7.0.0 Sirius", vm.VersionWithCodename);
    }
}
