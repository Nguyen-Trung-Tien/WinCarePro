<#
.SYNOPSIS
    Creates a standalone per-version release note file in docs/releases/vX.Y.Z.md
    and registers an index row in root RELEASE_NOTES.md.
.PARAMETER Version
    Target semantic version (e.g. '6.2.0').
.PARAMETER Codename
    Release codename (default: 'Vega').
.PARAMETER Title
    Short release title shown in the heading and index table.
.PARAMETER ReleaseDate
    Display release date in dd/MM/yyyy format (default: today's date).
.PARAMETER Force
    Overwrite docs/releases/v<Version>.md if it already exists.
.PARAMETER DryRun
    Preview planned actions without creating or modifying any file.
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,

    [string]$Codename = "Vega",

    [string]$Title = "Feature & Maintenance Release",

    [string]$ReleaseDate = (Get-Date -Format "dd/MM/yyyy"),

    [switch]$Force,

    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\..\..\..\.."
$utf8Read = [System.Text.Encoding]::UTF8
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

$templatePath = Join-Path $PSScriptRoot "..\resources\release-note-template.md"
if (-not (Test-Path $templatePath)) {
    Write-Error "Release note template not found: $templatePath"
}

$releasesDir = Join-Path $root "docs\releases"
$targetFile = Join-Path $releasesDir "v$Version.md"
$relativePath = "docs/releases/v$Version.md"
$indexPath = Join-Path $root "RELEASE_NOTES.md"

$templateContent = [System.IO.File]::ReadAllText($templatePath, $utf8Read)
$rendered = $templateContent.Replace("{{VERSION}}", $Version).Replace("{{CODENAME}}", $Codename).Replace("{{TITLE}}", $Title).Replace("{{RELEASE_DATE}}", $ReleaseDate)

$fileExists = Test-Path $targetFile
if ($fileExists -and (-not $Force)) {
    Write-Host " [SKIP] $relativePath already exists (pass -Force to overwrite)." -ForegroundColor Yellow
} elseif ($DryRun) {
    $action = if ($fileExists) { "overwrite" } else { "create" }
    Write-Host " [DRY-RUN] Would $action $relativePath (Codename: $Codename, Date: $ReleaseDate)" -ForegroundColor Cyan
} else {
    if (-not (Test-Path $releasesDir)) {
        [void](New-Item -ItemType Directory -Path $releasesDir -Force)
    }
    [System.IO.File]::WriteAllText($targetFile, $rendered, $utf8NoBom)
    Write-Host " [OK] Created $relativePath" -ForegroundColor Green
}

if (-not (Test-Path $indexPath)) {
    Write-Warning "Index file RELEASE_NOTES.md not found at $indexPath; skipping index registration."
    exit 0
}

$indexContent = [System.IO.File]::ReadAllText($indexPath, $utf8Read)
if ($indexContent -match [regex]::Escape($relativePath)) {
    Write-Host " [OK] RELEASE_NOTES.md already indexes $relativePath" -ForegroundColor DarkGray
    exit 0
}

$newRow = "| **v$Version** | ``$Codename`` | $ReleaseDate | [$Title]($relativePath) |"
$separatorPattern = '(\|\s*:---+\s*\|\s*:---+\s*\|\s*:---+\s*\|\s*:---+\s*\|)'
if ($indexContent -match $separatorPattern) {
    if ($DryRun) {
        Write-Host " [DRY-RUN] Would prepend index row in RELEASE_NOTES.md: $newRow" -ForegroundColor Cyan
    } else {
        $newline = if ($indexContent.Contains("`r`n")) { "`r`n" } else { "`n" }
        $updatedIndex = [regex]::Replace($indexContent, $separatorPattern, "`$1$newline$newRow", 1)
        [System.IO.File]::WriteAllText($indexPath, $updatedIndex, $utf8NoBom)
        Write-Host " [OK] Added v$Version row to RELEASE_NOTES.md index" -ForegroundColor Green
    }
} else {
    Write-Warning "Could not locate Markdown index table separator in RELEASE_NOTES.md."
}
