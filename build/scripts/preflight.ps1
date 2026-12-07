param(
    [switch]$Quiet
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..\..").Path

function Write-Check([string]$Message, [string]$Level = "INFO") {
    if (-not $Quiet) {
        Write-Host "[$Level] $Message"
    }
}

# 1. Verify 64-bit Windows OS
if (-not [Environment]::Is64BitOperatingSystem) {
    throw "WinCare Pro requires a 64-bit (x64) Windows OS."
}
Write-Check "OS Architecture: x64 OK"

# 2. Verify .NET 10+ SDK
$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnetCmd) {
    throw ".NET SDK not found in PATH. Install .NET 10.0 SDK (LTS) before running."
}
$sdkVersionRaw = (& dotnet --version).Trim()
$majorVersion = 0
if ($sdkVersionRaw -match '^(\d+)\.') {
    $majorVersion = [int]$Matches[1]
}
if ($majorVersion -lt 10) {
    throw ".NET 10.0+ SDK is required, found '$sdkVersionRaw'."
}
Write-Check ".NET SDK: $sdkVersionRaw OK"

# 3. Verify core solution & project files
$requiredPaths = @(
    (Join-Path $RepoRoot "WinCarePro.sln"),
    (Join-Path $RepoRoot "Directory.Build.props"),
    (Join-Path $RepoRoot "Directory.Packages.props"),
    (Join-Path $RepoRoot "src\WinCarePro.csproj"),
    (Join-Path $RepoRoot "WinCarePro.Tests\WinCarePro.Tests.csproj")
)
foreach ($p in $requiredPaths) {
    if (-not (Test-Path $p)) {
        throw "Missing required project file: $p"
    }
}
Write-Check "Solution & CPM structure OK"

if (-not $Quiet) {
    Write-Host "[OK] Preflight passed." -ForegroundColor Green
}
