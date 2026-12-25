@echo off
setlocal
cd /d "%~dp0"

set "EXE_PATH=%~dp0src\WorkTracker.App\bin\Release\net8.0-windows10.0.19041.0\WorkTracker.App.exe"

if not exist "%EXE_PATH%" (
    echo [WorkTracker] Executable not found at "%EXE_PATH%".
    echo [WorkTracker] Please run start.bat first to build the application.
    exit /b 1
)

echo [WorkTracker] Starting WorkTracker.App.exe...
start "" "%EXE_PATH%"
endlocal
