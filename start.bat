@echo off
setlocal
cd /d "%~dp0"

set "EXE_PATH=%~dp0src\WorkTracker.App\bin\Release\net8.0-windows10.0.19041.0\WorkTracker.App.exe"

echo [WorkTracker] Stopping any running instance...
taskkill /F /IM WorkTracker.App.exe >nul 2>&1
ping -n 2 127.0.0.1 >nul

if exist "%EXE_PATH%" (
    echo [WorkTracker] Deleting old executable: "%EXE_PATH%"
    del /F /Q "%EXE_PATH%"
    if exist "%EXE_PATH%" (
        echo [WorkTracker] ERROR: Could not delete old executable.
        exit /b 1
    )
)

echo [WorkTracker] Building new Release executable...
dotnet build "%~dp0src\WorkTracker.App\WorkTracker.App.csproj" -c Release --no-incremental --nologo
if errorlevel 1 (
    echo [WorkTracker] ERROR: Build failed.
    exit /b 1
)

if not exist "%EXE_PATH%" (
    echo [WorkTracker] ERROR: Build finished but executable was not found at "%EXE_PATH%".
    exit /b 1
)

echo [WorkTracker] Success! New executable created:
echo "%EXE_PATH%"
endlocal
