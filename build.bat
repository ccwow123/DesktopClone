@echo off
chcp 65001 >nul
setlocal

rem Force English output from dotnet CLI so cmd.exe never garbles Chinese text.
set "DOTNET_CLI_UI_LANGUAGE=en"

rem One-click build for DesktopClone (with auto-login feature).
rem All messages are in English on purpose: cmd.exe may garble non-ASCII text.

set "PROJECT_DIR=%~dp0"
set "OUT_DIR=%PROJECT_DIR%dist"
set "SDK8_DOTNET=C:\Program Files (x86)\dotnet\dotnet.exe"

echo ============================================================
echo  DesktopClone - One-click build
echo ============================================================
echo Project : %PROJECT_DIR%
echo Output  : %OUT_DIR%
echo.

if not exist "%SDK8_DOTNET%" goto :no_sdk

echo Using SDK : %SDK8_DOTNET%
echo.
echo Publishing single-file exe, please wait...
echo.

cd /d "%PROJECT_DIR%"

"%SDK8_DOTNET%" publish DesktopClone.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o "%OUT_DIR%"
if errorlevel 1 goto :build_failed

if not exist "%OUT_DIR%\DesktopClone.exe" goto :exe_missing
goto :build_ok

:no_sdk
echo.
echo [ERROR] .NET 8 SDK was not found at:
echo         %SDK8_DOTNET%
echo         Please install .NET 8 SDK first.
goto :fail

:build_failed
echo.
echo [ERROR] Build command failed.
goto :fail

:exe_missing
echo.
echo [ERROR] Build finished but DesktopClone.exe was not found.
goto :fail

:build_ok

echo.
echo ============================================================
echo  BUILD OK
echo ============================================================
echo EXE : %OUT_DIR%\DesktopClone.exe
echo.
echo Opening output folder...
start "" explorer "%OUT_DIR%"
goto :end

:fail
echo.
echo Build was NOT successful. See the messages above.
echo.

:end
echo Press any key to close this window...
pause >nul
