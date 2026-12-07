param(
    [string]$Platform = "x64",
    [string]$Configuration = "Debug",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..\..").Path

Push-Location $RepoRoot
try {
    Write-Host "=== [1/4] Preflight Check ===" -ForegroundColor Cyan
    & "$PSScriptRoot\preflight.ps1"
    if ($LASTEXITCODE -ne 0) { throw "Preflight failed." }

    Write-Host "=== [2/4] Quiet Build (TreatWarningsAsErrors + NuGetAudit) ===" -ForegroundColor Cyan
    & dotnet build "WinCarePro.sln" -c $Configuration -v q --nologo "-p:Platform=$Platform"
    if ($LASTEXITCODE -ne 0) { throw "Build failed with errors or disallowed warnings." }
    Write-Host "[OK] Build succeeded with 0 disallowed warnings." -ForegroundColor Green

    Write-Host "=== [3/4] NuGet Vulnerability Audit ===" -ForegroundColor Cyan
    $auditOutput = & dotnet list "WinCarePro.sln" package --vulnerable --include-transitive 2>&1
    $auditText = ($auditOutput | Out-String)
    if ($auditText -match "has the following vulnerable packages") {
        Write-Host $auditText -ForegroundColor Red
        throw "Vulnerable NuGet packages detected!"
    }
    elseif ($auditText -match "NU1900|Unable to load the service index") {
        Write-Host "[WARN] Offline NuGetAudit check skipped (NU1900: NuGet service index unreachable)." -ForegroundColor Yellow
    }
    else {
        Write-Host "[OK] No vulnerable packages found." -ForegroundColor Green
    }

    if (-not $SkipTests) {
        Write-Host "=== [4/4] xUnit Regression Suite (includes i18n & architecture guards) ===" -ForegroundColor Cyan
        & dotnet test "WinCarePro.Tests\WinCarePro.Tests.csproj" -c $Configuration "-p:Platform=$Platform" --no-build --logger "console;verbosity=minimal"
        if ($LASTEXITCODE -ne 0) { throw "Unit tests failed." }
        Write-Host "[OK] All tests passed." -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
