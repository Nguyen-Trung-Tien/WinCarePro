$ErrorActionPreference = "Stop"
& "$PSScriptRoot\build\scripts\verify.ps1" @args
exit $LASTEXITCODE
