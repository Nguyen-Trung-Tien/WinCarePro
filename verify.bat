@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build\scripts\verify.ps1" %*
exit /b %errorlevel%
