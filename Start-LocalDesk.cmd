@echo off
setlocal enabledelayedexpansion
title LocalDesk Host
cd /d "%~dp0"

echo ===================================================
echo               Starting LocalDesk Host              
echo ===================================================
echo.

:: Ensure any previous orphaned instance is closed so port 5443 is free
taskkill /F /IM LocalDesk.Host.exe >nul 2>nul

:: Ensure dotnet is in PATH if not already
where dotnet >nul 2>nul
if %ERRORLEVEL% neq 0 (
    if exist "C:\Program Files\dotnet\dotnet.exe" (
        set "PATH=C:\Program Files\dotnet;%PATH%"
    ) else (
        echo [ERROR] .NET SDK not found. Please install .NET 10.
        pause
        exit /b 1
    )
)

:: If a release package exists, run the compiled binary for fastest startup
if exist "%~dp0release\LocalDesk-win-x64\LocalDesk.Host.exe" (
    echo [LocalDesk] Launching optimized release build...
    cd /d "%~dp0release\LocalDesk-win-x64"
    LocalDesk.Host.exe
    goto end
)

:: Otherwise run via dotnet run from project
echo [LocalDesk] Launching host via dotnet run...
cd /d "%~dp0host\LocalDesk.Host"
dotnet run -c Release

:end
if %ERRORLEVEL% neq 0 (
    echo.
    echo [LocalDesk] Host stopped with error code %ERRORLEVEL%.
    pause
)

