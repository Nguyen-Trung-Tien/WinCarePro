<#
.SYNOPSIS
    Verifies that all WinCare Pro configuration files, manifests, and source files
    are strictly synchronized to the same version number.
#>
$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\..\..\..\.."
Write-Host "Verifying Version Synchronization across WinCare Pro..." -ForegroundColor Cyan

# 1. Read SSOT version from Core/AppConstants.cs
$appConstantsPath = if (Test-Path (Join-Path $root "src\Core\AppConstants.cs")) { Join-Path $root "src\Core\AppConstants.cs" } else { Join-Path $root "Core\AppConstants.cs" }
$appConstantsContent = Get-Content $appConstantsPath -Raw
if ($appConstantsContent -match 'DefaultVersionString\s*=\s*"([^"]+)"') {
    $ssotVersion = $matches[1]
} else {
    Write-Error "Could not find DefaultVersionString in $appConstantsPath"
}
$assemblyVersion = "$ssotVersion.0"
Write-Host "SSOT Version from AppConstants.cs: $ssotVersion (Assembly: $assemblyVersion)" -ForegroundColor Green

$mismatches = 0

# 2. Check WinCarePro.csproj
$csprojPath = if (Test-Path (Join-Path $root "src\WinCarePro.csproj")) { Join-Path $root "src\WinCarePro.csproj" } else { Join-Path $root "WinCarePro.csproj" }
$csproj = Get-Content $csprojPath -Raw
if ($csproj -match '<Version>([^<]+)</Version>') {
    $v = $matches[1]
    if ($v -ne $ssotVersion) {
        Write-Warning "WinCarePro.csproj <Version> ($v) does not match SSOT ($ssotVersion)"
        $mismatches++
    }
}
if ($csproj -match '<AssemblyVersion>([^<]+)</AssemblyVersion>') {
    $av = $matches[1]
    if ($av -ne $assemblyVersion) {
        Write-Warning "WinCarePro.csproj <AssemblyVersion> ($av) does not match SSOT ($assemblyVersion)"
        $mismatches++
    }
}

# 3. Check app.manifest
$manifestPath = if (Test-Path (Join-Path $root "src\app.manifest")) { Join-Path $root "src\app.manifest" } else { Join-Path $root "app.manifest" }
if (Test-Path $manifestPath) {
    $manifest = Get-Content $manifestPath -Raw
    if ($manifest -match '<assemblyIdentity[^>]+version="([^"]+)"') {
        $mv = $matches[1]
        if ($mv -ne $assemblyVersion) {
            Write-Warning "app.manifest version ($mv) does not match SSOT ($assemblyVersion)"
            $mismatches++
        }
    }
}

# 4. Check Package.appxmanifest
$appxPath = if (Test-Path (Join-Path $root "src\Package.appxmanifest")) { Join-Path $root "src\Package.appxmanifest" } else { Join-Path $root "Package.appxmanifest" }
if (Test-Path $appxPath) {
    $appx = Get-Content $appxPath -Raw
    if ($appx -match '<Identity[^>]+Version="([^"]+)"') {
        $axv = $matches[1]
        if ($axv -ne $assemblyVersion) {
            Write-Warning "Package.appxmanifest Version ($axv) does not match SSOT ($assemblyVersion)"
            $mismatches++
        }
    }
}

# 5. Check setup.iss
$setupPath = if (Test-Path (Join-Path $root "build\setup.iss")) { Join-Path $root "build\setup.iss" } else { Join-Path $root "setup.iss" }
if (Test-Path $setupPath) {
    $setup = Get-Content $setupPath -Raw
    if ($setup -match '#define\s+MyAppVersion\s+"([^"]+)"') {
        $sv = $matches[1]
        if ($sv -ne $ssotVersion) {
            Write-Warning "setup.iss MyAppVersion ($sv) does not match SSOT ($ssotVersion)"
            $mismatches++
        }
    }
}

# 6. Check update.json
$updatePath = if (Test-Path (Join-Path $root "build\update.json")) { Join-Path $root "build\update.json" } else { Join-Path $root "update.json" }
if (Test-Path $updatePath) {
    $update = Get-Content $updatePath -Raw
    if ($update -match '"version":\s*"([^"]+)"') {
        $uv = $matches[1]
        if ($uv -ne $ssotVersion) {
            Write-Warning "update.json version ($uv) does not match SSOT ($ssotVersion)"
            $mismatches++
        }
    }
}

# 7. Check Directory.Build.props
$propsPath = Join-Path $root "Directory.Build.props"
if (Test-Path $propsPath) {
    $props = Get-Content $propsPath -Raw
    if ($props -match '<Version>([^<]+)</Version>') {
        $pv = $matches[1]
        if ($pv -ne $ssotVersion) {
            Write-Warning "Directory.Build.props <Version> ($pv) does not match SSOT ($ssotVersion)"
            $mismatches++
        }
    }
}

# 8. Check MainWindow.xaml
$mainWinPath = Join-Path $root "src\Presentation\Views\MainWindow.xaml"
if (Test-Path $mainWinPath) {
    $mw = Get-Content $mainWinPath -Raw
    if ($mw -match 'x:Name="AppTitleVersionBadge"\s+Text="v([^"]+)"') {
        $mwv = $matches[1]
        if ($mwv -ne $ssotVersion) {
            Write-Warning "MainWindow.xaml AppTitleVersionBadge (v$mwv) does not match SSOT (v$ssotVersion)"
            $mismatches++
        }
    }
}

# 9. Check SettingsPage.xaml
$settingsPath = Join-Path $root "src\Presentation\Views\Settings\SettingsPage.xaml"
if (Test-Path $settingsPath) {
    $sp = Get-Content $settingsPath -Raw
    if ($sp -match 'x:Name="DistributionVersionBadge"\s+Text="v([^"]+)"') {
        $spv = $matches[1]
        if ($spv -ne $ssotVersion) {
            Write-Warning "SettingsPage.xaml DistributionVersionBadge (v$spv) does not match SSOT (v$ssotVersion)"
            $mismatches++
        }
    }
}

# 10. Check dedicated per-version release note & RELEASE_NOTES.md index
$releaseNotePath = Join-Path $root "docs\releases\v$ssotVersion.md"
if (-not (Test-Path $releaseNotePath)) {
    Write-Warning "Missing dedicated release note file: docs/releases/v$ssotVersion.md (run .agents/skills/wincare-release-notes/scripts/new-release-note.ps1)"
    $mismatches++
}
$releaseIndexPath = Join-Path $root "RELEASE_NOTES.md"
if (Test-Path $releaseIndexPath) {
    $ri = [System.IO.File]::ReadAllText($releaseIndexPath, [System.Text.Encoding]::UTF8)
    if ($ri -notmatch [regex]::Escape("docs/releases/v$ssotVersion.md")) {
        Write-Warning "RELEASE_NOTES.md index does not reference docs/releases/v$ssotVersion.md"
        $mismatches++
    }
}

if ($mismatches -eq 0) {
    Write-Host "Version Synchronization PASSED: All 10 touchpoints are synchronized to v$ssotVersion." -ForegroundColor Green
} else {
    Write-Error "Version Synchronization FAILED: $mismatches mismatch(es) detected."
}
