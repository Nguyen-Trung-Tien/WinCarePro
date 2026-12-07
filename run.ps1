param(
    [switch]$SkipPreflight,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$AppArgs
)

$ErrorActionPreference = "Stop"
if (-not $SkipPreflight) {
    & "$PSScriptRoot\build\scripts\preflight.ps1" -Quiet
}

Push-Location "$PSScriptRoot\src"
try {
    if ($AppArgs -and $AppArgs.Count -gt 0) {
        dotnet run -- @AppArgs
    } else {
        dotnet run
    }
}
finally {
    Pop-Location
}



