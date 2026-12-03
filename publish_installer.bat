@echo off
call "%~dp0build\publish_installer.bat" %*
exit /b %ERRORLEVEL%

