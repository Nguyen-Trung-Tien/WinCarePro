@echo off
title WinCarePro Installer Packager
setlocal enabledelayedexpansion
pushd "%~dp0.."

set "NO_PAUSE=0"
if /i "%~1"=="--no-pause" set "NO_PAUSE=1"

echo ===================================================
echo   Publishing WinCarePro and Generating Setup.exe
echo ===================================================
echo.

echo [1/4] Cleaning previous builds...
dotnet clean src\WinCarePro.csproj -c Release -p:Platform=x64 -v q --nologo
if errorlevel 1 (
    echo [ERROR] dotnet clean failed!
    goto :fail
)
if exist .\PublishOutputFolder rmdir /s /q .\PublishOutputFolder
if exist .\PublishOutput rmdir /s /q .\PublishOutput
if exist .\build\PublishOutput rmdir /s /q .\build\PublishOutput
mkdir .\PublishOutput
mkdir .\PublishOutputFolder

echo.
echo [2/4] Publishing project to folder...
dotnet publish src\WinCarePro.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishReadyToRun=false -p:NuGetAudit=false -o .\PublishOutputFolder
if errorlevel 1 (
    echo [ERROR] dotnet publish failed!
    goto :fail
)
if not exist ".\PublishOutputFolder\WinCarePro.exe" (
    echo [ERROR] Published executable missing: .\PublishOutputFolder\WinCarePro.exe
    goto :fail
)

echo Copying Assets folder...
xcopy /E /I /Y src\Assets .\PublishOutputFolder\Assets
if errorlevel 1 (
    echo [ERROR] Failed to copy Assets folder!
    goto :fail
)

echo.
echo [3/4] Compiling installer with Inno Setup...
set "ISCC_EXE="
if exist "%LocalAppData%\Programs\Inno Setup 7\ISCC.exe" set "ISCC_EXE=%LocalAppData%\Programs\Inno Setup 7\ISCC.exe"
if not defined ISCC_EXE if exist "%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe" set "ISCC_EXE=%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe"
if not defined ISCC_EXE if exist "%ProgramFiles%\Inno Setup 7\ISCC.exe" set "ISCC_EXE=%ProgramFiles%\Inno Setup 7\ISCC.exe"
if not defined ISCC_EXE if exist "%LocalAppData%\Programs\Inno Setup 6\ISCC.exe" set "ISCC_EXE=%LocalAppData%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC_EXE if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC_EXE=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC_EXE if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC_EXE=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not defined ISCC_EXE (
    for /f "delims=" %%I in ('where iscc 2^>nul') do (
        if not defined ISCC_EXE set "ISCC_EXE=%%I"
    )
)

if not defined ISCC_EXE (
    echo.
    echo [ERROR] Inno Setup compiler [ISCC.exe] not found!
    echo Please make sure Inno Setup 6 or 7 is installed.
    goto :fail
)

"%ISCC_EXE%" build\setup.iss
if errorlevel 1 (
    echo [ERROR] Inno Setup compilation failed!
    goto :fail
)
if not exist ".\PublishOutput\WinCareProSetup.exe" (
    echo [ERROR] Expected installer missing: .\PublishOutput\WinCareProSetup.exe
    goto :fail
)

echo.
echo [4/4] Calculating SHA-256 and synchronizing update manifest...
powershell -NoProfile -ExecutionPolicy Bypass -File .\build\scripts\update_sha256.ps1 -InstallerPath .\PublishOutput\WinCareProSetup.exe -ManifestPath .\build\update.json
if errorlevel 1 (
    echo [ERROR] Failed to synchronize SHA-256 to update.json!
    goto :fail
)

echo.
echo ===================================================
echo   Success!
echo   Your setup installer is ready at:
echo   .\PublishOutput\WinCareProSetup.exe
echo   Checksum and update.json have been synchronized!
echo ===================================================
echo.
popd
if "%NO_PAUSE%"=="0" timeout /t 5
exit /b 0

:fail
echo.
echo ===================================================
echo   [FAILED] Installer packaging aborted!
echo ===================================================
popd
if "%NO_PAUSE%"=="0" pause
exit /b 1
