@echo off
chcp 65001 >nul
setlocal
set "DOTNET_CLI_UI_LANGUAGE=en"

rem One-click launcher for DesktopClone.
rem Auto-elevates to administrator because the app requires it.
rem All messages are in English on purpose: cmd.exe may garble non-ASCII text.

set "PROJECT_DIR=%~dp0"
set "EXE=%PROJECT_DIR%dist\DesktopClone.exe"
set "PWSH7=C:\Program Files\PowerShell\7\pwsh.exe"

rem Check whether we already run as administrator.
net session >nul 2>&1
if errorlevel 1 goto :elevate
goto :check_exe

:elevate
echo Requesting administrator privileges...
if not exist "%PWSH7%" goto :no_pwsh
"%PWSH7%" -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
goto :end

:no_pwsh
echo.
echo [ERROR] PowerShell 7 was not found at:
echo         %PWSH7%
echo         Cannot auto-elevate. Please run this file as administrator.
goto :end

:check_exe
if not exist "%EXE%" goto :no_exe
echo Starting DesktopClone...
start "" "%EXE%"
goto :end

:no_exe
echo.
echo [ERROR] DesktopClone.exe was not found at:
echo         %EXE%
echo.
echo Please run build.bat first to create it.
echo.

:end
