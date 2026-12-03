# ==============================================================================
# WinCare Pro - Installer SHA-256 Checksum Generator & Manifest Synchronizer
# ==============================================================================
[CmdletBinding()]
param(
    [string]$InstallerPath = ".\PublishOutput\WinCareProSetup.exe",
    [string]$ManifestPath = ""
)

if ([string]::IsNullOrWhiteSpace($ManifestPath)) {
    if (Test-Path ".\build\update.json") {
        $ManifestPath = ".\build\update.json"
    } elseif (Test-Path "$PSScriptRoot\..\update.json") {
        $ManifestPath = "$PSScriptRoot\..\update.json"
    } else {
        $ManifestPath = ".\update.json"
    }
}

$ErrorActionPreference = "Stop"

Write-Host "===================================================" -ForegroundColor Cyan
Write-Host "  WinCare Pro - SHA-256 Synchronizer              " -ForegroundColor Cyan
Write-Host "===================================================" -ForegroundColor Cyan

if (-not (Test-Path $InstallerPath)) {
    Write-Error "Installer file not found at: $InstallerPath"
    exit 1
}

if (-not (Test-Path $ManifestPath)) {
    Write-Error "Update manifest file not found at: $ManifestPath"
    exit 1
}

Write-Host "[1/3] Computing SHA-256 for '$InstallerPath'..." -ForegroundColor Yellow
$hashResult = Get-FileHash -Path $InstallerPath -Algorithm SHA256
$computedHash = $hashResult.Hash.ToLowerInvariant()
Write-Host "  Computed SHA-256: $computedHash" -ForegroundColor Green

$utf8Read = [System.Text.Encoding]::UTF8
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

Write-Host "[2/3] Updating '$ManifestPath'..." -ForegroundColor Yellow
$rawJson = [System.IO.File]::ReadAllText((Resolve-Path $ManifestPath).Path, $utf8Read)
$json = $rawJson | ConvertFrom-Json
$json.sha256 = $computedHash
$json.beta_sha256 = $computedHash
$updatedJson = $json | ConvertTo-Json -Depth 10
[System.IO.File]::WriteAllText((Resolve-Path $ManifestPath).Path, $updatedJson, $utf8NoBom)
Write-Host "  Successfully synced SHA-256 into $ManifestPath" -ForegroundColor Green

Write-Host "[3/3] Exporting standalone checksum file..." -ForegroundColor Yellow
$checksumPath = "$InstallerPath.sha256"
$checksumLine = "$computedHash *$([System.IO.Path]::GetFileName($InstallerPath))"
[System.IO.File]::WriteAllText($checksumPath, $checksumLine, $utf8NoBom)
Write-Host "  Checksum file written to: $checksumPath" -ForegroundColor Green

Write-Host "===================================================" -ForegroundColor Cyan
Write-Host "  Sync Completed Successfully!                     " -ForegroundColor Green
Write-Host "===================================================" -ForegroundColor Cyan
