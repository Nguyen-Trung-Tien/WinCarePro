<#
.SYNOPSIS
    Phase 3 i18n:check — Verifies vi-VN / en-US translation parity and 0-Emoji XAML compliance.
#>
$ErrorActionPreference = "Stop"
$repoRoot = Resolve-Path "$PSScriptRoot\.."
$transDir = Join-Path $repoRoot "src\Infrastructure\Localization\Translations"
$xamlDir = Join-Path $repoRoot "src\Presentation"

if (-not (Test-Path $transDir)) {
    Write-Error "Translations directory not found: $transDir"
}

$viKeys = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
$enKeys = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
$emptyValues = [System.Collections.Generic.List[string]]::new()

Get-ChildItem -Path $transDir -Filter "Translations.*.cs" | ForEach-Object {
    $lines = Get-Content $_.FullName -Encoding UTF8
    $lineNum = 0
    foreach ($line in $lines) {
        $lineNum++
        if ($line -match '^\s*vi\["([^"]+)"\]\s*=\s*"([^"]*)";') {
            $k = $matches[1]; $v = $matches[2]
            [void]$viKeys.Add($k)
            if ([string]::IsNullOrWhiteSpace($v)) { $emptyValues.Add("$($_.Name):$lineNum [vi] '$k'") }
        }
        elseif ($line -match 'en\["([^"]+)"\]\s*=\s*"([^"]*)";') {
            $k = $matches[1]; $v = $matches[2]
            [void]$enKeys.Add($k)
            if ([string]::IsNullOrWhiteSpace($v)) { $emptyValues.Add("$($_.Name):$lineNum [en] '$k'") }
        }
    }
}

$missingInEn = @($viKeys | Where-Object { $_ -match '^(Err|Nav|Btn|Lbl|Dlg|Msg)_' -and -not $enKeys.Contains($_) })
$missingInVi = @($enKeys | Where-Object { -not $viKeys.Contains($_) })

# Scan XAML for Unicode Emojis (U+1F300..U+1FAFF, U+2600..U+27BF)
$emojiHits = [System.Collections.Generic.List[string]]::new()
$emojiRegex = [regex]'[\u2600-\u27BF]|[\uD83C-\uDBFF][\uDC00-\uDFFF]'
Get-ChildItem -Path $xamlDir -Filter "*.xaml" -Recurse | ForEach-Object {
    $lines = Get-Content $_.FullName -Encoding UTF8
    $lineNum = 0
    foreach ($line in $lines) {
        $lineNum++
        if ($line -match '^\s*<!--') { continue }
        if ($emojiRegex.IsMatch($line)) {
            $emojiHits.Add("$($_.Name):$lineNum")
        }
    }
}

Write-Host "i18n:check -> vi keys: $($viKeys.Count), en keys: $($enKeys.Count), empty: $($emptyValues.Count), emoji hits: $($emojiHits.Count)" -ForegroundColor Cyan

if ($missingInEn.Count -gt 0 -or $missingInVi.Count -gt 0 -or $emptyValues.Count -gt 0 -or $emojiHits.Count -gt 0) {
    if ($missingInEn.Count -gt 0) { Write-Host "Missing in en-US: $($missingInEn -join ', ')" -ForegroundColor Red }
    if ($missingInVi.Count -gt 0) { Write-Host "Missing in vi-VN: $($missingInVi -join ', ')" -ForegroundColor Red }
    if ($emptyValues.Count -gt 0) { Write-Host "Empty translations: $($emptyValues -join ', ')" -ForegroundColor Red }
    if ($emojiHits.Count -gt 0) { Write-Host "Emoji found in XAML: $($emojiHits -join ', ')" -ForegroundColor Red }
    exit 1
}

Write-Host "i18n:check PASSED (100% parity, 0 empty, 0 emoji)" -ForegroundColor Green
exit 0
