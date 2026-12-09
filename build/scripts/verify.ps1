param(
    [string]$Platform = "x64",
    [string]$Configuration = "Debug",
    [switch]$SkipTests,
    [switch]$Offline
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..\..").Path

Push-Location $RepoRoot
try {
    Write-Host "=== [1/5] Preflight Check ===" -ForegroundColor Cyan
    & "$PSScriptRoot\preflight.ps1"
    if ($LASTEXITCODE -ne 0) { throw "Preflight failed." }

    Write-Host "=== [2/5] Quiet Build (TreatWarningsAsErrors + NuGetAudit) ===" -ForegroundColor Cyan
    if ($Offline) {
        & dotnet build "WinCarePro.sln" -c $Configuration -v q --nologo "-p:Platform=$Platform" --no-restore "-p:NuGetAudit=false"
    } else {
        & dotnet build "WinCarePro.sln" -c $Configuration -v q --nologo "-p:Platform=$Platform"
    }
    if ($LASTEXITCODE -ne 0) { throw "Build failed with errors or disallowed warnings." }
    Write-Host "[OK] Build succeeded with 0 disallowed warnings." -ForegroundColor Green

    Write-Host "=== [3/5] NuGet Vulnerability Audit ===" -ForegroundColor Cyan
    if ($Offline) {
        Write-Host "[WARN] Offline mode: skipped online NuGet vulnerability check." -ForegroundColor Yellow
    } else {
        $auditOutput = & dotnet list "WinCarePro.sln" package --vulnerable --include-transitive 2>&1
        $auditText = ($auditOutput | Out-String)
        if ($auditText -match "has the following vulnerable packages") {
            Write-Host $auditText -ForegroundColor Red
            throw "Vulnerable NuGet packages detected!"
        }
        elseif ($auditText -match "NU1900|NU1301|Unable to load the service index") {
            Write-Host "[WARN] Offline NuGetAudit check skipped (NuGet service index unreachable)." -ForegroundColor Yellow
        }
        else {
            Write-Host "[OK] No vulnerable packages found." -ForegroundColor Green
        }
    }

    Write-Host "=== [4/5] i18n Key Parity Check ===" -ForegroundColor Cyan
    $i18nFiles = Get-ChildItem -Path (Join-Path $RepoRoot "src\Infrastructure\Localization\Translations") -Filter "*.cs"
    $viKeys = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $enKeys = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($f in $i18nFiles) {
        $content = Get-Content $f.FullName -Raw
        foreach ($m in [regex]::Matches($content, 'vi\["([^"]+)"\]\s*=\s*"([^"]*)"')) {
            $null = $viKeys.Add($m.Groups[1].Value)
            if ([string]::IsNullOrWhiteSpace($m.Groups[2].Value)) {
                throw "Empty vi-VN translation value for key '$($m.Groups[1].Value)' in $($f.Name)"
            }
        }
        foreach ($m in [regex]::Matches($content, 'en\["([^"]+)"\]\s*=\s*"([^"]*)"')) {
            $null = $enKeys.Add($m.Groups[1].Value)
        }
    }
    $missingInVi = @($enKeys | Where-Object { -not $viKeys.Contains($_) })
    if ($missingInVi.Count -gt 0) {
        throw "i18n parity failure: $($missingInVi.Count) en-US keys missing in vi-VN (e.g. '$($missingInVi[0])')."
    }
    Write-Host "[OK] i18n Key Parity verified ($($viKeys.Count) vi-VN keys, $($enKeys.Count) explicit en-US overrides)." -ForegroundColor Green

    if (-not $SkipTests) {
        Write-Host "=== [5/5] xUnit Regression Suite (includes i18n & architecture guards) ===" -ForegroundColor Cyan
        & dotnet test "WinCarePro.Tests\WinCarePro.Tests.csproj" -c $Configuration "-p:Platform=$Platform" --no-build --logger "console;verbosity=minimal"
        if ($LASTEXITCODE -ne 0) { throw "Unit tests failed." }
        Write-Host "[OK] All tests passed." -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
